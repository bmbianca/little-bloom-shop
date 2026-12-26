using TMPro;
using UnityEngine;

// A small button in the shop: touch it to turn the next-step guide on or off.
// The lamp in the middle of the flower is warm when the guide is on and dark when it is off.
// Made by: Little Bloom > Add Guide Toggle Button
public class GuideToggleButton : MonoBehaviour
{
    public NextStepGuide guide;
    public Renderer lamp;
    public TMP_Text label;
    public Color onColor = new Color(1f, 0.74f, 0.30f);
    public Color offColor = new Color(0.42f, 0.36f, 0.33f);

    int shownState = -1;   // -1 = nothing shown yet, 0 = off, 1 = on

    void Start()
    {
        if (guide == null) guide = FindFirstObjectByType<NextStepGuide>();
        Refresh();
    }

    // called by the TouchButton
    public void Press()
    {
        if (guide == null) return;
        guide.ToggleGuide();
        Refresh();
    }

    void Update()
    {
        // the guide can also be turned off with the key
        if (guide != null && shownState != (guide.IsGuideOn ? 1 : 0)) Refresh();
    }

    void Refresh()
    {
        if (guide == null) return;
        bool on = guide.IsGuideOn;
        shownState = on ? 1 : 0;

        if (label != null) { label.text = on ? "Guide\n<size=75%>on</size>" : "Guide\n<size=75%>off</size>"; label.alignment = TextAlignmentOptions.Center; }
        if (lamp != null)
        {
            Color c = on ? onColor : offColor;
            Material m = lamp.material;
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", on ? c * 0.9f : Color.black);
        }
    }
}
