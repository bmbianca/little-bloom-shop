using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

// Common feedback entry point: one call triggers sound + VFX + VR controller vibration.
// Usage:
//   Feedback.Play("cut_stem", point);
//   Feedback.Play("cut_stem", point, args.interactorObject.transform); // vibrates that exact hand
public static class Feedback
{
    const string LibraryResourcePath = "FeedbackLibrary";
    const float HapticMaxDistance = 0.75f;

    static FeedbackLibrary library;
    static bool warnedMissingLibrary;
    static readonly HashSet<string> missingIds = new HashSet<string>();
    static HapticImpulsePlayer[] hapticsCache;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStaticState()
    {
        library = null;
        warnedMissingLibrary = false;
        missingIds.Clear();
        hapticsCache = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void PreloadLibrary()
    {
        FeedbackLibrary lib = GetLibrary();
        if (lib == null) return;

        for (int i = 0; i < lib.entries.Count; i++)
        {
            FeedbackLibrary.Entry entry = lib.entries[i];
            if (entry == null || entry.clips == null) continue;

            for (int c = 0; c < entry.clips.Length; c++)
            {
                AudioClip clip = entry.clips[c];
                if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
                {
                    clip.LoadAudioData();
                }
            }
        }
    }

    public static void Play(string id, Vector3 position)
    {
        Play(id, position, null);
    }

    public static void Play(string id, Vector3 position, Transform interactor)
    {
        if (!TryGetEntry(id, out FeedbackLibrary.Entry entry)) return;

        PlaySound(entry, position);
        PlayVfx(entry, position);
        PlayHaptics(entry, position, interactor);
    }

    public static void PlayVfx(string id, Vector3 position)
    {
        if (!TryGetEntry(id, out FeedbackLibrary.Entry entry)) return;

        PlayVfx(entry, position);
    }

    static bool TryGetEntry(string id, out FeedbackLibrary.Entry entry)
    {
        entry = null;
        if (string.IsNullOrWhiteSpace(id)) return false;

        FeedbackLibrary lib = GetLibrary();
        if (lib == null) return false;

        if (!lib.TryGet(id, out entry))
        {
            if (missingIds.Add(id))
            {
                Debug.LogWarning("[Feedback] No entry found for id \"" + id + "\" in FeedbackLibrary.");
            }
            return false;
        }

        return true;
    }

    static FeedbackLibrary GetLibrary()
    {
        if (library != null) return library;

        library = Resources.Load<FeedbackLibrary>(LibraryResourcePath);
        if (library == null && !warnedMissingLibrary)
        {
            warnedMissingLibrary = true;
            Debug.LogWarning("[Feedback] Missing Assets/Resources/FeedbackLibrary.asset. Create it via Create > Little Bloom > Feedback Library.");
        }
        return library;
    }

    static void PlaySound(FeedbackLibrary.Entry entry, Vector3 position)
    {
        if (entry.clips == null || entry.clips.Length == 0 || entry.volume <= 0f) return;

        AudioClip clip = PickRandomClip(entry.clips);
        if (clip == null) return;

        GameObject go = new GameObject("FeedbackAudio_" + entry.id);
        go.transform.position = position;

        AudioSource source = go.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = entry.volume;
        source.spatialBlend = 1f;
        source.minDistance = 0.5f;
        source.maxDistance = 12f;

        float pitch = 1f + Random.Range(-entry.pitchVariation, entry.pitchVariation);
        source.pitch = Mathf.Max(0.1f, pitch);
        if (entry.startTime > 0f && clip.length > 0.02f)
        {
            source.time = Mathf.Min(entry.startTime, clip.length - 0.01f);
        }
        source.Play();

        float remaining = Mathf.Max(0.05f, clip.length - source.time);
        Object.Destroy(go, remaining / source.pitch + 0.1f);
    }

    static AudioClip PickRandomClip(AudioClip[] clips)
    {
        // Fast path when all slots are filled; otherwise pick among non-null clips.
        if (clips.Length == 1) return clips[0];

        int validCount = 0;
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] != null) validCount++;
        }
        if (validCount == 0) return null;

        int target = Random.Range(0, validCount);
        for (int i = 0; i < clips.Length; i++)
        {
            if (clips[i] == null) continue;
            if (target == 0) return clips[i];
            target--;
        }
        return null;
    }

    static void PlayVfx(FeedbackLibrary.Entry entry, Vector3 position)
    {
        if (entry.vfxPrefab == null) return;

        ParticleSystem fx = Object.Instantiate(entry.vfxPrefab, position, Quaternion.identity);
        fx.Play(true);

        ParticleSystem.MainModule main = fx.main;
        float life = main.loop ? 5f : main.duration + main.startLifetime.constantMax + 0.25f;
        Object.Destroy(fx.gameObject, life);
    }

    static void PlayHaptics(FeedbackLibrary.Entry entry, Vector3 position, Transform interactor)
    {
        if (entry.hapticAmplitude <= 0f || entry.hapticDuration <= 0f) return;

        if (interactor != null)
        {
            HapticImpulsePlayer direct = interactor.GetComponentInParent<HapticImpulsePlayer>();
            if (direct != null)
            {
                direct.SendHapticImpulse(entry.hapticAmplitude, entry.hapticDuration);
                return;
            }
        }

        // No specific hand passed: vibrate the closest controller within arm/tool reach.
        HapticImpulsePlayer nearest = FindNearestHaptics(position, HapticMaxDistance);
        if (nearest != null)
        {
            nearest.SendHapticImpulse(entry.hapticAmplitude, entry.hapticDuration);
        }
    }

    static HapticImpulsePlayer FindNearestHaptics(Vector3 position, float maxDistance)
    {
        if (hapticsCache == null || HasDestroyedEntry(hapticsCache))
        {
            hapticsCache = Object.FindObjectsByType<HapticImpulsePlayer>(FindObjectsSortMode.None);
        }

        HapticImpulsePlayer best = null;
        float bestSqr = maxDistance * maxDistance;

        for (int i = 0; i < hapticsCache.Length; i++)
        {
            HapticImpulsePlayer player = hapticsCache[i];
            if (player == null || !player.isActiveAndEnabled) continue;

            float sqr = (player.transform.position - position).sqrMagnitude;
            if (sqr <= bestSqr)
            {
                bestSqr = sqr;
                best = player;
            }
        }

        return best;
    }

    static bool HasDestroyedEntry(HapticImpulsePlayer[] cache)
    {
        for (int i = 0; i < cache.Length; i++)
        {
            if (cache[i] == null) return true;
        }
        return false;
    }
}
