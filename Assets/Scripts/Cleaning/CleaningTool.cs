using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// A tool that hangs on the rack in the corner (the broom, the dustpan).
// Picked up any way, it turns by itself to the right position for working (see HeldRotation).
// The hand stays on one spot of the handle and the drawn hand turns to close around it.
// Let go of it near its place and it hangs itself back. When the shop closes for the night,
// it goes back to the rack too. The bin does not take it.
[RequireComponent(typeof(XRGrabInteractable), typeof(Rigidbody))]
public abstract class CleaningTool : MonoBehaviour
{
    [Header("In the hand")]
    [Tooltip("The spot on the handle that stays in the hand. Its Y goes along the handle, to the side of the thumb")]
    public Transform holdPoint;
    public float handleRadius = 0.0135f;   // the fingers close on it (HandFit)
    public float turnSpeed = 12f;          // how fast it straightens up when it is taken
    public float followSpeed = 30f;        // how fast it follows the hand after that
    [Tooltip("How far the drawn hand can turn from the real one to hold the handle (degrees)")]
    public float mostHandTurn = 70f;

    [Header("Place on the rack")]
    [Tooltip("Let go of the tool this close to its place (meters) and it hangs itself back")]
    public float snapDistance = 0.5f;
    public float hangTime = 0.25f;

    protected XRGrabInteractable grab;
    protected Rigidbody body;
    protected float floorHeight;     // the rack prefab stands on the floor

    Vector3 homePosition;
    Quaternion homeRotation;
    Coroutine moving;
    bool atHome = true;
    Collider[] colliders;
    GameLoop gameLoop;
    GameLoop.State lastState;

    HandFit fit;                 // the drawn hand that holds the tool
    Vector3 openHandPosition;    // its place when it holds nothing
    Quaternion openHandRotation;
    Quaternion handTurn;
    float heldFor;

    public bool IsHeld { get { return grab.isSelected; } }
    public bool IsAtHome { get { return atHome; } }   // on the rack

    protected Transform Hand
    {
        get { return grab.interactorsSelecting.Count > 0 ? grab.interactorsSelecting[0].transform : null; }
    }

    // Middle of the palm
    protected Vector3 Palm
    {
        get { return fit != null ? fit.transform.TransformPoint(fit.gripPosition) : Hand.position; }
    }

    protected float PalmHeight { get { return Palm.y - floorHeight; } }

    protected virtual void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        body = GetComponent<Rigidbody>();
        colliders = GetComponentsInChildren<Collider>();
        homePosition = transform.position;
        homeRotation = transform.rotation;
        floorHeight = transform.parent != null ? transform.parent.position.y : 0f;

