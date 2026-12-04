using System.Collections.Generic;
using UnityEngine;

// Cuts a mesh in two, across one local axis (used for cutting stems).
// Triangles that cross the cut are split, so the cut is exactly where the scissors closed.
// The mesh must be readable (Read/Write on in the model import settings).
public static class MeshSlicer
{
    // the original mesh data
    class Source
    {
        public Vector3[] vertices;
        public Vector3[] normals;
        public Vector4[] tangents;
        public Vector2[] uvs;
        public Color[] colors;
        public float[] distance;   // signed distance of each vertex from the cut
    }

    // one side of the cut, being built
    class Part
    {
        public List<Vector3> vertices = new List<Vector3>();
        public List<Vector3> normals = new List<Vector3>();
        public List<Vector4> tangents = new List<Vector4>();
        public List<Vector2> uvs = new List<Vector2>();
        public List<Color> colors = new List<Color>();
        public List<int>[] triangles;
        public Dictionary<int, int> fromOld = new Dictionary<int, int>();    // old vertex -> new vertex
        public Dictionary<long, int> fromEdge = new Dictionary<long, int>(); // cut edge -> new vertex
        public int triangleCount;
    }

    // Returns false if the cut misses the mesh (one side would be empty).
    public static bool Slice(Mesh mesh, int axis, float cutValue, out Mesh top, out Mesh bottom)
    {
        top = null;
        bottom = null;
        if (mesh == null || !mesh.isReadable) return false;

        Source s = new Source();
        s.vertices = mesh.vertices;
        s.normals = mesh.normals;
        s.tangents = mesh.tangents;
        s.uvs = mesh.uv;
        s.colors = mesh.colors;
        s.distance = new float[s.vertices.Length];
        for (int i = 0; i < s.vertices.Length; i++) s.distance[i] = s.vertices[i][axis] - cutValue;

        Part above = NewPart(mesh.subMeshCount);
        Part below = NewPart(mesh.subMeshCount);

        for (int sub = 0; sub < mesh.subMeshCount; sub++)
        {
            int[] tris = mesh.GetTriangles(sub);
            for (int t = 0; t < tris.Length; t += 3)
            {
                int[] corners = { tris[t], tris[t + 1], tris[t + 2] };
                ClipTriangle(s, above, sub, corners, true);
                ClipTriangle(s, below, sub, corners, false);
            }
        }

        if (above.triangleCount == 0 || below.triangleCount == 0) return false;

        top = ToMesh(s, above, mesh.name + "_Top");
        bottom = ToMesh(s, below, mesh.name + "_Bottom");
        return true;
    }

    static Part NewPart(int subMeshCount)
    {
        Part p = new Part();
        p.triangles = new List<int>[subMeshCount];
        for (int i = 0; i < subMeshCount; i++) p.triangles[i] = new List<int>();
        return p;
    }

    // Keeps the piece of the triangle that is on one side of the cut (0, 3 or 4 corners),
    // then turns that piece into triangles.
    static void ClipTriangle(Source s, Part part, int sub, int[] corners, bool keepAbove)
    {
        List<int> polygon = new List<int>(4);
        for (int k = 0; k < 3; k++)
        {
            int current = corners[k];
            int next = corners[(k + 1) % 3];
            bool currentIn = (s.distance[current] >= 0f) == keepAbove;
            bool nextIn = (s.distance[next] >= 0f) == keepAbove;

            if (currentIn) polygon.Add(AddOld(s, part, current));
            if (currentIn != nextIn) polygon.Add(AddOnCut(s, part, current, next));
        }

        for (int m = 1; m + 1 < polygon.Count; m++)
        {
            part.triangles[sub].Add(polygon[0]);
            part.triangles[sub].Add(polygon[m]);
            part.triangles[sub].Add(polygon[m + 1]);
            part.triangleCount++;
        }
    }

    static int AddOld(Source s, Part part, int old)
    {
        int index;
        if (part.fromOld.TryGetValue(old, out index)) return index;

        index = part.vertices.Count;
        part.vertices.Add(s.vertices[old]);
        if (s.normals.Length > 0) part.normals.Add(s.normals[old]);
        if (s.tangents.Length > 0) part.tangents.Add(s.tangents[old]);
        if (s.uvs.Length > 0) part.uvs.Add(s.uvs[old]);
        if (s.colors.Length > 0) part.colors.Add(s.colors[old]);
        part.fromOld[old] = index;
        return index;
    }

    // A new vertex where the edge a-b crosses the cut (shared by both triangles of that edge)
    static int AddOnCut(Source s, Part part, int a, int b)
    {
        if (a > b) { int swap = a; a = b; b = swap; }
        long key = (long)a * s.vertices.Length + b;

        int index;
        if (part.fromEdge.TryGetValue(key, out index)) return index;

        float t = s.distance[a] / (s.distance[a] - s.distance[b]);
        index = part.vertices.Count;
        part.vertices.Add(Vector3.Lerp(s.vertices[a], s.vertices[b], t));
        if (s.normals.Length > 0) part.normals.Add(Vector3.Lerp(s.normals[a], s.normals[b], t).normalized);
        if (s.tangents.Length > 0) part.tangents.Add(Vector4.Lerp(s.tangents[a], s.tangents[b], t));
        if (s.uvs.Length > 0) part.uvs.Add(Vector2.Lerp(s.uvs[a], s.uvs[b], t));
        if (s.colors.Length > 0) part.colors.Add(Color.Lerp(s.colors[a], s.colors[b], t));
        part.fromEdge[key] = index;
        return index;
    }

    static Mesh ToMesh(Source s, Part part, string name)
    {
        Mesh mesh = new Mesh();
        mesh.name = name;
        if (part.vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

        mesh.SetVertices(part.vertices);
        if (part.normals.Count == part.vertices.Count) mesh.SetNormals(part.normals);
        if (part.tangents.Count == part.vertices.Count) mesh.SetTangents(part.tangents);
        if (part.uvs.Count == part.vertices.Count) mesh.SetUVs(0, part.uvs);
        if (part.colors.Count == part.vertices.Count) mesh.SetColors(part.colors);

        mesh.subMeshCount = part.triangles.Length;
        for (int i = 0; i < part.triangles.Length; i++) mesh.SetTriangles(part.triangles[i], i);
        mesh.RecalculateBounds();
        return mesh;
    }
}
