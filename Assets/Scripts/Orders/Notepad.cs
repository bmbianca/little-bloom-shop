using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// The order notepad on the main desk, with a spiral on top.
//
// - Every order is written on its own page.
// - When the bell rings for a new customer and the page already has an order on it,
//   the page has to be turned first: grab the bottom of the page and lift it over the spiral
//   (a short press on the page or on the notepad turns it too).
// - Turned pages lie behind the spiral, like in a real notepad.
//   To read the last orders, leaf back like in a book: a short press on the pile brings the top page
//   back to the front, press again for the one before it. A short press on a page in front sends it back.
//   They also go back by themselves after a while, or when the next order comes.
// - Grab a turned page and pull it away from the spiral: it tears off and gets crumpled
//   in your hand. Throw it in the bin.
// - An order is taken by stamping it with the TAKEN stamp (TakenStamp).
public class Notepad : MonoBehaviour
{
    // names of the fonts used in the page text with <font="...">
    // (the font assets are in Assets/Notepad/Resources/Fonts & Materials)
    public const string ScriptFont = "NotepadScript";
    public const string ItalicFont = "NotepadItalic";

    [Header("Parts")]
    public GameLoop gameLoop;
    public NotepadPage pagePrefab;
    [Tooltip("On the spiral: X along the spiral, Y up from the pages, Z toward the spiral")]
    public Transform hinge;
    public TakenStamp stamp;

    [Header("Turned pages")]
    [Tooltip("Angle of the last turned page: 180 = flat at the height of the desk, less = a little above it")]
    public float pageBehindAngle = 175.5f;
    [Tooltip("Every older page lies a little lower, under the newer ones")]
    public float pileSpacing = 0.3f;
    [Tooltip("How many turned pages stay on the spiral (older ones are torn off by themselves)")]
    public int keepPages = 8;

    [Header("Text")]
    [Tooltip("The text keeps this size on every page (it does not shrink when more lines are added)")]
    public float fontSize = 0.062f;

    [Header("Crumpled page")]
    [Tooltip("How far under the hand's grab point the middle of the paper ball hangs (meters)")]
    public float ballHangBelow = 0.04f;

    [Header("Leafing back")]
    [Tooltip("Pages brought back to the front go behind the spiral again after this many seconds")]
    public float leafBackTime = 12f;

    [Header("Stamp mark")]
    public Material stampInkMaterial;
    public Vector2 stampMarkSize = new Vector2(0.056f, 0.035f);

    [Header("Sounds (optional)")]
    public AudioClip turnSound;
    public AudioClip crumpleSound;
    public AudioClip stampSound;

    NotepadPage current;
    readonly List<NotepadPage> turned = new List<NotepadPage>();   // [0] = the last turned page, on top
    bool pageHasOrder;
    int leafedBack;          // how many turned pages are brought back to the front to be read
    float leafedBackTime;

    public TextMeshPro CurrentText { get { return current != null ? current.text : null; } }

    // true while the page in front holds an order: it is turned, not written over
    public bool PageHasOrder { get { return pageHasOrder; } }

    public bool HasStamp { get { return stamp != null && stamp.isActiveAndEnabled; } }

    // the page in front can only be turned when the game asks for a clean page
    public bool CanTurn
    {
        get { return gameLoop != null ? gameLoop.WaitingForPageTurn : pageHasOrder; }
    }

    void Awake()
    {
        if (hinge == null) hinge = transform;

        // the page already in the scene is the first one
        current = hinge.GetComponentInChildren<NotepadPage>();
        if (current == null) current = NewPage();
        current.Init(this);
        FixTextSize(current);
    }

    void FixTextSize(NotepadPage page)
    {
        if (page.text == null) return;
        page.text.enableAutoSizing = false;
        page.text.fontSize = fontSize;
        page.text.lineSpacing = 0f;   // big and small lines do not run into each other
    }

    NotepadPage NewPage()
    {
        NotepadPage page = Instantiate(pagePrefab, hinge);
        page.name = "NotepadPage";
        page.transform.localPosition = Vector3.zero;
        page.transform.localRotation = Quaternion.identity;
        page.text.text = "";
        page.Init(this);
        FixTextSize(page);
        return page;
    }

