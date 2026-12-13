using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// One page of the order notepad. It turns around the spiral (its pivot is on the spiral).
// Grab it and it follows your hand, like the wrapping paper on the roll:
// - the page in front: lift it over the spiral to turn it (only when a clean page is needed)
// - a turned page: pull it away from the spiral to tear it off and crumple it
[RequireComponent(typeof(XRSimpleInteractable))]
public class NotepadPage : MonoBehaviour
{
    [Header("Parts")]
    public TextMeshPro text;
    public Renderer paper;            // the front of the page
    public Transform marks;           // stamp marks go here

    [Header("Page")]
    public Vector2 size = new Vector2(0.11f, 0.16f);   // width, length (meters)
    public float topEdge = 0.003f;    // the top edge is this far past the spiral

    [Header("Hand")]
    [Tooltip("Pull a turned page this far away from the spiral to tear it off (meters)")]
    public float tearPull = 0.1f;
    [Tooltip("Lift the page in front past this angle and it turns by itself")]
    public float turnAngle = 22f;
    public float fallSpeed = 420f;    // degrees per second when the page falls in place

    Notepad notepad;
    XRSimpleInteractable handle;
    IXRSelectInteractor hand;

    float angle;
    float restAngle;
    bool isTurned;
    Coroutine moving;

    float grabOffset;
    float grabDistance;
    float grabTime;
    float grabAngle;
    int markCount;

    public bool IsTurned { get { return isTurned; } }
    public XRInteractionManager Manager { get { return handle != null ? handle.interactionManager : null; } }

    public void Init(Notepad owner)
    {
        notepad = owner;
        SetAngle(0f);
    }

    void Awake()
    {
        handle = GetComponent<XRSimpleInteractable>();
        handle.selectEntered.AddListener(OnGrab);
        handle.selectExited.AddListener(OnRelease);

        // the back of the paper: the holes are next to the spiral, like on the front
        Transform back = transform.Find("PaperBack");
        if (back != null) back.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
    }

    void OnDestroy()
    {
        if (handle != null)
        {
            handle.selectEntered.RemoveListener(OnGrab);
            handle.selectExited.RemoveListener(OnRelease);
        }
    }

    // ================= hand =================

    void OnGrab(SelectEnterEventArgs args)
    {
        if (notepad == null) return;
        Stop();
        hand = args.interactorObject;

        Vector2 p = HandOnSide();
        grabOffset = angle - AngleOf(p);
        grabDistance = p.magnitude;
        grabTime = Time.time;
        grabAngle = angle;
    }

    void OnRelease(SelectExitEventArgs args)
    {
        if (hand == null) return;
        hand = null;

        bool shortPress = Time.time - grabTime < 0.5f && Mathf.Abs(angle - grabAngle) < 12f;

        if (!isTurned)
        {
            if (angle > turnAngle && notepad.CanTurn) notepad.TurnPage();
            else if (shortPress) { MoveTo(0f); notepad.OnPagePressed(this); }
            else MoveTo(0f);
        }
        else
        {
            // a click leafs, a page carried over the spiral stays on that side
            if (shortPress) notepad.OnPagePressed(this);
            else notepad.OnPageCarried(this, angle < 90f);
            MoveTo(restAngle);
        }
    }

    void Update()
    {
        if (hand == null) return;

        Vector2 p = HandOnSide();
        float target = AngleOf(p) + grabOffset;

        if (!isTurned)
        {
            // the page only lifts when it is time to turn it
            float max = notepad.CanTurn ? 175f : 0f;
            SetAngle(Mathf.Clamp(target, 0f, max));

            // lifted a little: the page goes over the spiral by itself
            if (notepad.CanTurn && angle > turnAngle)
            {
                IXRSelectInteractor turningHand = hand;
                hand = null;
                if (handle.isSelected) handle.interactionManager.SelectExit(turningHand, (IXRSelectInteractable)handle);
                notepad.TurnPage();
            }
        }
        else
        {
            SetAngle(Mathf.Clamp(target, 0.5f, 186f));

            // pulled away from the spiral: the page tears off
            if (p.magnitude - grabDistance > tearPull)
            {
                IXRSelectInteractor tearingHand = hand;
                hand = null;
                if (handle.isSelected) handle.interactionManager.SelectExit(tearingHand, (IXRSelectInteractable)handle);
                notepad.TearOff(this, tearingHand);
            }
        }
    }

