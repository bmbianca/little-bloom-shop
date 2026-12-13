using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// A crumpled notepad page: a lumpy paper ball you can hold and throw.
// It is a "Scrap", so the bin takes it and the shop is tidied at night.
public static class CrumpledPaper
{
    const float Radius = 0.026f;
    static Mesh ballMesh;

    public static GameObject Spawn(Material paper, Vector3 position, IXRSelectInteractor hand, XRInteractionManager manager, float hangBelow)
    {
        GameObject ball = new GameObject("CrumpledPage");
        ball.tag = "Scrap";
        ball.transform.SetPositionAndRotation(position, Random.rotation);
        ball.transform.localScale = Vector3.one * Random.Range(0.9f, 1.1f);

        ball.AddComponent<MeshFilter>().sharedMesh = BallMesh();
        MeshRenderer meshRenderer = ball.AddComponent<MeshRenderer>();
        if (paper != null) meshRenderer.sharedMaterial = paper;

        SphereCollider sphere = ball.AddComponent<SphereCollider>();
        sphere.radius = Radius * 0.9f;

        Rigidbody body = ball.AddComponent<Rigidbody>();
        body.mass = 0.02f;
        body.linearDamping = 0.4f;
        body.angularDamping = 0.6f;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        XRGrabInteractable grab = ball.AddComponent<XRGrabInteractable>();
        grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
        grab.throwOnDetach = true;
        grab.useDynamicAttach = false;
        grab.trackRotation = false;   // the ball keeps hanging under the hand, whatever way the hand turns

        // the hand holds the ball from above: the grab point is on top of the ball
        GameObject holdPoint = new GameObject("HoldPoint");
        holdPoint.transform.SetParent(ball.transform, false);
        holdPoint.transform.position = ball.transform.position + Vector3.up * hangBelow;
        grab.attachTransform = holdPoint.transform;

        if (manager == null) manager = grab.interactionManager;
        if (hand != null)
        {
            Transform handPoint = hand.GetAttachTransform(grab);
            if (handPoint == null) handPoint = hand.transform;
            ball.transform.position = handPoint.position - Vector3.up * hangBelow;
            body.position = ball.transform.position;
        }
        if (hand != null && manager != null)
        {
            manager.SelectEnter(hand, (IXRSelectInteractable)grab);
        }
        return ball;
    }

    // A ball with dents and flat facets, like crumpled paper. Made once.
    static Mesh BallMesh()
    {
        if (ballMesh != null) return ballMesh;

        // icosphere
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        List<Vector3> points = new List<Vector3>
        {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
        };
        List<int> tris = new List<int>
        {
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
        };
        for (int i = 0; i < points.Count; i++) points[i] = points[i].normalized;

        for (int level = 0; level < 2; level++)
        {
            Dictionary<long, int> middle = new Dictionary<long, int>();
            List<int> next = new List<int>();
            for (int i = 0; i < tris.Count; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                int ab = Middle(a, b, points, middle);
                int bc = Middle(b, c, points, middle);
                int ca = Middle(c, a, points, middle);
                next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            tris = next;
        }

        // dents: every point in or out a little
        Random.State saved = Random.state;
        Random.InitState(1234);
        for (int i = 0; i < points.Count; i++)
        {
            points[i] = points[i] * Radius * Random.Range(0.72f, 1.12f);
        }
        Random.state = saved;

        // separate triangles, so every facet catches the light on its own
        Vector3[] vertices = new Vector3[tris.Count];
        Vector2[] uvs = new Vector2[tris.Count];
        int[] indices = new int[tris.Count];
        for (int i = 0; i < tris.Count; i += 3)
        {
            // every facet faces out
            Vector3 a = points[tris[i]], b = points[tris[i + 1]], c = points[tris[i + 2]];
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) < 0f)
            {
                int swap = tris[i + 1];
                tris[i + 1] = tris[i + 2];
                tris[i + 2] = swap;
            }
        }
        for (int i = 0; i < tris.Count; i++)
        {
            Vector3 v = points[tris[i]];
            vertices[i] = v;
            uvs[i] = new Vector2(v.x / (Radius * 2f) + 0.5f, v.y / (Radius * 2f) + 0.5f);
            indices[i] = i;
        }

        ballMesh = new Mesh();
        ballMesh.name = "CrumpledPage";
        ballMesh.vertices = vertices;
        ballMesh.uv = uvs;
        ballMesh.triangles = indices;
        ballMesh.RecalculateNormals();
        ballMesh.RecalculateBounds();
        return ballMesh;
    }

    static int Middle(int a, int b, List<Vector3> points, Dictionary<long, int> cache)
    {
        long key = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
        if (cache.TryGetValue(key, out int index)) return index;
        points.Add(((points[a] + points[b]) / 2f).normalized);
        cache[key] = points.Count - 1;
        return points.Count - 1;
    }
}