        body.isKinematic = true;
        grab.throwOnDetach = false;
        grab.useDynamicAttach = false;
        grab.attachTransform = holdPoint;
        // the toolkit keeps the distance to the hand from the moment of the grab, which is wrong
        // once the tool turns, so this script moves and turns the tool
        grab.trackPosition = false;
        grab.trackRotation = false;
        grab.selectEntered.AddListener(OnGrabbed);
        grab.selectExited.AddListener(OnReleased);
        grab.activated.AddListener(OnTrigger);
    }

    void OnEnable() { Application.onBeforeRender += FollowHand; }
    void OnDisable() { Application.onBeforeRender -= FollowHand; }

    protected virtual void Start()
    {
        gameLoop = FindFirstObjectByType<GameLoop>();
        if (gameLoop != null) lastState = gameLoop.state;
    }

    protected virtual void OnDestroy()
    {
        if (grab == null) return;
        grab.selectEntered.RemoveListener(OnGrabbed);
        grab.selectExited.RemoveListener(OnReleased);
        grab.activated.RemoveListener(OnTrigger);
    }

    protected virtual void Update()
    {
        if (gameLoop == null) return;
        if (gameLoop.state != lastState)
        {
            lastState = gameLoop.state;
            if (lastState == GameLoop.State.Closed) OnShopClosed();
        }
    }

    protected virtual void OnShopClosed()
    {
        if (!IsHeld && !atHome) Hang();
    }

    void OnGrabbed(SelectEnterEventArgs args)
    {
        if (moving != null) StopCoroutine(moving);
        moving = null;
        atHome = false;

        // a long tool in the hand must not push the player or knock things off the tables
        SetTriggers(true);
        heldFor = 0f;
        TakeHand();
        OnTaken();
    }

    protected virtual void OnTaken() { }

    void OnTrigger(ActivateEventArgs args) { OnTriggerPulled(); }

    // The trigger button, while it is in the hand
    protected virtual void OnTriggerPulled() { }

    protected virtual void LateUpdate()
    {
        if (!IsHeld) return;
        heldFor += Time.deltaTime;
        Straighten();
        FollowHand();
        TurnHand();
    }

    // Puts the hold point exactly in the hand. Once more just before drawing, when the hand gets its last position.
    [BeforeRenderOrder(101)]
    protected void FollowHand()
    {
        if (!IsHeld) return;
        transform.position += Palm - holdPoint.position;

        float under = floorHeight - LowestPoint();
        if (under > 0f) transform.position += Vector3.up * under;
    }

    // For tools that must not go through the floor
    protected virtual float LowestPoint() { return float.MaxValue; }

    void Straighten()
    {
        Quaternion wanted = HeldRotation(PointingDirection());
        float speed = Mathf.Lerp(turnSpeed, followSpeed, heldFor / 0.4f);
        transform.rotation = Quaternion.Slerp(transform.rotation, wanted, 1f - Mathf.Exp(-speed * Time.deltaTime));
    }

    // Where the hand points to along the floor. It also works with the hand pointing up or down.
    Vector3 PointingDirection()
    {
        Vector3 direction = Hand.forward - Hand.up * Hand.forward.y;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.01f) direction = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (direction.sqrMagnitude < 0.01f) direction = Vector3.forward;
        return direction.normalized;
    }

    // The working position of the tool, when the hand points in this direction
    protected abstract Quaternion HeldRotation(Vector3 direction);

    // ================= the drawn hand =================

    void TakeHand()
    {
        fit = Hand.parent != null ? Hand.parent.GetComponentInChildren<HandFit>() : null;
        if (fit == null) return;
        openHandPosition = fit.handModel.localPosition;
        openHandRotation = fit.handModel.localRotation;
        handTurn = Quaternion.identity;
    }

    // Turns the drawn hand around the palm until the fist is around the handle
    void TurnHand()
    {
        if (fit == null) return;
        Vector3 fist = openHandRotation * Vector3.left;   // a stick held in the fist goes this way
        Vector3 handle = fit.transform.InverseTransformVector(holdPoint.up).normalized;

        Quaternion wanted = Quaternion.FromToRotation(fist, handle);
        wanted = Quaternion.RotateTowards(Quaternion.identity, wanted, mostHandTurn);
        handTurn = Quaternion.Slerp(handTurn, wanted, 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));

        fit.handModel.localRotation = handTurn * openHandRotation;
        fit.handModel.localPosition = fit.gripPosition + handTurn * (openHandPosition - fit.gripPosition);
    }

    void LeaveHand()
    {
        if (fit == null) return;
        fit.handModel.localPosition = openHandPosition;
        fit.handModel.localRotation = openHandRotation;
        fit = null;
    }

    // ================= putting it back =================

    void OnReleased(SelectExitEventArgs args)
    {
        LeaveHand();
        if (!isActiveAndEnabled) return;

        SetTriggers(false);
        if (IsNearHome()) Hang();
        else PutDown();
    }

    // The tool or the hand that held it is close to the place on the rack
    bool IsNearHome()
    {
        Vector3 holdHome = homePosition + homeRotation * holdPoint.localPosition;
        return Vector3.Distance(transform.position, homePosition) <= snapDistance
            || Vector3.Distance(holdPoint.position, holdHome) <= snapDistance;
    }

    void SetTriggers(bool on)
    {
        for (int i = 0; i < colliders.Length; i++) colliders[i].isTrigger = on;
    }

    // Let go away from the rack
    protected abstract void PutDown();

    void Hang()
    {
        atHome = true;
        MoveTo(homePosition, homeRotation, hangTime, "tool_hang");
    }

    protected void MoveTo(Vector3 position, Quaternion rotation, float duration, string feedbackId)
    {
        if (!body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
        }
        if (moving != null) StopCoroutine(moving);
        moving = StartCoroutine(Move(position, rotation, duration, feedbackId));
    }

    IEnumerator Move(Vector3 position, Quaternion rotation, float duration, string feedbackId)
    {
        Vector3 startPosition = transform.position;
        Quaternion startRotation = transform.rotation;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / duration;
            float k = Mathf.SmoothStep(0f, 1f, t);
            transform.SetPositionAndRotation(Vector3.Lerp(startPosition, position, k), Quaternion.Slerp(startRotation, rotation, k));
            yield return null;
        }
        moving = null;
        Feedback.Play(feedbackId, position);
    }
}
