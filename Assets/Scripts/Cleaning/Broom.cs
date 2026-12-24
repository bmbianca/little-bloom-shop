using UnityEngine;

// The broom. Hold it by the handle and move the bristles over the floor:
// everything loose in front of the bristles is pushed along, into the dustpan or into a pile.
// It stands up by itself in the hand and the bristles look for the floor: the lower the hand, the more the broom
// leans, with the bristles in front of the player. The hand stays on the same spot of the handle.
// Lift the hand and the bristles leave the floor. Turn the wrist to the side to swing them.
[DefaultExecutionOrder(50)]   // after the hands (HandFit)
public class Broom : CleaningTool
{
    [Header("Bristles")]
    [Tooltip("Half size of the brush end that pushes things")]
    public Vector3 bristleHalfSize = new Vector3(0.18f, 0.08f, 0.09f);

    [Header("Handle")]
    [Tooltip("The handle never leans less than this (degrees)")]
    public float leastLean = 15f;
    public float mostLean = 87f;
    public float leanSpeed = 12f;
    [Tooltip("How much a wrist turned to the side swings the bristles (0 = not at all)")]
    public float wristSwing = 0.6f;

    [Header("Finding the grip")]
    [Tooltip("Only when it is taken, the hand slides to a good place on the handle, between these heights (meters from the bristles)")]
    public float lowestHold = 0.35f;
    public float highestHold = 1.3f;
    public float slideSpeed = 1.2f;
    [Tooltip("The grip is not final while the hand is lower than this (meters), so it can be picked up from the floor")]
    public float standingHand = 0.6f;

    [Header("Sweeping")]
    public float minSpeed = 0.15f;     // slower than this nothing moves
    public float maxPushSpeed = 3.5f;
    public float strokeSpeed = 0.25f;   // from this speed on it sounds like sweeping
    public float strokePause = 0.32f;  // seconds between two sweeping sounds

    readonly Collider[] hits = new Collider[64];
    float holdHeight;
    float currentLean;
    Vector3 forward = Vector3.forward;   // along the floor, from the player to the bristles
    bool gripFound;
    float calmTime;
    float lastPalmHeight;
    Vector3 lastBristles;
    Vector3 bristleVelocity;
    bool hasLastBristles;
    float nextStroke;

    // the pivot of the broom is at the end of the bristles
    Vector3 Bristles { get { return transform.position; } }

    bool BristlesOnFloor { get { return Bristles.y < floorHeight + 0.09f; } }

    protected override Quaternion HeldRotation(Vector3 direction)
    {
        Vector3 side = Vector3.Cross(Vector3.up, direction);
        forward = (direction - side * (Vector3.Dot(Hand.up, side) * wristSwing)).normalized;
        return Quaternion.LookRotation(forward) * Quaternion.Euler(-currentLean, 0f, 0f);
    }

    protected override void OnTaken()
    {
        // it is held where the hand took it
        holdHeight = Mathf.Clamp(transform.InverseTransformPoint(Palm).y, lowestHold, highestHold);
        holdPoint.localPosition = Vector3.up * holdHeight;
        currentLean = Mathf.Clamp(Vector3.Angle(transform.up, Vector3.up), leastLean, mostLean);
        gripFound = false;
        calmTime = 0f;
        lastPalmHeight = PalmHeight;
        nextStroke = Time.time + 0.4f;
    }

    protected override void LateUpdate()
    {
        if (IsHeld)
        {
            FindGrip();
            Lean();
        }
        base.LateUpdate();
        if (!IsHeld)
        {
            hasLastBristles = false;
            bristleVelocity = Vector3.zero;
            return;
        }

        MeasureSpeed();

        if (BristlesOnFloor && bristleVelocity.magnitude > strokeSpeed && Time.time >= nextStroke)
        {
            nextStroke = Time.time + strokePause;
            Feedback.Play("broom_sweep", Bristles, Hand);
        }
    }

