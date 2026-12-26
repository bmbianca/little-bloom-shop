using System.Collections.Generic;
using UnityEngine;

// A small breeze with petals that shows where the next step is, when it is not in front of the player.
// The petals start in front of the eyes, pass by the shoulder and land on the object that glows.
// They come again from time to time, until the player looks that way. No petals when the guide is off.
[RequireComponent(typeof(NextStepGuide))]
public class GuidePetals : MonoBehaviour
{
    public Material petalMaterial;
    public int petalCount = 16;
    [Tooltip("Length of a petal in meters")]
    public float petalSize = 0.036f;

    [Header("When")]
    [Tooltip("Seconds after a new step")]
    public float delay = 0.8f;
    [Tooltip("Seconds until the petals come again")]
    public float repeatEvery = 9f;
    [Tooltip("The object is seen if it is closer than this to the middle of the view (degrees)")]
    public float viewAngle = 38f;

    [Header("Flight")]
    public float speed = 1.4f;             // meters per second
    public float timeBetweenPetals = 0.1f;

    NextStepGuide guide;
    Transform head;
    Transform[] petals;
    Vector3[] offsets;
    Mesh mesh;
    string lastStep = "";
    float nextFlight;

    bool flying;
    float flightStart, flightTime;
    Vector3 from, side, to;

    public bool IsFlying { get { return flying; } }

    void Start()
    {
        guide = GetComponent<NextStepGuide>();
        mesh = MakePetal();
        petals = new Transform[petalCount];
        offsets = new Vector3[petalCount];
        for (int i = 0; i < petalCount; i++)
        {
            GameObject petal = new GameObject("GuidePetal");
            petal.transform.SetParent(transform, false);
            petal.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer look = petal.AddComponent<MeshRenderer>();
            look.sharedMaterial = petalMaterial;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            petal.SetActive(false);
            petals[i] = petal.transform;
        }
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }

    void Update()
    {
        if (guide.currentStep != lastStep)
        {
            lastStep = guide.currentStep;
            nextFlight = Time.time + delay;
            StopFlight();   // the petals of the last step must not hold up the new ones
        }

        if (flying) MovePetals();
        else if (lastStep != "" && Time.time >= nextFlight)
        {
            nextFlight = Time.time + 0.5f;
            TryToFly();
        }
    }

    void TryToFly()
    {
        if (head == null)
        {
            if (Camera.main == null) return;
            head = Camera.main.transform;
        }

        // the closest object of this step; if one of them is already in view, no petals
        GuideTarget best = null;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < GuideTarget.All.Count; i++)
        {
            GuideTarget target = GuideTarget.All[i];
            if (target.standalone || !target.IsLit || target.stepId != lastStep) continue;

            Vector3 toTarget = target.Center - head.position;
            if (Vector3.Angle(head.forward, toTarget) < viewAngle) return;
            if (toTarget.magnitude >= bestDistance) continue;
            bestDistance = toTarget.magnitude;
            best = target;
        }
        if (best == null) return;

        Vector3 ahead = Flat(head.forward);
        Vector3 right = Vector3.Cross(Vector3.up, ahead);
        to = best.Center;
        float hand = Vector3.Dot(to - head.position, right) >= 0f ? 1f : -1f;
        from = head.position + head.forward * 0.75f - right * hand * 0.15f - Vector3.up * 0.08f;
        side = head.position + ahead * 0.35f + right * hand * 1.1f;   // around the shoulder, never through the face

        for (int i = 0; i < petals.Length; i++) offsets[i] = Random.insideUnitSphere * 0.14f;
        flightTime = Mathf.Clamp((Vector3.Distance(from, side) + Vector3.Distance(side, to)) / speed, 1.4f, 4f);
        flightStart = Time.time;
        flying = true;
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude < 0.001f ? Vector3.forward : v.normalized;
    }

    void StopFlight()
    {
        flying = false;
        for (int i = 0; i < petals.Length; i++) petals[i].gameObject.SetActive(false);
    }

    void MovePetals()
    {
        bool any = false;
        for (int i = 0; i < petals.Length; i++)
        {
            float t = (Time.time - flightStart - i * timeBetweenPetals) / flightTime;
            bool on = t > 0f && t < 1f;
            if (t < 1f) any = true;
            if (petals[i].gameObject.activeSelf != on) petals[i].gameObject.SetActive(on);
            if (!on) continue;

            float k = Mathf.SmoothStep(0f, 1f, t);
            Vector3 point = (1 - k) * (1 - k) * from + 2f * k * (1 - k) * side + k * k * to;
            float wave = Time.time * 2.4f + i * 1.7f;
            point += offsets[i] + new Vector3(Mathf.Sin(wave) * 0.03f, Mathf.Sin(wave * 1.3f) * 0.035f, Mathf.Cos(wave) * 0.03f);

            petals[i].position = point;
            petals[i].rotation = Quaternion.Euler(wave * 70f, wave * 45f + i * 40f, Mathf.Sin(wave) * 60f);
            float size = Mathf.Min(1f, Mathf.Min(t / 0.06f, (1f - t) / 0.15f));
            petals[i].localScale = Vector3.one * petalSize * size * (0.8f + 0.025f * i);
        }
        if (any) return;
        flying = false;
        nextFlight = Time.time + repeatEvery;
    }

    // One curved petal, 1 unit long, seen from both sides.
    static Mesh MakePetal()
    {
        const int rows = 6;
        List<Vector3> points = new List<Vector3>();
        List<int> triangles = new List<int>();
        for (int back = 0; back < 2; back++)
        {
            int first = points.Count;
            for (int r = 0; r <= rows; r++)
            {
                float t = (float)r / rows;
                float half = 0.36f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.04f, 0.93f, t)), 0.8f);
                float bend = 0.35f * (t - 0.5f) * (t - 0.5f);
                points.Add(new Vector3(-half, bend + half * 0.35f, t - 0.5f));
                points.Add(new Vector3(0f, bend, t - 0.5f));
                points.Add(new Vector3(half, bend + half * 0.35f, t - 0.5f));
            }
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < 2; c++)
                {
                    int a = first + r * 3 + c, b = a + 1, d = a + 3, e = a + 4;
                    if (back == 0) triangles.AddRange(new int[] { a, d, b, b, d, e });
                    else triangles.AddRange(new int[] { a, b, d, b, e, d });
                }
            }
        }
        Mesh petal = new Mesh();
        petal.name = "GuidePetal";
        petal.SetVertices(points);
        petal.SetTriangles(triangles, 0);
        petal.RecalculateNormals();
        petal.RecalculateBounds();
        return petal;
    }
}
