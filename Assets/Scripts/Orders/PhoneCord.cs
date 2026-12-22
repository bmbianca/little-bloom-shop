using UnityEngine;

// The curly cord between the phone and the receiver.
// The mesh is drawn again only when one of the ends moves.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class PhoneCord : MonoBehaviour
{
    [Tooltip("Where the cord leaves the phone (blue arrow = outside)")]
    public Transform phoneEnd;
    [Tooltip("Where the cord goes into the receiver (blue arrow = outside)")]
    public Transform receiverEnd;

    public float length = 0.42f;        // hanging length, it stretches when it is pulled more
    public int turns = 30;
    public float curlRadius = 0.0055f;
    public float wireRadius = 0.0019f;

    const int StepsPerTurn = 7;
    const int Sides = 4;

    Mesh mesh;
    Vector3[] vertices;
    Vector3[] normals;
    Vector3 lastPhone, lastReceiver;
    Quaternion lastTurn;

    void Start()
    {
        int rings = turns * StepsPerTurn + 1;
        vertices = new Vector3[rings * Sides];
        normals = new Vector3[rings * Sides];
        int[] triangles = new int[(rings - 1) * Sides * 6];
        int n = 0;
        for (int i = 0; i < rings - 1; i++)
        {
            for (int k = 0; k < Sides; k++)
            {
                int a = i * Sides + k;
                int b = i * Sides + (k + 1) % Sides;
                triangles[n++] = a; triangles[n++] = b; triangles[n++] = a + Sides;
                triangles[n++] = b; triangles[n++] = b + Sides; triangles[n++] = a + Sides;
            }
        }

        mesh = new Mesh();
        mesh.name = "PhoneCord";
        mesh.MarkDynamic();
        Draw();
        mesh.triangles = triangles;
        GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }

    void LateUpdate()
    {
        Vector3 phone = transform.InverseTransformPoint(phoneEnd.position);
        Vector3 receiver = transform.InverseTransformPoint(receiverEnd.position);
        bool moved = (phone - lastPhone).sqrMagnitude > 1e-7f || (receiver - lastReceiver).sqrMagnitude > 1e-7f;
        if (moved || Quaternion.Angle(lastTurn, receiverEnd.rotation) > 0.5f) Draw();
    }

    void Draw()
    {
        Vector3 a = transform.InverseTransformPoint(phoneEnd.position);
        Vector3 d = transform.InverseTransformPoint(receiverEnd.position);
        lastPhone = a;
        lastReceiver = d;
        lastTurn = receiverEnd.rotation;

        // a loose cord hangs lower, a pulled one is almost straight
        float slack = Mathf.Clamp01((length - Vector3.Distance(a, d)) / length);
        float reach = Mathf.Lerp(0.10f, 0.13f, slack);
        Vector3 down = transform.InverseTransformDirection(Vector3.down) * slack * 0.10f;
        Vector3 b = a + transform.InverseTransformDirection(phoneEnd.forward) * reach + down;
        Vector3 c = d + transform.InverseTransformDirection(receiverEnd.forward) * reach + down;

        int rings = vertices.Length / Sides;
        Vector3 side = Vector3.Cross(b - a, Vector3.up).normalized;
        for (int i = 0; i < rings; i++)
        {
            float t = i / (float)(rings - 1);
            float u = 1f - t;
            Vector3 middle = u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
            Vector3 along = (3f * u * u * (b - a) + 6f * u * t * (c - b) + 3f * t * t * (d - c)).normalized;

            // carry the side direction along the curve, so the curls do not twist
            side = (side - along * Vector3.Dot(side, along)).normalized;
            Vector3 up = Vector3.Cross(along, side);

            // straight at the two ends, curly between them
            float curl = curlRadius * Mathf.Clamp01(Mathf.Min(t, u) * 12f);
            float angle = t * turns * 2f * Mathf.PI;
            Vector3 outward = side * Mathf.Cos(angle) + up * Mathf.Sin(angle);

            Vector3 center = middle + outward * curl;
            center.y = Mathf.Max(center.y, wireRadius);   // it lies on the desk, not in it
            for (int k = 0; k < Sides; k++)
            {
                float around = k * 2f * Mathf.PI / Sides;
                Vector3 normal = outward * Mathf.Cos(around) + along * Mathf.Sin(around);
                vertices[i * Sides + k] = center + normal * wireRadius;
                normals[i * Sides + k] = normal;
            }
        }

        mesh.vertices = vertices;
        mesh.normals = normals;
        mesh.RecalculateBounds();
    }
}
