using UnityEngine;

// One tail of the ribbon bow. Its pivot is at the knot.
// The tail end is a point on a spring: when the bouquet moves it lags behind and swings,
// then settles back to the rest pose. It never bends more than maxAngle.
public class RibbonTail : MonoBehaviour
{
    public float stiffness = 80f;                  // how fast it goes back to rest
    public float damping = 7f;                     // how fast the swinging stops
    public float gravity = 0.25f;                  // how much it hangs down (part of the real gravity)
    public float maxAngle = 40f;

    Quaternion restRotation;
    Vector3 tipLocal;      // tail end, in the tail's own space (the mesh point furthest from the knot)
    Vector3 tip;
    Vector3 tipVelocity;
    bool started;

    void Awake()
    {
        restRotation = transform.localRotation;

        Mesh mesh = GetComponent<MeshFilter>().sharedMesh;
        Vector3[] vertices = mesh.vertices;
        for (int i = 0; i < vertices.Length; i++)
        {
            if (vertices[i].sqrMagnitude > tipLocal.sqrMagnitude) tipLocal = vertices[i];
        }
    }

    void OnEnable()
    {
        started = false;
    }

    void LateUpdate()
    {
        Transform parent = transform.parent;
        Quaternion restWorld = parent.rotation * restRotation;
        Vector3 pivot = transform.position;
        Vector3 restTip = pivot + restWorld * Vector3.Scale(tipLocal, transform.lossyScale);
        float length = (restTip - pivot).magnitude;
        if (length < 0.0001f) return;

        // first frame, or the bouquet jumped (reset, teleport): start at rest
        if (!started || (tip - restTip).sqrMagnitude > 0.09f)
        {
            tip = restTip;
            tipVelocity = Vector3.zero;
            started = true;
        }

        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        Vector3 force = (restTip - tip) * stiffness - tipVelocity * damping + Physics.gravity * gravity;
        tipVelocity += force * dt;
        tip += tipVelocity * dt;

        // keep the tail length
        Vector3 dir = (tip - pivot).normalized;
        tip = pivot + dir * length;

        // turn the tail toward the tip, but not too far
        Vector3 restDir = (restTip - pivot) / length;
        Quaternion bend = Quaternion.FromToRotation(restDir, dir);
        bend.ToAngleAxis(out float angle, out Vector3 axis);
        if (angle > 180f) angle -= 360f;
        angle = Mathf.Clamp(angle, -maxAngle, maxAngle);
        transform.rotation = Quaternion.AngleAxis(angle, axis) * restWorld;
    }
}
