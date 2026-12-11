using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Makes a flat box (paper sheet, ribbon) look soft: it bends under its own weight
// and lags a little behind the hand, like real paper or ribbon.
// Only the look changes: the box itself (collider, cutting, grabbing) stays as it is.
// The box renderer is hidden and a bendy copy of it is drawn instead.
[RequireComponent(typeof(MeshRenderer))]
public class SoftDrape : MonoBehaviour
{
    public enum Axis { X, Y, Z }

    [Header("Shape")]
    public Axis lengthAxis = Axis.Y;    // the side that bends
    public int rows = 14;               // points along the length
    public int columns = 5;             // points across the width
    public float curl = 0.08f;          // a small U shape across the width (paper is never perfectly flat)

    [Header("Feel")]
    public float droop = 45f;                         // degrees the free end bends down (ribbon: 180)
    public float spring = 12f;                        // how fast it follows the hand (lower = more lag)
    [Range(0f, 1f)] public float damping = 0.8f;      // how long it keeps swinging

    [Header("Where it hangs from")]
    public Transform anchor;            // optional fixed point (the roll edge). Empty = the hand that holds it
    public bool softOnlyWhenHeld = true; // lying on the table it stays flat
    public XRBaseInteractable pinEndWhenHeld; // optional (the roll): while it is held, the free end stays in the hand

    MeshRenderer boxRenderer;
    MeshRenderer softRenderer;
    Mesh mesh;
    Vector3[] points, previous, rigid, verts;
    XRGrabInteractable grab;
    bool wasSoft;
    bool flip;    // true = it hangs from the other end

    void Awake()
    {
        boxRenderer = GetComponent<MeshRenderer>();
        grab = GetComponentInParent<XRGrabInteractable>();

        // a copy made by cutting already has the soft child: reuse it
        Transform child = transform.Find("Soft");
        if (child == null)
        {
            child = new GameObject("Soft").transform;
            child.SetParent(transform, false);
        }
        var filter = child.GetComponent<MeshFilter>();
        if (filter == null) filter = child.gameObject.AddComponent<MeshFilter>();
        softRenderer = child.GetComponent<MeshRenderer>();
        if (softRenderer == null) softRenderer = child.gameObject.AddComponent<MeshRenderer>();

        mesh = new Mesh { name = "SoftDrape" };
        mesh.MarkDynamic();
        filter.sharedMesh = mesh;

        points = new Vector3[rows];
        previous = new Vector3[rows];
        rigid = new Vector3[rows];
        verts = new Vector3[rows * columns * 2];
        BuildTriangles();
    }

    void BuildTriangles()
    {
        int side = rows * columns;
        int[] tris = new int[(rows - 1) * (columns - 1) * 12];
        Vector2[] uv = new Vector2[side * 2];
        int t = 0;
        for (int i = 0; i < rows; i++)
            for (int j = 0; j < columns; j++)
            {
                uv[i * columns + j] = uv[side + i * columns + j] = new Vector2(j / (columns - 1f), i / (rows - 1f));
                if (i == rows - 1 || j == columns - 1) continue;
                int a = i * columns + j, b = a + 1, c = a + columns, d = c + 1;
                // front
                tris[t++] = a; tris[t++] = c; tris[t++] = b;
                tris[t++] = b; tris[t++] = c; tris[t++] = d;
                // back (the other way round)
                tris[t++] = side + a; tris[t++] = side + b; tris[t++] = side + c;
                tris[t++] = side + b; tris[t++] = side + d; tris[t++] = side + c;
            }
        mesh.vertices = verts;
        mesh.uv = uv;
        mesh.triangles = tris;
    }