    // hand position seen from the side of the spiral: x = toward the player, y = up
    Vector2 HandOnSide()
    {
        Transform hinge = transform.parent != null ? transform.parent : transform;
        Vector3 local = hinge.InverseTransformPoint(hand.transform.position);
        return new Vector2(-local.z, local.y);
    }

    // 0 = lying on the notepad, 90 = straight up, 180 = lying behind the spiral
    static float AngleOf(Vector2 p)
    {
        float a = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
        if (a < -90f) a += 360f;   // behind the spiral and lower than it
        return a;
    }

    // ================= turning =================

    public void SetTurned()
    {
        isTurned = true;
    }

    public void SetRestAngle(float value)
    {
        restAngle = value;
        if (hand == null) MoveTo(restAngle);
    }

    // too old: the page falls behind the notepad and is gone
    public void FallOff()
    {
        if (hand != null && handle.isSelected) handle.interactionManager.SelectExit(hand, (IXRSelectInteractable)handle);
        hand = null;
        handle.enabled = false;
        Stop();
        moving = StartCoroutine(FallAndRemove());
    }

    IEnumerator FallAndRemove()
    {
        // slides down under the pile, then it is gone
        float end = angle + 4f;
        while (angle < end - 0.01f)
        {
            SetAngle(Mathf.MoveTowards(angle, end, 8f * Time.deltaTime));
            yield return null;
        }
        Destroy(gameObject);
    }

    void MoveTo(float target)
    {
        Stop();
        moving = StartCoroutine(MoveRoutine(target));
    }

    IEnumerator MoveRoutine(float target)
    {
        while (Mathf.Abs(angle - target) > 0.05f)
        {
            SetAngle(Mathf.MoveTowards(angle, target, fallSpeed * Time.deltaTime));
            yield return null;
        }
        SetAngle(target);
        moving = null;
    }

    void Stop()
    {
        if (moving != null) StopCoroutine(moving);
        moving = null;
    }

    void SetAngle(float value)
    {
        angle = value;
        transform.localRotation = Quaternion.Euler(angle, 0f, 0f);
    }

    // ================= stamp mark =================

    // The ink of the stamp, where the stamp touched the page, turned like the stamp.
    public void AddStampMark(Material ink, Vector3 worldPoint, Vector3 stampForward, Vector2 markSize)
    {
        if (marks == null) marks = transform;

        Vector3 point = transform.InverseTransformPoint(worldPoint);
        Vector3 forward = transform.InverseTransformDirection(stampForward);
        float yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

        // keep the whole mark on the paper
        float bottom = topEdge - size.y;
        float halfX = size.x / 2f - markSize.x * 0.45f;
        point.x = Mathf.Clamp(point.x, -halfX, halfX);
        point.z = Mathf.Clamp(point.z, bottom + markSize.y * 0.55f, topEdge - 0.018f - markSize.y * 0.45f);
        point.y = marks.localPosition.y + 0.00012f * markCount;

        GameObject mark = GameObject.CreatePrimitive(PrimitiveType.Quad);
        mark.name = "StampMark";
        Destroy(mark.GetComponent<Collider>());
        mark.transform.SetParent(transform, false);
        mark.transform.localPosition = point;
        mark.transform.localRotation = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
        mark.transform.localScale = new Vector3(markSize.x, markSize.y, 1f);
        mark.transform.SetParent(marks, true);

        Renderer r = mark.GetComponent<Renderer>();
        r.sharedMaterial = ink;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        markCount++;
    }
}
