using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
#if UNITY_6000_0_OR_NEWER
using UnityEngine.XR.Interaction.Toolkit.Interactables;
#endif

public class ScissorsController : MonoBehaviour
{
    [Header("Blade halves")]
    public Transform halfA;
    public Transform halfB;

    [Header("Rotation")]
    public Vector3 openRotationA = new Vector3(0, -10f, 0);
    public Vector3 openRotationB = new Vector3(0, 10f, 0);
    public Vector3 closedRotationA = Vector3.zero;
    public Vector3 closedRotationB = Vector3.zero;

    [Header("Cut detection")]
    public Collider cutZoneTrigger;

#if UNITY_6000_0_OR_NEWER
    private XRGrabInteractable grabInteractable;
#else
    private UnityEngine.XR.Interaction.Toolkit.XRGrabInteractable grabInteractable;
#endif

    void Awake()
    {
#if UNITY_6000_0_OR_NEWER
        grabInteractable = GetComponent<XRGrabInteractable>();
#else
        grabInteractable = GetComponent<UnityEngine.XR.Interaction.Toolkit.XRGrabInteractable>();
#endif

        if (grabInteractable != null)
        {
            grabInteractable.activated.AddListener(OnScissorsClosed);
            grabInteractable.deactivated.AddListener(OnScissorsOpened);
        }
    }

    public void OnScissorsClosed(ActivateEventArgs args)
    {
        if (halfA != null) halfA.localEulerAngles = closedRotationA;
        if (halfB != null) halfB.localEulerAngles = closedRotationB;

        if (cutZoneTrigger == null) return;

        // Center of the cut zone in world space
        Vector3 exactCutPoint = cutZoneTrigger.bounds.center;

        // Real cut zone box, rotated with the scissors
        // (bounds.extents is world-aligned; rotating it again gives a bigger, wrong box)
        Vector3 halfSize = cutZoneTrigger.bounds.extents;
        BoxCollider box = cutZoneTrigger as BoxCollider;
        if (box != null)
        {
            exactCutPoint = box.transform.TransformPoint(box.center);
            halfSize = Vector3.Scale(box.size, box.transform.lossyScale) * 0.5f;
            halfSize = new Vector3(Mathf.Abs(halfSize.x), Mathf.Abs(halfSize.y), Mathf.Abs(halfSize.z));
        }

        // Find every collider in the zone, triggers included
        Collider[] hits = Physics.OverlapBox(
            exactCutPoint,
            halfSize,
            cutZoneTrigger.transform.rotation,
            ~0,
            QueryTriggerInteraction.Collide
        );

        // Pick what is closest to the middle of the blades.
        // A stem right between the blades wins over a leaf growing next to it,
        // so a leaf close by doesn't "steal" the cut from the stem.
        Cuttable bestStem = null;
        float bestStemDistance = float.MaxValue;
        Cuttable bestOther = null;
        float bestOtherDistance = float.MaxValue;

        foreach (Collider hit in hits)
        {
            if (hit.transform.IsChildOf(transform) || hit.CompareTag("Scrap")) continue;

            Cuttable c = hit.GetComponent<Cuttable>();
            if (c == null || c.CompareTag("Scrap") || !c.enabled) continue;

            float distance = DistanceTo(hit, exactCutPoint);
            if (c.cutType == Cuttable.CutType.Stem)
            {
                if (distance < bestStemDistance) { bestStem = c; bestStemDistance = distance; }
            }
            else if (distance < bestOtherDistance)
            {
                bestOther = c;
                bestOtherDistance = distance;
            }
        }

        // the stem is between the blades (within 1 cm), or nothing else is closer
        if (bestStem != null && (bestStemDistance <= 0.01f || bestStemDistance <= bestOtherDistance))
        {
            bestStem.Cut(exactCutPoint);
        }
        else if (bestOther != null)
        {
            bestOther.Cut(exactCutPoint);
        }
    }

    // Distance from a point to a collider (0 if the point is inside)
    static float DistanceTo(Collider col, Vector3 point)
    {
        bool canUseClosestPoint = !(col is MeshCollider) || ((MeshCollider)col).convex;
        Vector3 closest = canUseClosestPoint ? col.ClosestPoint(point) : col.bounds.ClosestPoint(point);
        return Vector3.Distance(closest, point);
    }

    public void OnScissorsOpened(DeactivateEventArgs args)
    {
        if (halfA != null) halfA.localEulerAngles = openRotationA;
        if (halfB != null) halfB.localEulerAngles = openRotationB;
    }
}