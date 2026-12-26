using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Goes on the XR Origin. The player cannot walk through tables, vases and walls,
// not even with real steps in the headset (the CharacterController stops only the joystick).
//
// An invisible body follows the head, but it stops at the furniture. The head can lean
// over a table a little. If it goes further, the whole rig is moved back.
[DefaultExecutionOrder(900)]   // after the locomotion moved the player
public class SolidFurniture : MonoBehaviour
{
    [Tooltip("How thick the body is, in meters")]
    public float bodyRadius = 0.18f;
    [Tooltip("How far the head can lean in front of the body (to look over a table)")]
    public float lean = 0.32f;
    [Tooltip("How close to a wall the head can get")]
    public float headRadius = 0.12f;
    [Tooltip("Things lower than this are ignored (scraps, the sweeper)")]
    public float lowestThing = 0.3f;

    const float Step = 0.05f;
    const float Jump = 0.5f;    // the rig moved more than this in one frame = teleport

    Transform head;
    CharacterController controller;
    CapsuleCollider probe;
    Vector3 body;
    Vector3 lastRig;
    bool hasBody;

    readonly Collider[] around = new Collider[64];
    readonly RaycastHit[] hits = new RaycastHit[32];
    readonly Dictionary<Collider, bool> solids = new Dictionary<Collider, bool>();

    void Start()
    {
        controller = GetComponent<CharacterController>();

        // used only to measure, so it waits far below the shop
        GameObject go = new GameObject("BodyProbe");
        go.layer = 2;   // Ignore Raycast
        go.transform.position = Vector3.down * 50f;
        probe = go.AddComponent<CapsuleCollider>();
        probe.isTrigger = true;
    }

    void OnDestroy()
    {
        if (probe != null) Destroy(probe.gameObject);
    }

    void LateUpdate()
    {
        if (head == null)
        {
            if (Camera.main == null) return;
            head = Camera.main.transform;
        }

        Vector3 target = Flat(head.position);
        if (!hasBody || Vector3.Distance(transform.position, lastRig) > Jump)
        {
            body = PushOut(target);
            hasBody = true;
        }

        // the body walks after the head in small steps, so it cannot jump over a table
        for (int i = 0; i < 60; i++)
        {
            Vector3 way = target - body;
            if (way.magnitude < 0.001f) break;
            Vector3 next = PushOut(body + Vector3.ClampMagnitude(way, Step));
            bool stuck = Vector3.Distance(next, target) > way.magnitude - 0.001f;
            if (!stuck || way.magnitude > lean) body = next;
            if (stuck) break;
        }

        Vector3 offset = target - body;
        Vector3 allowed = Vector3.ClampMagnitude(offset, lean);
        allowed = StopHead(allowed);
        Vector3 back = allowed - offset;
        if (back.sqrMagnitude > 0.000001f) MoveRig(back);

        lastRig = transform.position;
    }

    // The head may not go into a wall or a tall thing.
    Vector3 StopHead(Vector3 offset)
    {
        float length = offset.magnitude;
        if (length < 0.001f) return offset;

        Vector3 from = new Vector3(body.x, head.position.y, body.z);
        int count = Physics.SphereCastNonAlloc(from, headRadius, offset / length, hits, length, ~0, QueryTriggerInteraction.Ignore);
        float free = length;
        for (int i = 0; i < count; i++)
        {
            if (hits[i].distance <= 0f || !IsSolid(hits[i].collider)) continue;
            free = Mathf.Min(free, hits[i].distance);
        }
        return offset * (free / length);
    }

    // The closest place where the body does not touch any furniture.
    Vector3 PushOut(Vector3 place)
    {
        float floor = transform.position.y;
        float bottom = floor + 0.1f;
        float top = Mathf.Max(head.position.y, bottom + bodyRadius * 2f + 0.1f);
        probe.radius = bodyRadius;
        probe.height = top - bottom;

        for (int round = 0; round < 4; round++)
        {
            bool touched = false;
            Vector3 low = new Vector3(place.x, bottom + bodyRadius, place.z);
            Vector3 high = new Vector3(place.x, top - bodyRadius, place.z);
            int count = Physics.OverlapCapsuleNonAlloc(low, high, bodyRadius, around, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider thing = around[i];
                if (!IsSolid(thing) || thing.bounds.max.y < floor + lowestThing) continue;

                Vector3 direction;
                float depth;
                Vector3 center = new Vector3(place.x, (bottom + top) * 0.5f, place.z);
                if (!Physics.ComputePenetration(probe, center, Quaternion.identity,
                        thing, thing.transform.position, thing.transform.rotation, out direction, out depth)) continue;

                direction.y = 0f;
                if (direction.sqrMagnitude < 0.01f) continue;   // the floor
                place += direction.normalized * (depth + 0.001f);
                touched = true;
            }
            if (!touched) break;
        }
        return place;
    }

    void MoveRig(Vector3 by)
    {
        // an enabled CharacterController would put the rig back where it was
        bool on = controller != null && controller.enabled;
        if (on) controller.enabled = false;
        transform.position += by;
        if (on) controller.enabled = true;
    }

    // Furniture and walls. Not the things the player can take, not the player.
    bool IsSolid(Collider c)
    {
        bool solid;
        if (solids.TryGetValue(c, out solid)) return solid;
        solid = c.GetComponentInParent<XRBaseInteractable>() == null
             && c.GetComponentInParent<CharacterController>() == null
             && (c.attachedRigidbody == null || c.attachedRigidbody.isKinematic);
        solids[c] = solid;
        return solid;
    }

    static Vector3 Flat(Vector3 v) { return new Vector3(v.x, 0f, v.z); }
}
