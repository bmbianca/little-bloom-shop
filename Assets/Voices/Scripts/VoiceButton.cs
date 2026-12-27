using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// The small speaker on a notepad page or on a page of the book.
// Press it (Grip) to hear the page read aloud, press it again to stop.
// While the hand is on the speaker, the page under it does not react
// (so pressing the speaker does not turn the page too), see blockNeighbours.
public class VoiceButton : MonoBehaviour
{
    public System.Action onPressed;

    [Tooltip("True while its voice is playing: the speaker pulses a little")]
    public bool playing;

    [Tooltip("Switches off the page under the speaker while the hand is on it")]
    public bool blockNeighbours = true;

    Transform icon;
    SpriteRenderer iconRenderer;
    BoxCollider box;
    XRSimpleInteractable interactable;
    Transform blockRoot;
    readonly List<XRBaseInteractable> blocked = new List<XRBaseInteractable>();
    float size;

    static Sprite sprite;

    static readonly Color IdleColor = Color.white;
    static readonly Color PlayingColor = new Color(0.82f, 1f, 0.85f, 1f);

    // Makes a speaker on a page.
    // parent:    the page (it may be scaled, the speaker keeps its own size)
    // position:  where it goes, in the parent's space
    // rotation:  turns the speaker so its picture lies on the page and faces the reader
    // size:      width of the speaker in meters
    // blockRoot: the buttons and pages under it are switched off while the hand is on the speaker
    public static VoiceButton Create(Transform parent, Vector3 position, Quaternion rotation, float size, Transform blockRoot)
    {
        GameObject go = new GameObject("VoiceButton");
        go.SetActive(false);   // the parts are added first, then it wakes up
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localRotation = rotation;

        // undo the scale of the page, so the speaker is measured in meters
        Vector3 s = parent.lossyScale;
        go.transform.localScale = new Vector3(1f / NotZero(s.x), 1f / NotZero(s.y), 1f / NotZero(s.z));

        VoiceButton button = go.AddComponent<VoiceButton>();
        button.size = size;
        button.blockRoot = blockRoot;
        button.Build();
        go.SetActive(true);
        return button;
    }

    static float NotZero(float value)
    {
        return Mathf.Abs(value) < 0.0001f ? 1f : value;
    }

    void Build()
    {
        // the picture: in the XY plane, it can be seen from both sides
        GameObject picture = new GameObject("Icon");
        picture.transform.SetParent(transform, false);
        picture.transform.localPosition = new Vector3(0f, 0f, -0.0004f);
        picture.transform.localScale = Vector3.one * size;
        iconRenderer = picture.AddComponent<SpriteRenderer>();
        iconRenderer.sprite = LoadSprite();
        iconRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        iconRenderer.receiveShadows = false;
        icon = picture.transform;

        // the part the hand touches is a little bigger than the picture and sticks out of the page
        box = gameObject.AddComponent<BoxCollider>();
        box.size = new Vector3(size * 1.5f, size * 1.5f, 0.02f);
        box.center = new Vector3(0f, 0f, -0.008f);

        // same layers as the buttons around it, so the hands can press it
        XRBaseInteractable neighbour = blockRoot != null ? blockRoot.GetComponentInChildren<XRBaseInteractable>(true) : null;
        if (neighbour != null) gameObject.layer = neighbour.gameObject.layer;

        TouchButton touch = gameObject.AddComponent<TouchButton>();   // adds the XRSimpleInteractable
        touch.cooldown = 0.4f;
        touch.onPressed.AddListener(Pressed);

        interactable = GetComponent<XRSimpleInteractable>();
        if (neighbour != null) interactable.interactionLayers = neighbour.interactionLayers;
        interactable.hoverEntered.AddListener(OnHoverEnter);
        interactable.hoverExited.AddListener(OnHoverExit);
    }

    static Sprite LoadSprite()
    {
        if (sprite != null) return sprite;
        Texture2D texture = Resources.Load<Texture2D>("Voices/SpeakerIcon");
        if (texture == null) return null;
        texture.wrapMode = TextureWrapMode.Clamp;
        sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), texture.width);
        return sprite;
    }

    void Pressed()
    {
        if (onPressed != null) onPressed();
    }

    // Changes the part the hand touches (in meters).
    // area:   width, height on the page, and how far it rises above the page
    // offset: moves it on the page, the picture stays where it is
    public void SetTouchArea(Vector3 area, Vector2 offset)
    {
        box.size = area;
        box.center = new Vector3(offset.x, offset.y, -area.z * 0.5f);
    }

    public void SetVisible(bool visible)
    {
        if (gameObject.activeSelf != visible) gameObject.SetActive(visible);
    }

    void Update()
    {
        if (icon == null) return;
        float pulse = playing ? 1f + 0.08f * Mathf.Sin(Time.time * 9f) : 1f;
        icon.localScale = Vector3.one * size * pulse;
        iconRenderer.color = playing ? PlayingColor : IdleColor;
    }

    // ================= the page under the speaker =================

    void OnHoverEnter(HoverEnterEventArgs args)
    {
        if (!blockNeighbours || blockRoot == null || blocked.Count > 0) return;
        foreach (XRBaseInteractable other in blockRoot.GetComponentsInChildren<XRBaseInteractable>())
        {
            if (other == interactable || !other.enabled || other.isSelected) continue;
            if (other.GetComponent<VoiceButton>() != null) continue;
            if (other is XRGrabInteractable) continue;   // things you pick up, like the stamp
            other.enabled = false;
            blocked.Add(other);
        }
    }

    void OnHoverExit(HoverExitEventArgs args)
    {
        if (interactable != null && interactable.isHovered) return;   // the other hand is still on it
        Unblock();
    }

    void Unblock()
    {
        for (int i = 0; i < blocked.Count; i++)
        {
            if (blocked[i] != null) blocked[i].enabled = true;
        }
        blocked.Clear();
    }

    void OnDisable()
    {
        Unblock();
    }

    void OnDestroy()
    {
        if (interactable != null)
        {
            interactable.hoverEntered.RemoveListener(OnHoverEnter);
            interactable.hoverExited.RemoveListener(OnHoverExit);
        }
    }
}
