using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Little Bloom > Arrange Lavender
// Fans out the lavender standing in a vase: each stem leans a bit outwards, turns its curve its own way
// and sits a little higher or lower. The stems pivot at the rim, so they don't go through the wall.
// Safe to run again: the result is the same.
public static class LavenderSetup
{
    const float RimAboveMiddle = 0.2f;
    const float BottomBelowMiddle = 0.12f;

    [MenuItem("Little Bloom/Arrange Lavender")]
    public static void Run()
    {
        var flowers = Object.FindObjectsByType<FlowerItem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var filters = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int count = 0;

        foreach (MeshFilter vaseFilter in filters)
        {
            Transform vase = vaseFilter.transform;
            if (!System.Text.RegularExpressions.Regex.IsMatch(vase.name, @"^Vase\d+$")) continue;

            var inVase = new System.Collections.Generic.List<Transform>();
            foreach (FlowerItem flower in flowers)
            {
                Vector3 offset = flower.transform.position - vase.position;
                if (flower.flowerName == "Lavender" && flower.transform.up.y > 0.5f
                    && new Vector2(offset.x, offset.z).magnitude < 0.2f && Mathf.Abs(offset.y) < 0.3f)
                {
                    inVase.Add(flower.transform);
                }
            }
            inVase.Sort((a, b) => a.GetSiblingIndex().CompareTo(b.GetSiblingIndex()));

            for (int i = 0; i < inVase.Count; i++)
            {
                Arrange(inVase[i], vase.position, i);
                count++;
            }
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Arrange Lavender: " + count + " stems. Press Ctrl+S.");
    }

    static void Arrange(Transform stem, Vector3 vase, int number)
    {
        // where the stem passes the rim: this point stays
        float rim = vase.y + RimAboveMiddle;
        Vector3 pivot = stem.position + stem.up * ((rim - stem.position.y) / stem.up.y);

        Vector3 outwards = new Vector3(pivot.x - vase.x, 0f, pivot.z - vase.z);
        if (outwards.magnitude < 0.01f) outwards = Quaternion.Euler(0f, number * 137f, 0f) * Vector3.forward * 0.01f;
        outwards.Normalize();

        float lean = 6f + (number * 5 % 7);                 // 6 to 12 degrees
        float turn = (number * 67 % 90) - 45f;              // the curve does not always point straight out
        float raise = ((number * 3 % 5) - 2) * 0.016f;

        Vector3 up = Vector3.RotateTowards(Vector3.up, outwards, lean * Mathf.Deg2Rad, 0f);
        float yaw = Vector3.SignedAngle(CurveSide(stem), outwards, Vector3.up) + turn;

        Undo.RecordObject(stem, "Arrange lavender");
        stem.rotation = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, yaw, 0f);
        float rootHeight = vase.y - BottomBelowMiddle + raise;
        stem.position = pivot - up * ((rim - rootHeight) / up.y);
        PrefabUtility.RecordPrefabInstancePropertyModifications(stem);
    }

    // the side the stem bends to, in the flower's own space
    static Vector3 CurveSide(Transform flower)
    {
        Transform part = flower.Find("Stem");
        MeshFilter filter = part != null ? part.GetComponent<MeshFilter>() : null;
        if (filter == null || filter.sharedMesh == null) return Vector3.right;
        Vector3 middle = filter.sharedMesh.bounds.center;
        Vector3 side = new Vector3(middle.x, 0f, middle.z);
        return side.sqrMagnitude > 0.000001f ? side.normalized : Vector3.right;
    }
}
