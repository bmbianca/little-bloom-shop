using System.Collections.Generic;
using UnityEngine;

// The stem of a flower inside the wrapped bouquet.
// The top of the stem stays as it is. The part inside the paper is replaced by a thin tube
// that bends to the ribbon and then goes straight down, next to the other stems.
// Added by the BouquetArranger.
public class BentStem : MonoBehaviour
{
    const int Sides = 8;

    MeshFilter stem;
    Mesh fullStem;        // the stem before it was bent
    Mesh topPart;
    Mesh tubeMesh;
    GameObject tube;

    List<Vector3> path = new List<Vector3>();   // from the join down, in flower space
    float topRadius;      // as thick as the stem where it was cut
    float radius;         // inside the ribbon
    Vector2 uv;
    int materialIndex;

    // Back to the normal stem (the bouquet can be arranged again before it is wrapped).
    public void Restore()
    {
        if (stem != null && fullStem != null) stem.sharedMesh = fullStem;
        if (tube != null) { tube.name = "OldStem"; tube.SetActive(false); Destroy(tube); }
        if (topPart != null) Destroy(topPart);
        if (tubeMesh != null) Destroy(tubeMesh);
        tube = null;
        topPart = null;
        tubeMesh = null;
        fullStem = null;
        stem = null;
    }

    void OnDestroy()
    {
        if (topPart != null) Destroy(topPart);
        if (tubeMesh != null) Destroy(tubeMesh);
    }

    // Cuts the stem at this height (flower space) and remembers where the tube starts.
    // A stem with branches is cut lower, where there is only one stem.
    // Returns false if the stem ends above the cut (a short stem needs no bending).
    public bool CutAt(Cuttable stemPart, float height, float stemEnd, out Vector3 join)
    {
        join = Vector3.zero;
        stem = stemPart.GetComponent<MeshFilter>();
        if (stem == null || stem.sharedMesh == null) return false;
        fullStem = stem.sharedMesh;

        Bounds b = fullStem.bounds;
        int axis = 0;
        if (b.size.y > b.size[axis]) axis = 1;
        if (b.size.z > b.size[axis]) axis = 2;

        for (float h = height; h > stemEnd + 0.01f; h -= 0.02f)
        {
            Vector3 inMesh = stem.transform.InverseTransformPoint(transform.TransformPoint(new Vector3(0f, h, 0f)));
            Mesh top, bottom;
            if (!MeshSlicer.Slice(fullStem, axis, inMesh[axis], out top, out bottom)) return false;
            Destroy(bottom);

            // the ring of new points at the cut. A stem can have two materials (rose: stem and thorns),
            // the one with the most points at the cut is the stem itself.
            Vector3[] v = top.vertices;
            Vector2[] uvs = top.uv;
            float edge = inMesh[axis] + b.size[axis] * 0.0001f;
            HashSet<int> ring = new HashSet<int>();
            for (int sub = 0; sub < top.subMeshCount; sub++)
            {
                HashSet<int> onCut = new HashSet<int>();
                int[] tris = top.GetTriangles(sub);
                for (int i = 0; i < tris.Length; i++) if (v[tris[i]][axis] <= edge) onCut.Add(tris[i]);
                if (onCut.Count <= ring.Count) continue;
                ring = onCut;
                materialIndex = sub;
            }
            Vector3 min = Vector3.one * 100f, max = Vector3.one * -100f;
            List<Vector2> colors = new List<Vector2>();
            foreach (int i in ring)
            {
                Vector3 p = transform.InverseTransformPoint(stem.transform.TransformPoint(v[i]));
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
                if (uvs.Length > 0) colors.Add(uvs[i]);
            }
            float width = Mathf.Max(max.x - min.x, max.z - min.z);
            if (ring.Count < 3 || width > 0.022f)
            {
                Destroy(top);
                continue;
            }

            // one color for the whole tube: from the middle of the texture strip (thorns are at its edge)
            colors.Sort((x, y) => x.x.CompareTo(y.x));
            if (colors.Count > 0) uv = colors[colors.Count / 2];

            topPart = top;
            stem.sharedMesh = top;
            topRadius = Mathf.Max(width * 0.5f, 0.0015f);
            radius = Mathf.Min(topRadius, 0.004f);
            join = (min + max) * 0.5f;
            return true;
        }
        return false;
    }

