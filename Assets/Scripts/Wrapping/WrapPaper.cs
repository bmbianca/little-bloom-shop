using System.Collections;
using UnityEngine;

// The wrapping paper made in Blender (WrapPaperFirm.fbx).
// It bends over the flowers with shape keys instead of rotating like a door:
//   Left_25 .. Left_Full    left side wraps over the bouquet
//   Right_25 .. Right_Full  right side wraps over the left one
//   Gather                  the paper is squeezed at the neck
// The PaperFlap handles set how far each side is wrapped (0..1).
public class WrapPaper : MonoBehaviour
{
    public float gatherTime = 0.4f;

    static readonly string[] LeftKeys = { "Left_25", "Left_50", "Left_75", "Left_Full" };
    static readonly string[] RightKeys = { "Right_25", "Right_50", "Right_75", "Right_Full" };

    SkinnedMeshRenderer skin;
    int[][] keys = new int[2][];      // shape key indices, [0] left, [1] right
    int gatherKey;
    float[] progress = new float[2];

    // one vertex in the middle of each free edge, to place the handles there
    int[] edgeVertex = new int[2];
    Vector3[] edgeBase = new Vector3[2];
    Vector3[][] edgeDeltas = new Vector3[2][];   // per side: delta of that vertex for each shape key

    Transform home;
    Vector3 homePosition;
    Quaternion homeRotation;

    void Awake()
    {
        skin = GetComponentInChildren<SkinnedMeshRenderer>();
        Mesh mesh = skin.sharedMesh;

        keys[0] = FindKeys(mesh, LeftKeys);
        keys[1] = FindKeys(mesh, RightKeys);
        gatherKey = mesh.GetBlendShapeIndex("Gather");

        home = transform.parent;
        homePosition = transform.localPosition;
        homeRotation = transform.localRotation;

        FindEdges(mesh);
    }

    static int[] FindKeys(Mesh mesh, string[] names)
    {
        int[] result = new int[names.Length];
        for (int i = 0; i < names.Length; i++) result[i] = mesh.GetBlendShapeIndex(names[i]);
        return result;
    }

    // The left edge is the vertex furthest to -x (in the paper's own space) near the middle,
    // the right edge the one furthest to +x.
    void FindEdges(Mesh mesh)
    {
        Vector3[] vertices = mesh.vertices;
        float bestLeft = float.MaxValue, bestRight = float.MaxValue;
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 p = transform.InverseTransformPoint(skin.transform.TransformPoint(vertices[i]));
            float left = p.x + Mathf.Abs(p.z) * 0.5f;
            float right = -p.x + Mathf.Abs(p.z) * 0.5f;
            if (left < bestLeft) { bestLeft = left; edgeVertex[0] = i; }
            if (right < bestRight) { bestRight = right; edgeVertex[1] = i; }
        }

        int count = mesh.blendShapeCount;
        Vector3[] deltas = new Vector3[vertices.Length];
        for (int side = 0; side < 2; side++)
        {
            edgeBase[side] = vertices[edgeVertex[side]];
            edgeDeltas[side] = new Vector3[count];
        }
        for (int k = 0; k < count; k++)
        {
            mesh.GetBlendShapeFrameVertices(k, 0, deltas, null, null);
            for (int side = 0; side < 2; side++) edgeDeltas[side][k] = deltas[edgeVertex[side]];
        }
    }

    // side 0 = left, 1 = right. amount 0 (flat) .. 1 (fully wrapped)
    public void SetSide(int side, float amount)
    {
        progress[side] = Mathf.Clamp01(amount);

        // blend between neighbour keys: 25% .. 50% .. 75% .. 100%
        int[] sideKeys = keys[side];
        for (int i = 0; i < sideKeys.Length; i++)
        {
            float at = (i + 1) / (float)sideKeys.Length;
            float w = 1f - Mathf.Abs(progress[side] - at) * sideKeys.Length;
            skin.SetBlendShapeWeight(sideKeys[i], Mathf.Clamp01(w) * 100f);
        }
    }

    public float GetSide(int side)
    {
        return progress[side];
    }

    // Where the free edge of a side is right now (world space), for the handle.
    public Vector3 EdgePoint(int side)
    {
        Vector3 p = edgeBase[side];
        for (int k = 0; k < edgeDeltas[side].Length; k++)
        {
            p += edgeDeltas[side][k] * (skin.GetBlendShapeWeight(k) / 100f);
        }
        return skin.transform.TransformPoint(p);
    }

    // Squeeze the paper at the neck (after both sides are wrapped).
    public IEnumerator Gather()
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / gatherTime;
            skin.SetBlendShapeWeight(gatherKey, Mathf.SmoothStep(0f, 1f, t) * 100f);
            yield return null;
        }
    }

    public void SetMaterial(Material material)
    {
        if (material == null) return;
        Material[] materials = skin.sharedMaterials;
        for (int i = 0; i < materials.Length; i++) materials[i] = material;
        skin.sharedMaterials = materials;
    }

    // Flat again, back on the table (for the next bouquet).
    public void ResetPaper()
    {
        StopAllCoroutines();
        transform.SetParent(home, false);
        transform.localPosition = homePosition;
        transform.localRotation = homeRotation;
        for (int k = 0; k < skin.sharedMesh.blendShapeCount; k++) skin.SetBlendShapeWeight(k, 0f);
        progress[0] = 0f;
        progress[1] = 0f;
    }
}
