using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;

// Makes the hands feel real:
//
// - The palm is around the controller, so the objects are held in the palm.
// - Every finger closes until it touches the object in the hand.
// - The hand stops on tables and walls. The object in the hand stops with it.
//
// It works after the Animator (LateUpdate). HandAnimatorDriver reads the buttons.
[RequireComponent(typeof(HandAnimatorDriver))]
public class HandFit : MonoBehaviour
{
    [Header("Place on the controller (left hand, the right one is mirrored)")]
    public Transform handModel;
    [Tooltip("Middle of the closed fist, from the controller")]
    public Vector3 gripPosition = new Vector3(0f, -0.012f, -0.04f);
    [Tooltip("Fingers down (degrees)")]
    public float pitch = 14f;
    [Tooltip("Palm turned down (degrees, 0 = the palm looks at the other hand)")]
    public float roll = 20f;

    [Header("Fingers")]
    public float fingerSpeed = 14f;
    [Range(0f, 1f)] public float relaxed = 0.24f;   // an empty hand is never completely straight
    public float fingerRadius = 0.0075f;
    public Vector3 thumbCurl = new Vector3(0f, 0f, 0f);

    [Tooltip("Where the bouquet is held, from its base")]
    public Vector3 bouquetNeck = new Vector3(0f, 0.05f, 0f);

    [Header("Solid things")]
    public bool stopOnSolids = true;
    public float palmRadius = 0.035f;
    [Tooltip("If the real hand is this far from the drawn one, the drawn one jumps to it")]
    public float maxDistance = 0.35f;

    // middle of the closed fist in the hand model
    static readonly Vector3 FistCenter = new Vector3(-0.003f, -0.018f, 0.030f);
    static readonly string[] FingerNames = { "Thumb", "Index", "Middle", "Ring", "Pinky" };

    class Finger
    {
        public Transform[] bones = new Transform[3];
        public Quaternion[] open = new Quaternion[3];
        public Quaternion[] closed = new Quaternion[3];
        public float curl;
        public float stop = 1f;      // where it touches the object
    }

    readonly Finger[] fingers = new Finger[5];
    HandAnimatorDriver driver;
    NearFarInteractor interactor;
    Transform grip;
    Transform rig;
    Vector3 lastInRig;
    bool hasLast;
    IXRSelectInteractable held;
    float heldTime;

    static readonly RaycastHit[] hits = new RaycastHit[24];
    static readonly Collider[] touched = new Collider[24];
    static readonly Dictionary<Collider, bool> solids = new Dictionary<Collider, bool>();

    void Start()
    {
        driver = GetComponent<HandAnimatorDriver>();
        interactor = transform.parent.GetComponentInChildren<NearFarInteractor>(true);
        rig = transform.parent.parent;
        solids.Clear();

        ReadFingers();
        PlaceHand();

        // objects are taken and held in the palm
        grip = new GameObject("Palm").transform;
        grip.SetParent(transform, false);
        grip.localPosition = gripPosition;
        if (interactor != null)
        {
            interactor.interactionAttachController.transformToFollow = grip;
            SphereInteractionCaster near = interactor.GetComponent<SphereInteractionCaster>();
            if (near != null) near.castOrigin = grip;
            interactor.selectEntered.AddListener(HoldByStem);
        }
    }

    void OnDestroy()
    {
        if (interactor != null) interactor.selectEntered.RemoveListener(HoldByStem);
    }

    void PlaceHand()
    {
        Quaternion turn = Quaternion.AngleAxis(pitch, Vector3.right) * Quaternion.AngleAxis(-roll, Vector3.forward)
                        * Quaternion.LookRotation(Vector3.back, Vector3.left);
        handModel.localRotation = turn;
        handModel.localPosition = gripPosition - turn * FistCenter;
    }

    // The open and the closed hand are taken from the animations.
    void ReadFingers()
    {
        Animator animator = driver.animator;
        AnimationClip open = null, closed = null;
        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
        {
            if (clip.name.EndsWith("Idle")) open = clip;
            if (clip.name.EndsWith("Fist")) closed = clip;
        }

        Transform[] all = animator.GetComponentsInChildren<Transform>();
        for (int f = 0; f < 5; f++)
        {
            fingers[f] = new Finger();
            for (int b = 0; b < 3; b++)
            {
                string boneName = FingerNames[f] + ".0" + (b + 1);
                for (int i = 0; i < all.Length; i++) if (all[i].name == boneName) fingers[f].bones[b] = all[i];
            }
        }

        closed.SampleAnimation(animator.gameObject, closed.length);
        SaveFingers(false);
        open.SampleAnimation(animator.gameObject, open.length);
        SaveFingers(true);

        // the thumb does not move in the animations
        for (int b = 0; b < 3; b++)
        {
            fingers[0].closed[b] = fingers[0].open[b] * Quaternion.Euler(thumbCurl);
        }
        animator.enabled = false;   // from here on the fingers are moved by this script
    }