    // Taken from the floor or by the wrong end, the handle slides once through the hand until the broom
    // has a good length for this player. When the hand is calm, the grip stays like that.
    // If the hand then stays a bit too high and the bristles hang just above the floor, it looks for a new grip.
    void FindGrip()
    {
        float height = PalmHeight;
        float speed = Time.deltaTime > 0f ? Mathf.Abs(height - lastPalmHeight) / Time.deltaTime : 0f;
        lastPalmHeight = height;

        if (gripFound)
        {
            float gap = Bristles.y - floorHeight;
            bool hanging = gap > 0.03f && gap < 0.3f && speed < 0.2f;
            calmTime = hanging ? calmTime + Time.deltaTime : 0f;
            if (calmTime < 0.35f) return;
            gripFound = false;
            calmTime = 0f;
        }

        float shortest = height / Mathf.Cos(25f * Mathf.Deg2Rad);
        float longest = height / Mathf.Cos(35f * Mathf.Deg2Rad);
        bool standing = height > standingHand;

        float wanted = Mathf.Max(holdHeight, shortest);
        if (standing) wanted = Mathf.Min(wanted, longest);
        wanted = Mathf.Clamp(wanted, lowestHold, highestHold);
        holdHeight = Mathf.MoveTowards(holdHeight, wanted, slideSpeed * Time.deltaTime);
        holdPoint.localPosition = Vector3.up * holdHeight;

        bool calm = standing && speed < 0.15f && Mathf.Abs(holdHeight - wanted) < 0.01f;
        calmTime = calm ? calmTime + Time.deltaTime : 0f;
        if (calmTime > 0.3f)
        {
            gripFound = true;
            calmTime = 0f;
        }
    }

    // Leans as much as it takes for the bristles to touch the floor
    void Lean()
    {
        float wanted = Mathf.Clamp(LeanAt(PalmHeight), leastLean, mostLean);
        currentLean = Mathf.Lerp(currentLean, wanted, 1f - Mathf.Exp(-leanSpeed * Time.deltaTime));

        // the bristles can bend a little, not more
        currentLean = Mathf.Clamp(currentLean, Mathf.Min(LeanAt(PalmHeight + 0.02f), mostLean), mostLean);
    }

    float LeanAt(float height)
    {
        return Mathf.Acos(Mathf.Clamp01(height / holdHeight)) * Mathf.Rad2Deg;
    }

    void MeasureSpeed()
    {
        Vector3 bristles = Bristles;
        if (hasLastBristles && Time.deltaTime > 0f)
        {
            Vector3 velocity = (bristles - lastBristles) / Time.deltaTime;
            velocity.y = 0f;
            if (velocity.magnitude > 8f) velocity = Vector3.zero;   // the player teleported
            bristleVelocity = Vector3.Lerp(bristleVelocity, velocity, 0.5f);
        }
        lastBristles = bristles;
        hasLastBristles = true;
    }

    void FixedUpdate()
    {
        if (!IsHeld || !BristlesOnFloor || bristleVelocity.magnitude < minSpeed) return;

        Vector3 direction = bristleVelocity.normalized;
        Vector3 push = Vector3.ClampMagnitude(bristleVelocity * 1.1f, maxPushSpeed);
        Vector3 center = Bristles;
        center.y = Mathf.Max(center.y, floorHeight) + bristleHalfSize.y * 0.5f;

        int count = Physics.OverlapBoxNonAlloc(center, bristleHalfSize, hits, Quaternion.LookRotation(forward), ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            Rigidbody item = hits[i].attachedRigidbody;
            if (!FloorMess.IsMess(item)) continue;

            // what is already behind the bristles stays there
            Vector3 toItem = hits[i].bounds.center - Bristles;
            toItem.y = 0f;
            if (Vector3.Dot(toItem, direction) < -0.03f) continue;

            item.linearVelocity = new Vector3(push.x, Mathf.Min(item.linearVelocity.y, 0.1f), push.z);
        }
    }

    // It falls on the floor like any object
    protected override void PutDown()
    {
        body.isKinematic = false;
        body.useGravity = true;
    }
}
