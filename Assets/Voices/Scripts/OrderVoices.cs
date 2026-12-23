using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

// The customers' voices on the order notepad.
//
// - When a new order is written on the page, the customer reads it once.
// - When the bouquet is scored, the customer reads the review once (the stars in words and the reply).
// - Every page with an order gets a small speaker: press it to hear the order again
//   (and the review, when there is one). Press it again to stop.
//   Nothing plays just because you come close to the notepad.
//
// The voices are in Resources/Voices/Orders/<client name>/, without spaces and dots
// (for example "Mrs. Ionescu" -> MrsIonescu): Order, Review1, Review2, Review3.
// A client without a folder has no voice and no speaker.
//
// It is added to the Notepad by itself when the game starts (VoiceSetup).
// Add it by hand to change the settings.
[RequireComponent(typeof(Notepad))]
public class OrderVoices : MonoBehaviour
{
    [Header("Playing by itself")]
    public bool readNewOrders = true;
    public bool readReviews = true;

    [Header("Sound")]
    [Range(0f, 1f)] public float volume = 0.5f;
    [Tooltip("Makes the voice louder than volume 1")]
    [Range(1f, 6f)] public float boost = 1.2f;
    [Tooltip("Pause between the order and the review when both are read")]
    public float pause = 0.6f;

    [Header("Speaker on the page")]
    [Tooltip("Where the speaker is on the page: X to the right of the middle, Z from the spiral (negative = toward you)")]
    public Vector2 speakerSpot = new Vector2(0.041f, -0.0135f);
    public float speakerSize = 0.013f;

    class PageVoice
    {
        public AudioClip order;
        public AudioClip review;
        public VoiceButton button;
    }

    Notepad notepad;
    GameLoop gameLoop;
    AudioSource source;
    readonly Dictionary<NotepadPage, PageVoice> pages = new Dictionary<NotepadPage, PageVoice>();
    readonly List<NotepadPage> gone = new List<NotepadPage>();

    GameLoop.State lastState;
    int lastDone;
    NotepadPage playingPage;
    Coroutine playing;

    void Start()
    {
        notepad = GetComponent<Notepad>();
        gameLoop = notepad.gameLoop;
        source = Voice.MakeSource(gameObject, volume);
        VoiceBoost.AddTo(source, boost);

        if (gameLoop != null)
        {
            lastState = gameLoop.state;
            lastDone = gameLoop.ordersDoneToday;
        }
    }

    void Update()
    {
        if (gameLoop == null) return;

        // a new order was just written on the page
        if (gameLoop.state == GameLoop.State.OrderWaiting && lastState != GameLoop.State.OrderWaiting) OnNewOrder();

        // the bouquet was just scored
        if (gameLoop.ordersDoneToday > lastDone) OnReview();

        lastState = gameLoop.state;
        lastDone = gameLoop.ordersDoneToday;

        ForgetTornPages();
        foreach (KeyValuePair<NotepadPage, PageVoice> pair in pages)
        {
            if (pair.Value.button != null) pair.Value.button.playing = pair.Key == playingPage && source.isPlaying;
        }
    }

    // ================= what the game does =================

    void OnNewOrder()
    {
        OrderData order = gameLoop.CurrentOrder;
        NotepadPage page = CurrentPage();
        if (order == null || page == null) return;

        AudioClip clip = Load(order, "Order");
        if (clip == null) return;

        PageVoice voice = VoiceOf(page);
        voice.order = clip;
        voice.review = null;
        // with the phone, the customer already said it in the receiver
        if (readNewOrders && gameLoop.phone == null) Play(page, clip, null);
    }

    void OnReview()
    {
        OrderData order = gameLoop.CurrentOrder;
        NotepadPage page = CurrentPage();
        if (order == null || page == null) return;

        int stars = CountStars(gameLoop.NotebookPage);
        if (stars < 1) return;
        AudioClip clip = Load(order, "Review" + stars);
        if (clip == null) return;

        PageVoice voice = VoiceOf(page);
        if (voice.order == null) voice.order = Load(order, "Order");
        voice.review = clip;
        if (readReviews) Play(page, clip, null);
    }

    // the stars written on the page (the review is under the order)
    static int CountStars(string page)
    {
        if (string.IsNullOrEmpty(page)) return 0;
        int stars = 0;
        for (int i = 0; i < page.Length; i++)
        {
            if (page[i] == '★') stars++;
        }
        return Mathf.Clamp(stars, 0, 3);
    }

    NotepadPage CurrentPage()
    {
        return notepad.CurrentText != null ? notepad.CurrentText.GetComponentInParent<NotepadPage>() : null;
    }

    public static AudioClip Load(OrderData order, string part)
    {
        string client = Regex.Replace(string.IsNullOrEmpty(order.voiceFolder) ? order.clientName ?? "" : order.voiceFolder, "[^A-Za-z0-9]", "");
        if (client == "") return null;
        return Resources.Load<AudioClip>("Voices/Orders/" + client + "/" + part);
    }

    // ================= pages and speakers =================

    PageVoice VoiceOf(NotepadPage page)
    {
        PageVoice voice;
        if (pages.TryGetValue(page, out voice)) return voice;

        voice = new PageVoice();
        Vector3 spot = new Vector3(speakerSpot.x, page.marks != null ? page.marks.localPosition.y + 0.0002f : 0.0103f, speakerSpot.y);
        voice.button = VoiceButton.Create(page.transform, spot, Quaternion.Euler(90f, 0f, 0f), speakerSize, transform);
        voice.button.onPressed = () => OnSpeakerPressed(page);
        pages[page] = voice;
        return voice;
    }

    void OnSpeakerPressed(NotepadPage page)
    {
        if (playingPage == page && source.isPlaying)
        {
            Stop();
            return;
        }

        PageVoice voice;
        if (!pages.TryGetValue(page, out voice) || voice.order == null) return;
        Play(page, voice.order, voice.review);
    }

    void ForgetTornPages()
    {
        gone.Clear();
        foreach (NotepadPage page in pages.Keys)
        {
            if (page == null) gone.Add(page);
        }
        for (int i = 0; i < gone.Count; i++) pages.Remove(gone[i]);
        if (gone.Count > 0 && playingPage == null && source.isPlaying) Stop();
    }

    // ================= playing =================

    void Play(NotepadPage page, AudioClip first, AudioClip second)
    {
        Stop();
        playingPage = page;
        playing = StartCoroutine(PlayRoutine(first, second));
    }

    IEnumerator PlayRoutine(AudioClip first, AudioClip second)
    {
        source.volume = volume;
        Voice.PlayOn(source, first);
        while (source.isPlaying) yield return null;

        if (second != null && Voice.IsCurrent(source))
        {
            yield return new WaitForSeconds(pause);
            Voice.PlayOn(source, second);
            while (source.isPlaying) yield return null;
        }
        playing = null;
    }

    void Stop()
    {
        if (playing != null) StopCoroutine(playing);
        playing = null;
        if (source != null) source.Stop();
    }
}