    void LateUpdate()
    {
        // follow what the box renderer would show (others turn it on / off and change its color)
        bool visible = boxRenderer.enabled;
        boxRenderer.forceRenderingOff = true;
        softRenderer.enabled = visible;
        softRenderer.sharedMaterial = boxRenderer.sharedMaterial;
        if (!visible) return;

        // the box in world space: its length, width and thickness directions
        int L = (int)lengthAxis;
        Vector3 scale = transform.lossyScale;
        int thin = SmallestAxis(scale, L);
        int W = 3 - L - thin;
        Vector3 lengthDir = transform.TransformVector(AxisVector(L));    // whole length
        Vector3 widthDir = transform.TransformVector(AxisVector(W)) * 0.5f;
        Vector3 normal = transform.TransformVector(AxisVector(thin));
        float thickness = normal.magnitude;
        normal = thickness > 0f ? normal / thickness : transform.forward;

        // it hangs from the end nearest the anchor (or the hand)
        Transform from = anchor;
        if (from == null && grab != null && grab.isSelected)
            from = grab.interactorsSelecting[0].transform;
        bool soft = from != null || !softOnlyWhenHeld;

        Vector3 center = transform.position;
        Vector3 startEnd = center - lengthDir * 0.5f;
        // pick the end once, when it is picked up (choosing every frame made it jump between ends)
        if (soft && !wasSoft)
            flip = from != null && Vector3.Distance(from.position, center + lengthDir * 0.5f) < Vector3.Distance(from.position, startEnd);
        if (flip) { startEnd = center + lengthDir * 0.5f; lengthDir = -lengthDir; }

        for (int i = 0; i < rows; i++)
            rigid[i] = startEnd + lengthDir * (i / (rows - 1f));

        if (!soft || !wasSoft)
        {
            // lying still (or just picked up): start from the box shape
            for (int i = 0; i < rows; i++) points[i] = previous[i] = rigid[i];
        }
        wasSoft = soft;

        if (soft) Simulate(lengthDir.magnitude / (rows - 1));

        // build the strip around the points
        int sideCount = rows * columns;
        float half = thickness * 0.5f;
        for (int i = 0; i < rows; i++)
        {
            // keep the width at right angles to the bent strip
            Vector3 along = i < rows - 1 ? points[i + 1] - points[i] : points[i] - points[i - 1];
            Vector3 width = Vector3.ProjectOnPlane(widthDir, along.normalized);
            width = width.normalized * widthDir.magnitude;
            Vector3 n = Vector3.Cross(along, width).normalized;
            if (Vector3.Dot(n, normal) < 0f) n = -n;

            for (int j = 0; j < columns; j++)
            {
                float s = -1f + 2f * j / (columns - 1f);
                Vector3 p = points[i] + width * s + n * (curl * widthDir.magnitude * s * s);
                verts[i * columns + j] = transform.InverseTransformPoint(p + n * half);
                verts[sideCount + i * columns + j] = transform.InverseTransformPoint(p - n * half);
            }
        }
        mesh.vertices = verts;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }

    // The bent shape: going away from the hand, each piece turns a bit more toward the floor,
    // up to 'droop' degrees at the free end (never past hanging straight down).
    // The points follow that shape with a soft spring, so the strip lags and sways when the hand moves.
    void Simulate(float link)
    {
        bool pinEnd = pinEndWhenHeld != null && pinEndWhenHeld.isSelected;
        float dt = Mathf.Min(Time.deltaTime, 1f / 30f);

        Vector3 dir = (rigid[1] - rigid[0]).normalized;
        Vector3 axis = Vector3.Cross(dir, Vector3.down);
        float toDown = Vector3.Angle(dir, Vector3.down);

        Vector3 target = rigid[0];
        float follow = 1f - Mathf.Exp(-spring * dt);
        for (int i = 1; i < rows; i++)
        {
            float t = (i - 0.5f) / (rows - 1f);
            float turn = Mathf.Min(toDown, droop * (1f - (1f - t) * (1f - t)));
            Vector3 d = axis.sqrMagnitude > 1e-6f ? Quaternion.AngleAxis(turn, axis.normalized) * dir : dir;
            target += d * link;

            // spring toward the bent shape (keeps some speed, so it swings)
            Vector3 speed = (points[i] - previous[i]) * damping;
            previous[i] = points[i];
            points[i] += speed + (target - points[i]) * follow * (1f - damping * 0.5f);
        }

        // keep every link its length, starting from the hand
        points[0] = rigid[0];
        for (int i = 1; i < rows; i++)
        {
            Vector3 d = points[i] - points[i - 1];
            float len = d.magnitude;
            if (len > 1e-6f) points[i] = points[i - 1] + d * (link / len);
        }
        if (pinEnd)
        {
            // pulled from the roll: both ends are held, the middle just bows a little
            for (int i = 0; i < rows; i++)
                points[i] = Vector3.Lerp(points[i], rigid[i], 0.85f);
        }
    }

    static int SmallestAxis(Vector3 s, int skip)
    {
        int best = -1;
        for (int a = 0; a < 3; a++)
        {
            if (a == skip) continue;
            if (best < 0 || Mathf.Abs(s[a]) < Mathf.Abs(s[best])) best = a;
        }
        return best;
    }

    static Vector3 AxisVector(int a)
    {
        return a == 0 ? Vector3.right : a == 1 ? Vector3.up : Vector3.forward;
    }

    void OnDestroy()
    {
        if (boxRenderer != null) boxRenderer.forceRenderingOff = false;
        if (mesh != null) Destroy(mesh);
    }
}