    // points: the middle of the stem from the join down (world space).
    // length: how much stem there is below the join.
    public void Bend(List<Vector3> points, float length)
    {
        path.Clear();
        for (int i = 0; i < points.Count; i++)
        {
            Vector3 p = transform.InverseTransformPoint(points[i]);
            if (i > 0)
            {
                float step = Vector3.Distance(path[path.Count - 1], p);
                if (step >= length)
                {
                    path.Add(Vector3.MoveTowards(path[path.Count - 1], p, length));
                    break;
                }
                length -= step;
            }
            path.Add(p);
        }

        tube = new GameObject("StemInPaper");
        tube.transform.SetParent(transform, false);
        tubeMesh = new Mesh();
        tubeMesh.name = "StemInPaper";
        Material[] stemMaterials = stem.GetComponent<Renderer>().sharedMaterials;
        tube.AddComponent<MeshFilter>().sharedMesh = tubeMesh;
        tube.AddComponent<MeshRenderer>().sharedMaterial = stemMaterials[Mathf.Min(materialIndex, stemMaterials.Length - 1)];
        BuildTube();
    }

    // Shortens the stem to this height (in the space of the bouquet). Returns true if something was cut.
    public bool Trim(Transform space, float height)
    {
        if (tube == null) return false;
        for (int i = 1; i < path.Count; i++)
        {
            float above = space.InverseTransformPoint(transform.TransformPoint(path[i - 1])).y;
            float below = space.InverseTransformPoint(transform.TransformPoint(path[i])).y;
            if (below >= height) continue;
            path[i] = Vector3.Lerp(path[i - 1], path[i], Mathf.InverseLerp(above, below, height));
            path.RemoveRange(i + 1, path.Count - i - 1);
            BuildTube();
            return true;
        }
        return false;
    }

    void BuildTube()
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Vector4> tangents = new List<Vector4>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();

        Vector3 side = Vector3.right;
        for (int i = 0; i < path.Count; i++)
        {
            Vector3 along = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
            side = Vector3.ProjectOnPlane(side, along).normalized;
            Vector3 other = Vector3.Cross(along, side);
            float thick = Mathf.Lerp(topRadius, radius, i / 8f);   // a thick stem gets thinner on its way to the ribbon
            for (int k = 0; k < Sides; k++)
            {
                float a = 2f * Mathf.PI * k / Sides;
                Vector3 n = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                vertices.Add(path[i] + n * thick);
                normals.Add(n);
                tangents.Add(new Vector4(along.x, along.y, along.z, 1f));
                uvs.Add(uv);
                if (i == 0) continue;
                int here = i * Sides + k, next = i * Sides + (k + 1) % Sides;
                triangles.Add(here - Sides); triangles.Add(next - Sides); triangles.Add(here);
                triangles.Add(next - Sides); triangles.Add(next); triangles.Add(here);
            }
        }

        // close the cut end
        int last = path.Count - 1;
        Vector3 down = (path[last] - path[last - 1]).normalized;
        int first = vertices.Count;
        for (int k = 0; k < Sides; k++)
        {
            vertices.Add(vertices[last * Sides + k]);
            normals.Add(down);
            tangents.Add(new Vector4(side.x, side.y, side.z, 1f));
            uvs.Add(uv);
            if (k >= 2) { triangles.Add(first); triangles.Add(first + k - 1); triangles.Add(first + k); }
        }

        tubeMesh.Clear();
        tubeMesh.SetVertices(vertices);
        tubeMesh.SetNormals(normals);
        tubeMesh.SetTangents(tangents);
        tubeMesh.SetUVs(0, uvs);
        tubeMesh.SetTriangles(triangles, 0);
        tubeMesh.RecalculateBounds();
    }
}
