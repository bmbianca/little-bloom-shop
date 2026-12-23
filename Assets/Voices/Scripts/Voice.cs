using UnityEngine;
using UnityEngine.SceneManagement;

// Shared by the voices of the shop (customers on the notepad, the narrator of the book):
// only one voice talks at a time, a new one stops the one before.
public static class Voice
{
    static AudioSource current;

    // a 3D sound source for a voice: you hear it from the notepad or from the book
    // it gets its own child object, so the voice effects do not change the other sounds of the owner
    public static AudioSource MakeSource(GameObject owner, float volume)
    {
        GameObject child = new GameObject("Voice");
        child.transform.SetParent(owner.transform, false);
        AudioSource source = child.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.volume = volume;
        source.spatialBlend = 1f;
        source.minDistance = 2f;
        source.maxDistance = 10f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.dopplerLevel = 0f;
        source.priority = 32;
        return source;
    }

    public static void PlayOn(AudioSource source, AudioClip clip)
    {
        if (source == null || clip == null) return;
        if (current != null && current != source) current.Stop();
        current = source;
        source.clip = clip;
        source.Play();
    }

    // true while a customer or the book is talking (the music goes down a little)
    public static bool IsTalking
    {
        get { return current != null && current.isPlaying; }
    }

    public static bool IsCurrent(AudioSource source)
    {
        return current == source;
    }
}

// Gives the notepad and the book their voices when a scene starts,
// so nothing has to be added to the scene by hand.
// A notepad or book that already has the component keeps its own settings.
static class VoiceSetup
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        AddVoices();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AddVoices();
    }

    static void AddVoices()
    {
        foreach (Notepad notepad in Object.FindObjectsByType<Notepad>(FindObjectsSortMode.None))
        {
            if (notepad.GetComponent<OrderVoices>() == null) notepad.gameObject.AddComponent<OrderVoices>();
        }
        foreach (FlowerEncyclopedia book in Object.FindObjectsByType<FlowerEncyclopedia>(FindObjectsSortMode.None))
        {
            if (book.GetComponent<EncyclopediaVoice>() == null) book.gameObject.AddComponent<EncyclopediaVoice>();
        }
    }
}
