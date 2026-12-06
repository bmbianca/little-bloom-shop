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

    [Header("Blade glow")]
    public Renderer[] bladeRenderers;
    public Color glowColor = new Color(1f, 0.85f, 0.3f);
    public float glowIntensity = 1.5f;
    public float pulseSpeed = 4f;
    public bool glowOnlyWhenHeld = true;

#if UNITY_6000_0_OR_NEWER
    private XRGrabInteractable grabInteractable;
#else
    private UnityEngine.XR.Interaction.Toolkit.XRGrabInteractable grabInteractable;
#endif

    private readonly Collider[] hitBuffer = new Collider[32];
    private Material[] bladeMaterials;
    private bool isGlowing;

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

        InitBladeMaterials();
    }

    void OnDestroy()
    {
        if (grabInteractable != null)
        {
            grabInteractable.activated.RemoveListener(OnScissorsClosed);
            grabInteractable.deactivated.RemoveListener(OnScissorsOpened);
        }

        if (bladeMaterials == null) return;
        for (int i = 0; i < bladeMaterials.Length; i++)
        {
            if (bladeMaterials[i] != null) Destroy(bladeMaterials[i]);
        }
    }

    void Update()
    {
        if (bladeMaterials == null || bladeMaterials.Length == 0 || cutZoneTrigger == null) return;

        bool canGlow = !glowOnlyWhenHeld || grabInteractable == null || grabInteractable.isSelected;
        bool stemBetweenBlades = canGlow && HasStemInCutZone();
        UpdateBladeGlow(stemBetweenBlades);
    }

    public void OnScissorsClosed(ActivateEventArgs args)
    {
        if (halfA != null) halfA.localEulerAngles = closedRotationA;
        if (halfB != null) halfB.localEulerAngles = closedRotationB;

        Transform hand = args != null && args.interactorObject != null ? args.interactorObject.transform : null;

        if (cutZoneTrigger == null)
        {
            Feedback.Play("cut_empty", transform.position, hand);
            return;
        }

        int hitCount = OverlapCutZone(out Vector3 exactCutPoint);

        // Pick what is closest to the middle of the blades.
        // A stem right between the blades wins over a leaf growing next to it,
        // so a leaf close by doesn't "steal" the cut from the stem.
        Cuttable bestStem = null;
        float bestStemDistance = float.MaxValue;
        Cuttable bestOther = null;
        float bestOtherDistance = float.MaxValue;

        for (int i = 0; i < hitCount; i++)
        {
            Cuttable c = GetValidCuttable(hitBuffer[i]);
            if (c == null) continue;

            float distance = DistanceTo(hitBuffer[i], exactCutPoint);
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

        string feedbackId = "cut_empty";

        // the stem is between the blades (within 1 cm), or nothing else is closer
        if (bestStem != null && (bestStemDistance <= 0.01f || bestStemDistance <= bestOtherDistance))
        {
            if (bestStem.Cut(exactCutPoint)) feedbackId = "cut_stem";
        }
        else if (bestOther != null && bestOther.Cut(exactCutPoint))
        {
            feedbackId = bestOther.cutType == Cuttable.CutType.Leaf ? "cut_leaf" : "cut_stem";
        }

        Feedback.Play(feedbackId, exactCutPoint, hand);
    }

    bool HasStemInCutZone()
    {
        int hitCount = OverlapCutZone(out _);
        for (int i = 0; i < hitCount; i++)
        {
            Cuttable c = GetValidCuttable(hitBuffer[i]);
            if (c != null && c.cutType == Cuttable.CutType.Stem) return true;
        }
        return false;
    }

    int OverlapCutZone(out Vector3 exactCutPoint)
    {
        // Center of the cut zone in world space
        exactCutPoint = cutZoneTrigger.bounds.center;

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

        return Physics.OverlapBoxNonAlloc(
            exactCutPoint,
            halfSize,
            hitBuffer,
            cutZoneTrigger.transform.rotation,
            ~0,
            QueryTriggerInteraction.Collide
        );
    }

    Cuttable GetValidCuttable(Collider hit)
    {
        if (hit == null || hit.transform.IsChildOf(transform) || hit.CompareTag("Scrap")) return null;
        Cuttable c = hit.GetComponent<Cuttable>();
        if (c == null || c.CompareTag("Scrap") || !c.enabled) return null;
        return c;
    }

    void InitBladeMaterials()
    {
        if (bladeRenderers == null || bladeRenderers.Length == 0) return;

        bladeMaterials = new Material[bladeRenderers.Length];
        for (int i = 0; i < bladeRenderers.Length; i++)
        {
            if (bladeRenderers[i] == null) continue;
            // .material creates an instance per blade so shared Graybox_Wrapping.mat is not modified
            Material mat = bladeRenderers[i].material;
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
            bladeMaterials[i] = mat;
        }
    }

    void UpdateBladeGlow(bool active)
    {
        if (!active)
        {
            if (!isGlowing) return;
            isGlowing = false;
            SetBladeEmission(Color.black);
            return;
        }

        isGlowing = true;
        float pulse = pulseSpeed > 0f ? Mathf.Lerp(0.75f, 1f, 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed)) : 1f;
        SetBladeEmission(glowColor * (glowIntensity * pulse));
    }

    void SetBladeEmission(Color emission)
    {
        for (int i = 0; i < bladeMaterials.Length; i++)
        {
            if (bladeMaterials[i] != null) bladeMaterials[i].SetColor("_EmissionColor", emission);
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