    void SaveFingers(bool open)
    {
        for (int f = 0; f < 5; f++)
        {
            for (int b = 0; b < 3; b++)
            {
                Quaternion turn = fingers[f].bones[b].localRotation;
                if (open) fingers[f].open[b] = turn; else fingers[f].closed[b] = turn;
            }
        }
    }

    void LateUpdate()
    {
        MoveHand();
        FitFingers();
    }

    // ================= stop on tables and walls =================

    void MoveHand()
    {
        transform.localPosition = Vector3.zero;
        if (!stopOnSolids) return;

        Vector3 palm = transform.TransformPoint(gripPosition);
        Vector3 from = rig.TransformPoint(lastInRig);
        Vector3 place = palm;
        if (hasLast && (palm - from).sqrMagnitude < maxDistance * maxDistance) place = Slide(from, palm);

        lastInRig = rig.InverseTransformPoint(place);
        hasLast = true;
        transform.position += place - palm;
    }

    // Goes from the last place to the new one. When it touches something, it slides along it.
    Vector3 Slide(Vector3 from, Vector3 to)
    {
        const float Skin = 0.002f;
        for (int step = 0; step < 3; step++)
        {
            Vector3 way = to - from;
            float length = way.magnitude;
            if (length < 0.0001f) return from;
            Vector3 direction = way / length;

            int count = Physics.SphereCastNonAlloc(from, palmRadius, direction, hits, length + Skin, ~0, QueryTriggerInteraction.Ignore);
            int first = -1;
            for (int i = 0; i < count; i++)
            {
                if (hits[i].distance <= 0f || !IsSolid(hits[i].collider)) continue;
                if (first < 0 || hits[i].distance < hits[first].distance) first = i;
            }
            if (first < 0) return to;

            from += direction * Mathf.Max(0f, hits[first].distance - Skin);
            to = from + Vector3.ProjectOnPlane(to - from, hits[first].normal);
        }
        return from;
    }

    // Tables, walls and vases are solid. Things to grab or press and the player are not.
    static bool IsSolid(Collider c)
    {
        bool solid;
        if (solids.TryGetValue(c, out solid)) return solid;
        solid = c.GetComponentInParent<XRBaseInteractable>() == null
             && c.GetComponentInParent<CharacterController>() == null
             && (c.attachedRigidbody == null || c.attachedRigidbody.isKinematic);
        solids[c] = solid;
        return solid;
    }

    // ================= fingers =================

    void FitFingers()
    {
        IXRSelectInteractable now = interactor != null && interactor.hasSelection ? interactor.interactablesSelected[0] : null;
        if (now != held)
        {
            held = now;
            heldTime = 0f;
            for (int f = 0; f < 5; f++) fingers[f].stop = 1f;
        }

        // the object needs a moment to come into the hand, then the fingers stay where they touch it
        if (held != null && heldTime < 0.5f)
        {
            heldTime += Time.deltaTime;
            Physics.SyncTransforms();
            for (int f = 0; f < 5; f++) FindStop(fingers[f]);
        }

        float blend = 1f - Mathf.Exp(-fingerSpeed * Time.deltaTime);
        for (int f = 0; f < 5; f++)
        {
            float target;
            if (held != null) target = fingers[f].stop;
            else if (f == 0) target = Mathf.Max(driver.GripValue, driver.TriggerValue) * 0.8f;
            else target = f == 1 ? driver.TriggerValue : driver.GripValue;
            if (held == null) target = Mathf.Max(target, relaxed + f * 0.02f);

            fingers[f].curl = Mathf.Lerp(fingers[f].curl, target, blend);
            Bend(fingers[f], fingers[f].curl);
        }
    }

