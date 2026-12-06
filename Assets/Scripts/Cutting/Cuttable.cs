using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
#if UNITY_6000_0_OR_NEWER
using UnityEngine.XR.Interaction.Toolkit.Interactables;
#endif

public class Cuttable : MonoBehaviour
{
    public enum CutType
    {
        Stem,           // Stem: cut exactly where the scissors close
        Leaf,           // Leaf: falls off the stem
        WrappingPaper,  // Paper: split in two
        Ribbon          // Ribbon: gets shorter and drops a Scrap piece
    }

    [Header("Cut type")]
    public CutType cutType = CutType.Stem;

    [Header("Stem settings")]
    [Tooltip("Minimum length in meters that must stay on top")]
    public float minLength = 0.03f;
    [Tooltip("Thickness in meters of the piece that falls off. 0 = use the width of the stem mesh")]
    public float scrapThickness = 0f;
    [Tooltip("Parts that disappear when the stem is cut (e.g. the leaves at the bottom of the stem)")]
    public GameObject[] removeOnCut;

    private bool isAlreadyScrap = false;

    void Awake()
    {
        if (cutType == CutType.Stem) FitStemCollider();
    }

    // The stem box follows the stem mesh (a curved stem can leave a thin centered box),
    // and is at least 3 cm thick, so the scissors can always reach it.
    void FitStemCollider()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        MeshFilter mf = GetComponent<MeshFilter>();
        if (box == null || mf == null || mf.sharedMesh == null) return;

