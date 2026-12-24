using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The dustpan. Let go of it and it lies flat on the floor; whatever is swept to its front edge goes in.
// In the hand it turns and tilts with the wrist; small tilts are ignored, so it is easy to keep flat.
// Close to the floor it puts its front edge down by itself and scoops.
// Hold it over the bin, or tip it above the bin, and it empties. The trigger throws everything on the floor.
[DefaultExecutionOrder(50)]   // after the hands (HandFit)
public class Dustpan : CleaningTool
{
    [Header("Inside")]
    [Tooltip("Where the collected pieces lie (its Z points to the front edge)")]
    public Transform content;
    [Tooltip("Middle and half size of the area that takes things, seen from the dustpan")]
    public Vector3 scoopCenter = new Vector3(0f, 0.04f, 0.03f);
    public Vector3 scoopHalfSize = new Vector3(0.15f, 0.05f, 0.15f);
    public float pieceSize = 0.11f;     // longer pieces are made smaller, so they fit

    [Header("Tilt")]
    [Tooltip("Tilts smaller than this are made smaller (degrees)")]
    public float easyTilt = 25f;
    [Tooltip("With the hand lower than this (meters), the front edge goes to the floor")]
    public float floorHelp = 0.3f;
    public float mostFloorTilt = 25f;

    [Header("Emptying")]
    public TrashBin trashBin;           // found by itself if empty
    [Tooltip("How close to the bin (meters) the dustpan empties")]
    public float binReach = 0.1f;
    [Tooltip("Tipped this much (degrees), it can be higher above the bin")]
    public float tipAngle = 35f;
    public float tipHeight = 0.5f;

    static readonly Vector3 FrontEdge = new Vector3(0f, 0f, 0.135f);
    static readonly Vector3[] Corners =
    {
        new Vector3(-0.15f, 0f, 0.135f), new Vector3(0.15f, 0f, 0.135f),
        new Vector3(-0.15f, 0f, -0.12f), new Vector3(0.15f, 0f, -0.12f),
        new Vector3(0f, 0.05f, -0.3f)
    };

    readonly Collider[] hits = new Collider[64];
    readonly List<Transform> pieces = new List<Transform>();
    Bounds binBounds;
    float restPitch;      // how the wrist was when it took the dustpan: this is flat
    float nextSound;
    public bool HasPieces { get { return pieces.Count > 0; } }
    bool justSpilled;     // it does not take the same things back until it moves away
    Vector3 spillPlace;

    protected override void Start()
    {
        base.Start();
        if (trashBin == null) trashBin = FindFirstObjectByType<TrashBin>();
        if (trashBin != null)
        {
            binBounds = FloorMess.BoundsOf(trashBin.transform);
            binBounds.Expand(binReach * 2f);
        }
    }

    protected override void Update()
    {
        base.Update();
        if (IsHeld && trashBin != null && pieces.Count > 0 && IsOverBin()) Empty();
    }

    // ================= in the hand =================