    // called by the GameLoop when an order is written on the page
    public void MarkOrderOnPage()
    {
        pageHasOrder = true;
        LeafForward();
    }

    void Update()
    {
        if (leafedBack > 0 && Time.time - leafedBackTime > leafBackTime) LeafForward();
    }

    // ================= turning pages =================

    // The page in front goes up over the spiral and a clean page is under it.
    public void TurnPage()
    {
        if (current == null || !CanTurn) return;

        leafedBack = 0;
        NotepadPage page = current;
        if (gameLoop != null) page.text.text = gameLoop.NotebookPage;   // without the "turn the page" note
        current = NewPage();
        pageHasOrder = false;

        turned.Insert(0, page);
        page.SetTurned();
        UpdatePile();

        if (turnSound != null) AudioSource.PlayClipAtPoint(turnSound, page.transform.position, 0.7f);

        // too many pages on the spiral: the oldest one goes away
        while (turned.Count > keepPages)
        {
            NotepadPage oldest = turned[turned.Count - 1];
            turned.RemoveAt(turned.Count - 1);
            oldest.FallOff();
        }
    }

    // a short press on a page
    public void OnPagePressed(NotepadPage page)
    {
        if (page == current)
        {
            if (CanTurn) TurnPage();
            else if (gameLoop != null) gameLoop.OnNotebookPressed();
            return;
        }

        int index = turned.IndexOf(page);
        if (index < 0) return;

        // like in a book: a page in front goes back over the spiral,
        // a page behind the spiral brings the next older page back to the front
        if (index < leafedBack) leafedBack--;
        else if (leafedBack < turned.Count) leafedBack++;
        leafedBackTime = Time.time;
        UpdatePile();
        if (turnSound != null) AudioSource.PlayClipAtPoint(turnSound, page.transform.position, 0.5f);
    }

    // a turned page was carried by hand to the front (or back behind the spiral)
    public void OnPageCarried(NotepadPage page, bool toFront)
    {
        int index = turned.IndexOf(page);
        if (index < 0) return;
        if (toFront && index >= leafedBack) leafedBack = index + 1;
        else if (!toFront && index < leafedBack) leafedBack = index;
        leafedBackTime = Time.time;
        UpdatePile();
    }

    // all the pages brought to the front go back behind the spiral
    void LeafForward()
    {
        if (leafedBack == 0) return;
        leafedBack = 0;
        UpdatePile();
        if (turnSound != null && turned.Count > 0) AudioSource.PlayClipAtPoint(turnSound, turned[0].transform.position, 0.5f);
    }

    // a turned page was pulled off the spiral: it is crumpled in the hand
    public void TearOff(NotepadPage page, IXRSelectInteractor hand)
    {
        int index = turned.IndexOf(page);
        if (index >= 0 && index < leafedBack) leafedBack--;
        turned.Remove(page);
        UpdatePile();

        Vector3 where = hand != null ? hand.transform.position : page.transform.position;
        CrumpledPaper.Spawn(page.paper != null ? page.paper.sharedMaterial : null, where, hand, page.Manager, ballHangBelow);
        Feedback.Play("paper_tear", where, hand != null ? hand.transform : null);
        if (crumpleSound != null) AudioSource.PlayClipAtPoint(crumpleSound, where);

        Destroy(page.gameObject);
    }

    void UpdatePile()
    {
        for (int i = 0; i < turned.Count; i++)
        {
            // in front: lying on the page in use, the older one on top
            if (i < leafedBack) turned[i].SetRestAngle(0.8f + i * 0.4f);
            else turned[i].SetRestAngle(Mathf.Min(pageBehindAngle + (i - leafedBack) * pileSpacing, 179f));
        }
    }

    // ================= stamp =================

    // The stamp touched a page. Only the order waiting on the page in front can be stamped.
    public bool TryStamp(NotepadPage page, Vector3 point, Vector3 stampForward)
    {
        if (page != current || gameLoop == null) return false;
        if (gameLoop.state != GameLoop.State.OrderWaiting) return false;

        page.AddStampMark(stampInkMaterial, point, stampForward, stampMarkSize);
        if (stampSound != null) AudioSource.PlayClipAtPoint(stampSound, point);

        gameLoop.OnOrderStamped();
        return true;
    }
}
