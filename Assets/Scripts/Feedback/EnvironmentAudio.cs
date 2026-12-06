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

    [Header("Scene links (auto-found if empty)")]
    public GameLoop gameLoop;

    AudioSource musicSource;
    AudioSource birdsSource;

    readonly List<int> playlist = new List<int>();
    int lastTrackIndex = -1;
    bool isFadingOutMusic;

    void Awake()
    {
        if (gameLoop == null) gameLoop = FindFirstObjectByType<GameLoop>();

        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = false;
        musicSource.spatialBlend = 0f;
        musicSource.volume = musicVolume;

        birdsSource = gameObject.AddComponent<AudioSource>();
        birdsSource.clip = birdsAmbience;
        birdsSource.playOnAwake = false;
        birdsSource.loop = true;
        birdsSource.spatialBlend = 0f;
        birdsSource.volume = 0f;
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
        UpdateBirdsAmbience();

        if (!isFadingOutMusic && musicSource != null && musicSource.isPlaying)
        {
            musicSource.volume = musicVolume;
        }
    }

    void UpdateBirdsAmbience()
    {
        if (birdsAmbience == null || birdsSource == null) return;

        bool shouldPlay = ShouldPlayBirds();
        float target = shouldPlay ? birdsVolume : 0f;

        if (shouldPlay && !birdsSource.isPlaying)
        {
            birdsSource.Play();
        }

        float maxDelta = (Mathf.Max(0.05f, birdsVolume) / Mathf.Max(0.1f, birdsFadeDuration)) * Time.deltaTime;
        birdsSource.volume = Mathf.MoveTowards(birdsSource.volume, target, maxDelta);

        if (!shouldPlay && birdsSource.isPlaying && birdsSource.volume <= 0.001f)
        {
            birdsSource.Stop();
        }
    }

    bool ShouldPlayBirds()
    {
        if (gameLoop == null) return false;
        if (gameLoop.state == GameLoop.State.Closed || gameLoop.state == GameLoop.State.DayOver) return false;
        return gameLoop.ordersDoneToday < birdsActiveOrders;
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
            musicSource.volume = musicVolume;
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