    protected override void OnTaken()
    {
        restPitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(-Hand.forward.y, -1f, 1f)) * Mathf.Rad2Deg, 0f, 40f);
    }

    protected override Quaternion HeldRotation(Vector3 direction)
    {
        // taken from the floor the wrist points down; standing up it does not any more
        float height = PalmHeight;
        float rest = restPitch * Mathf.InverseLerp(0.7f, 0.3f, height);

        Quaternion flat = Quaternion.LookRotation(direction);
        Quaternion tilt = Quaternion.Inverse(flat) * Hand.rotation * Quaternion.Inverse(Quaternion.Euler(rest, 0f, 0f));

        // small tilts are smaller, bigger ones follow the wrist exactly
        float angle;
        Vector3 axis;
        tilt.ToAngleAxis(out angle, out axis);
        if (angle > 180f) angle -= 360f;
        tilt = Quaternion.AngleAxis(angle * Mathf.SmoothStep(0f, 1f, Mathf.Abs(angle) / easyTilt), axis);

        // close to the floor the front edge goes down to it, unless the wrist clearly lifts it or turns it to a side
        float lifted = Mathf.Asin(Mathf.Clamp((tilt * Vector3.forward).y, -1f, 1f)) * Mathf.Rad2Deg;
        float sideways = Mathf.Abs(Mathf.Asin(Mathf.Clamp((tilt * Vector3.right).y, -1f, 1f))) * Mathf.Rad2Deg;
        float help = Mathf.InverseLerp(floorHelp, floorHelp - 0.1f, height)
                   * Mathf.InverseLerp(50f, 30f, Mathf.Max(lifted, sideways));
        Quaternion onFloor = Quaternion.Euler(Mathf.Clamp(EdgeDownAngle(height), 0f, mostFloorTilt), 0f, 0f);

        return flat * Quaternion.Slerp(tilt, onFloor, Mathf.SmoothStep(0f, 1f, help));
    }

    // How much it leans forward when the front edge touches the floor and the hand is this high
    float EdgeDownAngle(float height)
    {
        Vector3 arm = FrontEdge - holdPoint.localPosition;
        float length = new Vector2(arm.y, arm.z).magnitude;
        return (Mathf.Asin(Mathf.Clamp01(height / length)) - Mathf.Atan2(-arm.y, arm.z)) * Mathf.Rad2Deg;
    }

    protected override float LowestPoint()
    {
        float lowest = float.MaxValue;
        for (int i = 0; i < Corners.Length; i++) lowest = Mathf.Min(lowest, transform.TransformPoint(Corners[i]).y);
        return lowest;
    }

    // ================= collecting =================

    void FixedUpdate()
    {
        if (justSpilled && Vector3.Distance(transform.position, spillPlace) > 0.3f) justSpilled = false;
        if (justSpilled) return;

        bool flat = transform.up.y > 0.6f;
        if (!flat || transform.position.y > floorHeight + 0.08f) return;

        int count = Physics.OverlapBoxNonAlloc(transform.TransformPoint(scoopCenter), scoopHalfSize, hits, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Rigidbody item = hits[i].attachedRigidbody;
            if (FloorMess.IsMess(item)) Take(item);
        }
    }

    void Take(Rigidbody item)
    {
        Transform piece = FloorMess.PickUp(item);
        piece.SetParent(content, true);

        Vector3 size = FloorMess.BoundsOf(piece).size;
        float longest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
        float scale = longest > pieceSize ? pieceSize / longest : 1f;

        // spread over the pan, a bit higher when there are more
        float height = 0.018f + Mathf.Min(pieces.Count, 20) * 0.002f;
        Vector3 place = new Vector3(Random.Range(-0.08f, 0.08f), height, Random.Range(-0.05f, 0.05f));
        pieces.Add(piece);
        StartCoroutine(FloorMess.MoveInto(piece, content, place, scale, 0.18f));

        if (Time.time >= nextSound)
        {
            nextSound = Time.time + 0.12f;
            Feedback.Play("dustpan_collect", content.position, Hand);
        }
    }

    // ================= emptying =================

    bool IsOverBin()
    {
        if (binBounds.Contains(content.position)) return true;
        if (Vector3.Angle(transform.up, Vector3.up) < tipAngle) return false;

        Vector3 edge = transform.TransformPoint(FrontEdge);
        return edge.x > binBounds.min.x && edge.x < binBounds.max.x
            && edge.z > binBounds.min.z && edge.z < binBounds.max.z
            && edge.y > binBounds.center.y && edge.y < binBounds.max.y + tipHeight;
    }

    void Empty()
    {
        Feedback.Play("trash_throw", trashBin.transform.position, Hand);
        for (int i = 0; i < pieces.Count; i++)
        {
            if (pieces[i] == null) continue;
            pieces[i].SetParent(null, true);
            StartCoroutine(DropInBin(pieces[i], i * 0.03f));
        }
        pieces.Clear();
    }

    protected override void OnTriggerPulled()
    {
        if (pieces.Count == 0) return;
        if (trashBin != null && IsOverBin()) Empty();
        else Spill();
    }

    // Everything slides out over the front edge
    void Spill()
    {
        Feedback.Play("dustpan_collect", content.position, Hand);
        justSpilled = true;
        spillPlace = transform.position;

        Vector3 away = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        for (int i = 0; i < pieces.Count; i++)
        {
            if (pieces[i] == null) continue;
            Vector3 place = pieces[i].position;
            place.y = Mathf.Max(place.y, floorHeight + 0.05f);
            pieces[i].position = place;
            FloorMess.LetGo(pieces[i], away * Random.Range(0.7f, 1.3f) + Vector3.up * 0.4f);
        }
        pieces.Clear();
    }

    IEnumerator DropInBin(Transform piece, float delay)
    {
        yield return new WaitForSeconds(delay);
        if (piece == null) yield break;

        Vector3 middle = trashBin.transform.InverseTransformPoint(binBounds.center);
        yield return FloorMess.MoveInto(piece, trashBin.transform, middle, 0.5f, 0.3f);
        if (piece != null) Destroy(piece.gameObject);
    }

    protected override void OnShopClosed()
    {
        base.OnShopClosed();
        for (int i = 0; i < pieces.Count; i++)
        {
            if (pieces[i] != null) Destroy(pieces[i].gameObject);
        }
        pieces.Clear();
    }

    // ================= putting it down =================

    // It lies flat on whatever is under it (the floor, a table) and stays still while the player sweeps
    protected override void PutDown()
    {
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.ProjectOnPlane(transform.up, Vector3.up);

        Vector3 position = transform.position;
        position.y = HeightUnder(position + Vector3.up * 0.1f);
        float fall = Mathf.Sqrt(2f * Mathf.Max(0.02f, transform.position.y - position.y) / 9.81f);
        MoveTo(position, Quaternion.LookRotation(forward), Mathf.Max(0.12f, fall), "dustpan_down");
    }

    float HeightUnder(Vector3 from)
    {
        float height = floorHeight;
        RaycastHit[] below = Physics.RaycastAll(from, Vector3.down, 5f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < below.Length; i++)
        {
            Collider surface = below[i].collider;
            if (surface.attachedRigidbody != null || surface is CharacterController) continue;   // loose things, the player
            if (below[i].point.y > height) height = below[i].point.y;
        }
        return height;
    }
}
