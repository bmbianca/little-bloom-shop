using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Plays randomized background music tracks with smooth fade-out transitions,
// and daytime birds ambience while the shop is open and the sun is up (orders 1 and 2).
public class EnvironmentAudio : MonoBehaviour
{
    [Header("Background music")]
    public AudioClip[] musicTracks;
    [Range(0f, 1f)]
    public float musicVolume = 0.45f;
    [Tooltip("Seconds to fade out the end of each song before starting the next one.")]
    public float trackFadeOutDuration = 3f;
    [Tooltip("Brief pause after fade-out before the next track starts.")]
    public float gapBetweenTracks = 0.4f;

    [Header("Daytime birds ambience")]
    public AudioClip birdsAmbience;
    [Range(0f, 1f)]
    public float birdsVolume = 0.14f;
    public float birdsFadeDuration = 2.5f;
    [Tooltip("Number of orders from the start of the day with birds (2 = orders 1 and 2, while the sun is up).")]
    public int birdsActiveOrders = 2;

    [Header("Evening ambience")]
    public AudioClip eveningAmbience;
    [Range(0f, 1f)]
    public float eveningVolume = 0.16f;
    public float eveningFadeDuration = 2.5f;

    [Header("Voices")]
    [Tooltip("Music and ambience go down to this part of their volume while a customer or the book is talking (1 = no change)")]
    [Range(0f, 1f)]
    public float volumeWhileTalking = 0.35f;
    [Tooltip("Seconds to go down / back up")]
    public float talkFadeDuration = 0.4f;

    [Header("Scene links (auto-found if empty)")]
    public GameLoop gameLoop;

    AudioSource musicSource;
    AudioSource birdsSource;
    AudioSource eveningSource;

    readonly List<int> playlist = new List<int>();
    int lastTrackIndex = -1;
    bool isFadingOutMusic;
    float talkVolume = 1f;   // 1 = normal, lower while a voice is talking

    void Awake()
    {
        if (gameLoop == null) gameLoop = FindFirstObjectByType<GameLoop>();

        musicSource = CreateAudioSource(false, musicVolume);
        birdsSource = CreateAudioSource(true, 0f);
        birdsSource.clip = birdsAmbience;
        eveningSource = CreateAudioSource(true, 0f);
        eveningSource.clip = eveningAmbience;
    }

    AudioSource CreateAudioSource(bool loop, float initialVolume)
    {
        AudioSource src = gameObject.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = loop;
        src.spatialBlend = 0f;
        src.volume = initialVolume;
        return src;
    }

    void Start()
    {
        if (HasValidMusicTracks())
        {
            StartCoroutine(PlayMusicLoop());
        }
    }

    void Update()
    {
        float talkTarget = Voice.IsTalking ? volumeWhileTalking : 1f;
        talkVolume = Mathf.MoveTowards(talkVolume, talkTarget, Time.deltaTime / Mathf.Max(0.05f, talkFadeDuration));

        UpdateAmbience(birdsSource, birdsAmbience, ShouldPlayBirds(), birdsVolume * talkVolume, birdsFadeDuration);
        UpdateAmbience(eveningSource, eveningAmbience, ShouldPlayEvening(), eveningVolume * talkVolume, eveningFadeDuration);

        if (!isFadingOutMusic && musicSource != null && musicSource.isPlaying)
        {
            musicSource.volume = musicVolume * talkVolume;
        }
    }

    void UpdateAmbience(AudioSource source, AudioClip clip, bool shouldPlay, float maxVolume, float fadeDuration)
    {
        if (clip == null || source == null) return;

        float target = shouldPlay ? maxVolume : 0f;
        if (shouldPlay && !source.isPlaying)
        {
            source.Play();
        }

        float maxDelta = (Mathf.Max(0.05f, maxVolume) / Mathf.Max(0.1f, fadeDuration)) * Time.deltaTime;
        source.volume = Mathf.MoveTowards(source.volume, target, maxDelta);

        if (!shouldPlay && source.isPlaying && source.volume <= 0.001f)
        {
            source.Stop();
        }
    }

    bool ShouldPlayBirds()
    {
        if (gameLoop == null) return false;
        if (gameLoop.state == GameLoop.State.Closed || gameLoop.state == GameLoop.State.DayOver) return false;
        return gameLoop.ordersDoneToday < birdsActiveOrders;
    }

    bool ShouldPlayEvening()
    {
        if (gameLoop == null) return false;
        if (gameLoop.state == GameLoop.State.Closed) return false;
        return gameLoop.ordersDoneToday >= birdsActiveOrders;
    }

    bool HasValidMusicTracks()
    {
        if (musicTracks == null) return false;
        for (int i = 0; i < musicTracks.Length; i++)
        {
            if (musicTracks[i] != null) return true;
        }
        return false;
    }

    void RefillPlaylist()
    {
        playlist.Clear();
        for (int i = 0; i < musicTracks.Length; i++)
        {
            if (musicTracks[i] != null) playlist.Add(i);
        }

        // Fisher-Yates shuffle
        for (int i = playlist.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            int tmp = playlist[i];
            playlist[i] = playlist[j];
            playlist[j] = tmp;
        }

        // Avoid playing the exact same track twice in a row across reshuffles
        if (playlist.Count > 1 && playlist[0] == lastTrackIndex)
        {
            int swapIndex = Random.Range(1, playlist.Count);
            int tmp = playlist[0];
            playlist[0] = playlist[swapIndex];
            playlist[swapIndex] = tmp;
        }
    }

    int NextTrackIndex()
    {
        if (playlist.Count == 0) RefillPlaylist();
        int idx = playlist[0];
        playlist.RemoveAt(0);
        lastTrackIndex = idx;
        return idx;
    }

    IEnumerator PlayMusicLoop()
    {
        while (true)
        {
            int idx = NextTrackIndex();
            AudioClip clip = musicTracks[idx];
            if (clip == null)
            {
                yield return null;
                continue;
            }

            isFadingOutMusic = false;
            musicSource.clip = clip;
            musicSource.volume = musicVolume * talkVolume;
            musicSource.Play();

            float fadeDuration = Mathf.Min(trackFadeOutDuration, clip.length * 0.4f);
            float fadeStartTime = Mathf.Max(0f, clip.length - fadeDuration);

            // Wait until the fade-out window near the end of the track
            while (musicSource.isPlaying && musicSource.time < fadeStartTime)
            {
                yield return null;
            }

            // Smooth fade-out at the end of the song
            if (musicSource.isPlaying && fadeDuration > 0.05f)
            {
                isFadingOutMusic = true;
                float elapsed = 0f;
                float startVol = musicSource.volume;
                while (musicSource.isPlaying && elapsed < fadeDuration)
                {
                    elapsed += Time.deltaTime;
                    musicSource.volume = Mathf.Lerp(startVol, 0f, elapsed / fadeDuration);
                    yield return null;
                }
                musicSource.Stop();
                musicSource.volume = 0f;
                isFadingOutMusic = false;
            }
            else
            {
                while (musicSource.isPlaying) yield return null;
            }

            if (gapBetweenTracks > 0f)
            {
                yield return new WaitForSeconds(gapBetweenTracks);
            }
        }
    }
}