    // Flowers, the bouquet, the stamp and the receiver have a thin handle inside a bigger grab area.
    // Returns the radius of that handle, or 0 when the fingers just stop on the colliders.
    float ThinHandle(out Vector3 along)
    {
        along = held.transform.up;
        if (held.transform.GetComponent<FlowerItem>() != null) return 0.004f;
        if (held.transform.GetComponent<TakenStamp>() != null) return 0.013f;
        if (held.transform.GetComponent<Bouquet>() != null) return 0.018f;
        along = held.transform.right;
        if (held.transform.GetComponent<PhoneReceiver>() != null) return 0.014f;
        CleaningTool tool = held.transform.GetComponent<CleaningTool>();   // the broom, the dustpan
        if (tool != null)
        {
            along = tool.holdPoint.up;
            return tool.handleRadius;
        }
        return 0f;
    }

    // A flower is always held by the stem, under the head. The stamp is held by its knob.
    // The bouquet is held under the ribbon, flowers up and a bit forward, so the arm is not in the paper.
    void HoldByStem(SelectEnterEventArgs args)
    {
        XRGrabInteractable grab = args.interactableObject as XRGrabInteractable;
        if (grab == null || !grab.useDynamicAttach) return;
        Transform attach = grab.GetAttachTransform(interactor);
        if (attach == null || attach == grab.transform) return;

        FlowerItem flower = grab.GetComponent<FlowerItem>();
        CapsuleCollider knob = grab.GetComponent<TakenStamp>() != null ? grab.GetComponent<CapsuleCollider>() : null;
        Transform head = flower != null ? flower.transform.Find("Head") : null;
        Bouquet bouquet = grab.GetComponent<Bouquet>();
        if (bouquet != null)
        {
            Transform hand = interactor.GetAttachTransform(grab);
            Quaternion now = bouquet.transform.rotation;
            // the side with the ribbon bow looks at the player
            Vector3 up = grip.up + grip.forward * 0.5f;
            Quaternion wanted = Quaternion.LookRotation(Vector3.ProjectOnPlane(grip.forward, up), up);
            attach.position = bouquet.transform.TransformPoint(bouquetNeck);
            attach.rotation = now * Quaternion.Inverse(wanted) * hand.rotation;
        }
        else if (knob != null) attach.position = knob.transform.TransformPoint(knob.center);
        else if (head != null) attach.position = StemPoint(flower, head, attach.position);
        else return;

        // the grab already measured the old point: measure again
        if (grab.interactorsSelecting.Count > 1) return;
        for (int i = 0; i < grab.singleGrabTransformersCount; i++) grab.GetSingleGrabTransformerAt(i).OnGrab(grab);
    }

    static Vector3 StemPoint(FlowerItem flower, Transform head, Vector3 taken)
    {

        // heights along the stem, from the bottom of the flower
        Vector3 up = flower.transform.up;
        float headBottom = float.MaxValue;
        foreach (MeshFilter part in head.GetComponentsInChildren<MeshFilter>())
        {
            Bounds b = part.sharedMesh.bounds;
            Vector3 low = part.transform.TransformPoint(b.center) - up * (b.extents.y * part.transform.lossyScale.y);
            headBottom = Mathf.Min(headBottom, Vector3.Dot(low - flower.transform.position, up));
        }
        float height = Vector3.Dot(taken - flower.transform.position, up);
        height = Mathf.Clamp(height, Mathf.Min(0.06f, headBottom * 0.5f), headBottom - 0.07f);
        return flower.transform.position + up * height;
    }

    static void Bend(Finger finger, float curl)
    {
        for (int b = 0; b < 3; b++) finger.bones[b].localRotation = Quaternion.Slerp(finger.open[b], finger.closed[b], curl);
    }

    // Closes the finger step by step until it touches the object.
    void FindStop(Finger finger)
    {
        const int Steps = 14;
        finger.stop = 1f;
        for (int s = 0; s <= Steps; s++)
        {
            float curl = s / (float)Steps;
            Bend(finger, curl);
            Vector3 middle = finger.bones[1].position;
            Vector3 end = finger.bones[2].position;
            Vector3 tip = end + (end - middle) * 0.7f;
            if (Touches(tip) || Touches(end) || Touches((middle + end) * 0.5f))
            {
                finger.stop = curl;
                return;
            }
        }
    }

    bool Touches(Vector3 point)
    {
        Vector3 along;
        float radius = ThinHandle(out along);
        if (radius > 0f)
        {
            Transform attach = held.GetAttachTransform(interactor);
            return Vector3.Cross(point - attach.position, along).magnitude < radius + fingerRadius;
        }

        int count = Physics.OverlapSphereNonAlloc(point, fingerRadius, touched, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (touched[i].transform.IsChildOf(held.transform)) return true;
        }
        return false;
    }
}