        Bounds b = mf.sharedMesh.bounds;
        int axis = StemAxis(b);
        Vector3 size = b.size;
        for (int i = 0; i < 3; i++)
        {
            if (i == axis) continue;
            float scale = Mathf.Abs(transform.lossyScale[i]);
            if (scale < 0.0001f) continue;
            size[i] = Mathf.Max(size[i], 0.03f / scale);
        }
        box.center = b.center;
        box.size = size;
    }

    // Which local axis holds the stem length (Y for Unity stems, Z for Blender Z-up stems)
    static int StemAxis(Bounds b)
    {
        if (b.size.x > b.size.y && b.size.x >= b.size.z) return 0;
        if (b.size.z > b.size.y && b.size.z > b.size.x) return 2;
        return 1;
    }

    // Lowest point of the stem in world space (the stem gets shorter when it is cut)
    public Vector3 StemBottomWorld()
    {
        MeshFilter mf = GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return transform.position;
        Bounds b = mf.sharedMesh.bounds;
        Vector3 bottom = b.center;
        bottom[StemAxis(b)] = b.min[StemAxis(b)];
        return transform.TransformPoint(bottom);
    }

    public bool Cut(Vector3 cutWorldPosition)
    {
        if (isAlreadyScrap || gameObject.CompareTag("Scrap")) return false;

        switch (cutType)
        {
            case CutType.Stem:
                return CutStemExact(cutWorldPosition);
            case CutType.Leaf:
                return CutLeaf();
            case CutType.WrappingPaper:
            case CutType.Ribbon:
                CutFlatObject();
                return true;
            default:
                return false;
        }
    }

    private bool CutStemExact(Vector3 cutWorldPosition)
    {
        MeshFilter mf = GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return false;

        // Detect which local axis holds the stem length (Y=1 for Unity stems, Z=2 for Blender Z-up stems)
        Bounds meshBounds = mf.sharedMesh.bounds;
        int axis = StemAxis(meshBounds);

        float meshHeight = meshBounds.size[axis];

        // Scissors position along the stem, in local space
        Vector3 localCut = transform.InverseTransformPoint(cutWorldPosition);

        // Bottom and top of the mesh, in local space
        float localBottom = meshBounds.min[axis];
        float localTop = meshBounds.max[axis];

        // Where the blades hit (0 = bottom, 1 = top)
        float cutRatio = Mathf.InverseLerp(localBottom, localTop, localCut[axis]);

        // Ignore cuts outside the stem
        if (cutRatio <= 0.02f || cutRatio >= 0.95f) return false;

        float currentScale = transform.localScale[axis];
        float remainingRatio = 1f - cutRatio; // top part that stays

        float newScale = currentScale * remainingRatio;

        // Real length in meters of the part that stays
        float remainingMeters = newScale * meshHeight;
        if (remainingMeters < minLength) return false;

        // the cut happens: parts listed in removeOnCut disappear
        if (removeOnCut != null)
        {
            foreach (GameObject part in removeOnCut)
            {
                if (part != null) Destroy(part);
            }
        }

        Vector3 localTopVec = Vector3.zero;
        localTopVec[axis] = localTop;
        Vector3 localBottomVec = Vector3.zero;
        localBottomVec[axis] = localBottom;

        // Stem ends in world space, before the cut
        Vector3 worldTop = transform.TransformPoint(localTopVec);
        Vector3 worldBottom = transform.TransformPoint(localBottomVec);
        Vector3 worldCutPoint = Vector3.Lerp(worldBottom, worldTop, cutRatio);

        // world scale and rotation before the cut (the bottom piece uses them)
        Vector3 worldScaleBefore = transform.lossyScale;
        Quaternion worldRotation = transform.rotation;
        Vector3 worldPositionBefore = transform.position;
        Vector3 stemDirection = (worldTop - worldBottom).normalized;

        // Best way: split the mesh in two at the cut (nothing gets squeezed).
        // Only possible if the model has Read/Write on; otherwise the stem is scaled.
        Mesh topMesh = null;
        Mesh bottomMesh = null;
        bool sliced = MeshSlicer.Slice(mf.sharedMesh, axis, Mathf.Lerp(localBottom, localTop, cutRatio), out topMesh, out bottomMesh);

        // Unparent the leaves so they don't stretch when the stem is scaled
        Transform[] children = new Transform[transform.childCount];
        for (int i = 0; i < transform.childCount; i++)
        {
            children[i] = transform.GetChild(i);
        }
        foreach (Transform child in children)
        {
            child.SetParent(transform.parent, true);
        }

        // 1. The top part stays on the flower
        if (sliced)
        {
            mf.sharedMesh = topMesh;
            FitStemCollider();
        }
        else
        {
            // shrink the stem from worldCutPoint to worldTop
            Vector3 updatedScale = transform.localScale;
            updatedScale[axis] = newScale;
            transform.localScale = updatedScale;
            // keep the top end in place (works for any pivot)
            transform.position += worldTop - transform.TransformPoint(localTopVec);
        }

        // Reattach the leaves (a leaf below the cut falls off)
        foreach (Transform child in children)
        {
            // below the cut along the stem (works for a flower held at any angle)
            if (Vector3.Dot(child.position - worldCutPoint, stemDirection) < 0f)
            {
                Cuttable childCut = child.GetComponent<Cuttable>();
                if (childCut != null && childCut.cutType == CutType.Leaf)
                {
                    childCut.CutLeaf();
                }
            }
            else
            {
                child.SetParent(transform, true);
            }
        }

        // Shorten the flower collider (on the parent) to match the cut stem
        CapsuleCollider capsule = transform.parent != null ? transform.parent.GetComponent<CapsuleCollider>() : null;
        if (capsule != null && capsule.direction == 1)
        {
            float top = capsule.center.y + capsule.height / 2f;
            float newBottom = transform.parent.InverseTransformPoint(worldCutPoint).y;
            capsule.height = top - newBottom;
            capsule.center = new Vector3(capsule.center.x, (top + newBottom) / 2f, capsule.center.z);
        }

        // 2. The bottom piece (from worldBottom to worldCutPoint), as thin as the stem and with its look
        GameObject scrap = new GameObject("Stem_Scrap");
        MeshFilter scrapFilter = scrap.AddComponent<MeshFilter>();
        MeshRenderer scrapRenderer = scrap.AddComponent<MeshRenderer>();
        MeshRenderer myRenderer = GetComponent<MeshRenderer>();
        if (myRenderer != null) scrapRenderer.sharedMaterials = myRenderer.sharedMaterials;
        scrap.transform.rotation = worldRotation;

        Vector3 scrapScale = worldScaleBefore;
        if (sliced)
        {
            // the real bottom part of the mesh, where it was
            scrapFilter.sharedMesh = bottomMesh;
            scrap.transform.localScale = scrapScale;
            scrap.transform.position = worldPositionBefore;
        }
        else
        {
            // the same stem mesh, squeezed to the cut length
            scrapFilter.sharedMesh = mf.sharedMesh;
            scrapScale[axis] *= cutRatio;
            if (scrapThickness > 0f)
            {
                // optional fixed thickness in meters
                for (int i = 0; i < 3; i++)
                {
                    if (i != axis && meshBounds.size[i] > 0.00001f) scrapScale[i] = scrapThickness / meshBounds.size[i];
                }
            }
            scrap.transform.localScale = scrapScale;
            // its top end goes exactly where the scissors closed
            scrap.transform.position += worldCutPoint - scrap.transform.TransformPoint(localTopVec);
        }

        // grab box around the piece, at least 3 cm thick so it is easy to pick up
        Bounds scrapBounds = scrapFilter.sharedMesh.bounds;
        BoxCollider scrapBox = scrap.AddComponent<BoxCollider>();
        Vector3 boxSize = scrapBounds.size;
        for (int i = 0; i < 3; i++)
        {
            if (i != axis && Mathf.Abs(scrapScale[i]) > 0.0001f) boxSize[i] = Mathf.Max(boxSize[i], 0.03f / Mathf.Abs(scrapScale[i]));
        }
        scrapBox.center = scrapBounds.center;
        scrapBox.size = boxSize;
        SetupScrapPhysicsAndGrab(scrap);
        return true;
    }

    public bool CutLeaf()
    {
        if (isAlreadyScrap) return false;
        isAlreadyScrap = true;

        Vector3 worldScale = transform.lossyScale;
        transform.SetParent(null, true);
        transform.localScale = worldScale;

        transform.position += Vector3.up * 0.02f;
        gameObject.name = "Leaf_Scrap";

        // the box follows the leaf mesh, so modeled leaves don't get a huge collider
        ReplaceWithGrabBoxCollider(gameObject, new Vector3(1.5f, 3f, 1.5f), true);
        SetupScrapPhysicsAndGrab(gameObject);
        return true;
    }

    private void CutFlatObject()
    {
        // Real size in meters (the mesh is not always a 1 m cube)
        Vector3 originalScale = transform.lossyScale;
        MeshFilter mf = GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null) originalScale = Vector3.Scale(mf.sharedMesh.bounds.size, originalScale);

        if (originalScale.x < 0.03f)
        {
            isAlreadyScrap = true;
            Transform oldParent = transform.parent;
            transform.SetParent(null, true);
            gameObject.name += "_Scrap";
            ReplaceWithGrabBoxCollider(gameObject, new Vector3(1.2f, 4f, 1.2f));
            SetupScrapPhysicsAndGrab(gameObject);

            // if this was the only visible part (e.g. the paper in PaperSheet), remove the empty parent
            if (oldParent != null && oldParent.GetComponentInChildren<Collider>() == null) Destroy(oldParent.gameObject);
            return;
        }

        Vector3 halfScale = new Vector3(originalScale.x * 0.45f, originalScale.y, originalScale.z);

        transform.localScale = new Vector3(transform.localScale.x * 0.45f, transform.localScale.y, transform.localScale.z);
        transform.position -= transform.right * (originalScale.x * 0.28f);

        GameObject scrap = GameObject.CreatePrimitive(PrimitiveType.Cube);
        scrap.name = cutType.ToString() + "_Scrap";
        CopyMaterial(scrap);

        scrap.transform.position = transform.position + transform.right * (originalScale.x * 0.6f) + Vector3.up * 0.015f;
        scrap.transform.rotation = transform.rotation;
        scrap.transform.localScale = halfScale;

        ReplaceWithGrabBoxCollider(scrap, new Vector3(1f, 3f, 1f));
        SetupScrapPhysicsAndGrab(scrap);
    }

    private void CopyMaterial(GameObject target)
    {
        Renderer myRenderer = GetComponent<Renderer>();
        if (myRenderer != null)
        {
            target.GetComponent<Renderer>().sharedMaterial = myRenderer.sharedMaterial;
        }
    }

    // fitToMesh = true: the multiplier is applied to the mesh size (for modeled meshes, not only 1 m primitives)
    private void ReplaceWithGrabBoxCollider(GameObject obj, Vector3 sizeMultiplier, bool fitToMesh = false)
    {
        Collider[] oldCols = obj.GetComponents<Collider>();
        foreach (Collider c in oldCols) DestroyImmediate(c);

        BoxCollider box = obj.AddComponent<BoxCollider>();
        box.size = sizeMultiplier;

        MeshFilter mf = obj.GetComponent<MeshFilter>();
        if (fitToMesh && mf != null && mf.sharedMesh != null)
        {
            Bounds b = mf.sharedMesh.bounds;
            box.size = Vector3.Scale(b.size, sizeMultiplier);
            box.center = b.center;
        }
    }

    private void SetupScrapPhysicsAndGrab(GameObject obj)
    {
        obj.tag = "Scrap";

        Rigidbody rb = obj.GetComponent<Rigidbody>();
        if (rb == null) rb = obj.AddComponent<Rigidbody>();

        rb.isKinematic = false;
        rb.useGravity = true;
        rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
        rb.mass = 0.1f;
#if UNITY_6000_0_OR_NEWER
        rb.linearDamping = 2f;
        rb.angularDamping = 2f;
#else
        rb.drag = 2f;
        rb.angularDrag = 2f;
#endif

#if UNITY_6000_0_OR_NEWER
        var grabInteractable = obj.GetComponent<XRGrabInteractable>();
        if (grabInteractable == null) grabInteractable = obj.AddComponent<XRGrabInteractable>();
#else
        var grabInteractable = obj.GetComponent<UnityEngine.XR.Interaction.Toolkit.XRGrabInteractable>();
        if (grabInteractable == null) grabInteractable = obj.AddComponent<UnityEngine.XR.Interaction.Toolkit.XRGrabInteractable>();
#endif

        grabInteractable.movementType = XRBaseInteractable.MovementType.Instantaneous;
        grabInteractable.throwOnDetach = true;
    }
}