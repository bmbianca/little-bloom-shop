using System.Collections.Generic;
using UnityEngine;

// The narrator of the Flower Encyclopedia.
// Every open page of a discovered flower has a speaker in its bottom outer corner:
// press it to hear the page read aloud, press it again to stop.
// Turning the page or closing the book stops the voice. Nothing plays by itself.
//
// The voices are in Resources/Voices/Encyclopedia/, with the same name as the page picture
// (for example "Red Rose"). A page without a voice has no speaker, and a locked page has none either.
//
// It is added to the book by itself when the game starts (VoiceSetup).
// Add it by hand to change the settings.
[RequireComponent(typeof(FlowerEncyclopedia))]
public class EncyclopediaVoice : MonoBehaviour
{
    [Range(0f, 1f)] public float volume = 0.5f;
    [Tooltip("Makes the voice louder than volume 1")]
    [Range(1f, 6f)] public float boost = 1.6f;

    [Header("Speaker on the page")]
    [Tooltip("Where the speaker is on the right page: X from the left edge, Y from the bottom edge (0..1). The left page is mirrored")]
    public Vector2 speakerSpot = new Vector2(0.88f, 0.088f);
    public float speakerSize = 0.022f;
    [Tooltip("The corner of the page that plays the voice, in meters: width, height, and how far it rises above the page")]
    public Vector3 touchArea = new Vector3(0.084f, 0.076f, 0.035f);
    [Tooltip("Moves the touch area from the speaker toward the outer edge (X) and the bottom edge (Y) of the page, in meters")]
    public Vector2 touchOffset = new Vector2(0f, 0.007f);

    FlowerEncyclopedia book;
    AudioSource source;
    VoiceButton leftButton;
    VoiceButton rightButton;
    AudioClip leftClip;
    AudioClip rightClip;

    readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

    int playingSide;      // -1 = left page, 1 = right page, 0 = none
    int playingSpread;

    void Start()
    {
        book = GetComponent<FlowerEncyclopedia>();
        source = Voice.MakeSource(gameObject, volume);
        VoiceBoost.AddTo(source, boost);
        leftButton = MakeButton(book.leftPage, -1);
        rightButton = MakeButton(book.rightPage, 1);
    }

    VoiceButton MakeButton(Renderer page, int side)
    {
        if (page == null) return null;
        // the page is a Quad: -0.5..0.5 on X and Y, the picture is seen from -Z
        Vector3 spot = new Vector3((speakerSpot.x - 0.5f) * side, speakerSpot.y - 0.5f, 0f);
        VoiceButton button = VoiceButton.Create(page.transform, spot, Quaternion.identity, speakerSize, transform);
        // the touch area is higher than the page buttons and reaches over the edge of the book,
        // so the hand (or its ray) meets the speaker before the page
        button.SetTouchArea(touchArea, new Vector2(touchOffset.x * side, -touchOffset.y));
        button.blockNeighbours = false;
        button.onPressed = () => OnSpeakerPressed(side);
        button.SetVisible(false);
        return button;
    }

    void Update()
    {
        bool readable = book.IsOpen && !book.IsBusy;

        leftClip = readable ? ClipOf(book.leftPage, book.LeftEntry) : null;
        rightClip = readable ? ClipOf(book.rightPage, book.RightEntry) : null;
        if (leftButton != null) leftButton.SetVisible(leftClip != null);
        if (rightButton != null) rightButton.SetVisible(rightClip != null);

        // the page that was read is not open any more
        if (playingSide != 0 && (!readable || book.Spread != playingSpread))
        {
            source.Stop();
            playingSide = 0;
        }
        if (playingSide != 0 && !source.isPlaying) playingSide = 0;

        if (leftButton != null) leftButton.playing = playingSide == -1;
        if (rightButton != null) rightButton.playing = playingSide == 1;
    }

    AudioClip ClipOf(Renderer page, FlowerEncyclopedia.Entry entry)
    {
        // a locked page stays silent until the flower is in the shop and its page is shown
        if (!book.IsShowing(page, entry) || !book.IsDiscovered(entry)) return null;

        AudioClip clip;
        if (!clips.TryGetValue(entry.page.name, out clip))
        {
            clip = Resources.Load<AudioClip>("Voices/Encyclopedia/" + entry.page.name);
            clips[entry.page.name] = clip;
        }
        return clip;
    }

    void OnSpeakerPressed(int side)
    {
        if (playingSide == side && source.isPlaying)
        {
            source.Stop();
            playingSide = 0;
            return;
        }

        AudioClip clip = side < 0 ? leftClip : rightClip;
        if (clip == null) return;
        source.volume = volume;
        Voice.PlayOn(source, clip);
        playingSide = side;
        playingSpread = book.Spread;
    }
}
