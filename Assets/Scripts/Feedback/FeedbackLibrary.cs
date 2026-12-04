using System;
using System.Collections.Generic;
using UnityEngine;

// Shared list of game-feel reactions (sound + VFX + controller vibration),
// filled via drag & drop in the Inspector.
// Save one asset at Assets/Resources/FeedbackLibrary.asset so Feedback.Play() loads it in any scene.
[CreateAssetMenu(menuName = "Little Bloom/Feedback Library", fileName = "FeedbackLibrary")]
public class FeedbackLibrary : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public string id;

        [Header("Sound")]
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 1f;
        [Range(0f, 0.2f)] public float pitchVariation = 0.05f;
        [Min(0f), Tooltip("Skip leading silence (in seconds) before playing the clip")]
        public float startTime = 0f;

        [Header("VFX")]
        public ParticleSystem vfxPrefab;

        [Header("Haptics (VR controller)")]
        [Range(0f, 1f)] public float hapticAmplitude = 0f;
        [Range(0f, 0.5f)] public float hapticDuration = 0.05f;
    }

    public List<Entry> entries = new List<Entry>();

    Dictionary<string, Entry> lookup;

    void OnEnable()
    {
        lookup = null;
    }

    void OnValidate()
    {
        lookup = null;
    }

    public bool TryGet(string id, out Entry entry)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            entry = null;
            return false;
        }

        if (lookup == null)
        {
            lookup = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < entries.Count; i++)
            {
                Entry e = entries[i];
                if (e == null || string.IsNullOrWhiteSpace(e.id)) continue;

                string key = e.id.Trim();
                if (!lookup.ContainsKey(key))
                {
                    lookup.Add(key, e);
                }
            }
        }

        return lookup.TryGetValue(id.Trim(), out entry);
    }
}
