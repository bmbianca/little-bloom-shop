using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Little Bloom > Set Up Bucket Stands
// Gives the white cubes under the vases (BucketStand...) a new look:
// wooden crates and beige plinths with an oak frame, in turns along both rows.
// Only the mesh and the materials change, the colliders stay. Safe to run again.
public static class StandSetup
{
    const string Models = "Assets/Models/Vases/";

    [MenuItem("Little Bloom/Set Up Bucket Stands")]
    public static void Run()
    {
        Texture2D grain = OakTexture();
        Material oak = StandMaterial("Stand_Oak", Color.white, grain);
        Material beige = StandMaterial("Stand_Beige", new Color32(0xE8, 0xDB, 0xC0, 0xFF), null);

        int changed = 0;
        foreach (MeshFilter filter in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!Regex.IsMatch(filter.name, @"^BucketStand\d+$") || filter.transform.parent == null) continue;

            string model = IsCrate(filter.transform) ? "Stand_Crate" : "Stand_Panel";
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(Models + model + ".fbx");
            if (source == null)
            {
                Debug.LogError("Set Up Bucket Stands: model not found: " + model);
                return;
            }
            Mesh mesh = source.GetComponentInChildren<MeshFilter>().sharedMesh;
            if (Mathf.Abs(mesh.bounds.size.y - 0.35f) > 0.05f)
            {
                Debug.LogError("Set Up Bucket Stands: " + model + " has the wrong size or axis: " + mesh.bounds.size);
                return;
            }

            // same order of materials as in the model
            Material[] slots = source.GetComponentInChildren<MeshRenderer>().sharedMaterials;
            var materials = new Material[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                materials[i] = slots[i] != null && slots[i].name.Contains("Cream") ? beige : oak;
            }

            RemoveProBuilder(filter.gameObject);

            Undo.RecordObject(filter, "Set up stands");
            filter.hideFlags = HideFlags.None;
            filter.sharedMesh = mesh;
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);

            MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                Undo.RecordObject(renderer, "Set up stands");
                renderer.sharedMaterials = materials;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            changed++;
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Set Up Bucket Stands: " + changed + " stands changed. Press Ctrl+S.");
    }

    // Every other stand in a row is a crate; the second row starts with the other kind,
    // so two stands facing each other are different too.
    static bool IsCrate(Transform stand)
    {
        int place = 0;
        foreach (Transform other in stand.parent)
        {
            if (other != stand && other.name.StartsWith("BucketStand") && other.localPosition.z < stand.localPosition.z) place++;
        }
        int row = stand.parent.name == "VaseRow2" ? 1 : 0;
        return (place + row) % 2 == 0;
    }

    // ProBuilder would build the old cube again. The old mesh is kept for the collider.
    static void RemoveProBuilder(GameObject stand)
    {
        Component shape = stand.GetComponent("ProBuilderShape");
        if (shape != null) Undo.DestroyObjectImmediate(shape);

        var builder = stand.GetComponent<UnityEngine.ProBuilder.ProBuilderMesh>();
        if (builder == null) return;
        builder.preserveMeshAssetOnDestroy = true;
        Undo.DestroyObjectImmediate(builder);
    }

    // Sharp at a distance and at an angle, without shimmer in the headset.
    static Texture2D OakTexture()
    {
        string path = Models + "Stand_Oak.jpg";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null && (importer.anisoLevel != 4 || importer.filterMode != FilterMode.Trilinear))
        {
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.maxTextureSize = 1024;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material StandMaterial(string name, Color color, Texture2D texture)
    {
        string path = Models + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = material == null;
        if (isNew) material = new Material(Shader.Find("Standard"));

        material.color = color;
        material.mainTexture = texture;
        material.SetFloat("_Metallic", 0f);
        material.SetFloat("_Glossiness", 0.2f);
        material.enableInstancing = true;   // eight equal stands are drawn together

        if (isNew) AssetDatabase.CreateAsset(material, path);
        else EditorUtility.SetDirty(material);
        return material;
    }
}
