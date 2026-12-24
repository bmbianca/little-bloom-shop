using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Little Bloom > Set Up Vases
// 1. makes the materials (shop palette) and a prefab for each vase model (for decoration)
// 2. gives the graybox vases in the open scene (Vase1 ... Vase16) a new look:
//    only the mesh and the material change, so flowers, colliders and scripts stay as they are
// Safe to run again. Edit > Undo brings the scene back.
public static class VaseSetup
{
    const string Models = "Assets/Models/Vases/";
    const string Prefabs = "Assets/Prefabs/Vases";
    const string ProbeName = "BucketReflections";
    const float StemRadius = 0.074f;   // stems must stay this close to the middle of the vase

    [MenuItem("Little Bloom/Set Up Vases")]
    public static void Run()
    {
        Mesh fluted = LoadMesh("Vase_Fluted_Wide");
        Mesh twisted = LoadMesh("Vase_Twisted_Wide");
        Mesh wavy = LoadMesh("Vase_Wavy_Wide");
        if (fluted == null || twisted == null || wavy == null) return;

        // the shop palette, in the order the colors are used along a row
        RemoveReflections();

        Material ivory = VaseMaterial("Vase_Ivory", "#F3EFE0");
        Material pink = VaseMaterial("Vase_Pink", "#F8D8E4");
        Material olive = VaseMaterial("Vase_Olive", "#AEBB8B");
        Material brown = VaseMaterial("Vase_Brown", "#BFA48E");
        Material pistachio = VaseMaterial("Vase_Pistachio", "#D8E0AE");
        Material cocoa = VaseMaterial("Vase_Cocoa", "#90827A");
        Material[] colors = { ivory, pink, olive, ivory, brown, pistachio, cocoa, pink };
        MakePrefab("Vase_Fluted", ivory);
        MakePrefab("Vase_Twisted", ivory);
        MakePrefab("Vase_Wavy", ivory);

        var flowers = Object.FindObjectsByType<FlowerItem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var filters = Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        int replaced = 0, moved = 0;

        foreach (MeshFilter filter in filters)
        {
            Match name = Regex.Match(filter.name, @"^Vase(\d+)$");
            if (!name.Success) continue;
            int number = int.Parse(name.Groups[1].Value);

            // the two rows get fluted and twisted in turns, the last pair is wavy
            Mesh mesh = number >= 15 ? wavy : (number % 2 == 1 ? fluted : twisted);

            RemoveProBuilder(filter.gameObject);

            Undo.RecordObject(filter, "Set up vases");
            filter.hideFlags = HideFlags.None;
            filter.sharedMesh = mesh;
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);

            MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                Undo.RecordObject(renderer, "Set up vases");
                renderer.sharedMaterials = new[] { colors[ColorIndex(filter.transform, filters, colors.Length)] };
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }

            moved += GatherStems(filter.transform, flowers);
            replaced++;
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Set Up Vases: " + replaced + " vases changed, " + moved + " flowers moved closer to the middle. Press Ctrl+S.");
    }

    // The flowers were placed for a wider cylinder: bring them (and their tilt) a bit towards the middle.
    static int GatherStems(Transform vase, FlowerItem[] flowers)
    {
        var mine = new List<Transform>();
        float widest = 0f;
        foreach (FlowerItem flower in flowers)
        {
            Transform stem = flower.transform;
            Vector3 offset = stem.position - vase.position;
            if (new Vector2(offset.x, offset.z).magnitude > 0.2f || Mathf.Abs(offset.y) > 0.3f) continue;
            if (stem.up.y < 0.5f) continue;   // lying flowers are not in a vase

            mine.Add(stem);

            // the leaves below the rim are hidden while the flower is in the vase
            var hider = stem.GetComponent<LeavesHiddenInVase>();
            if (hider == null) hider = Undo.AddComponent<LeavesHiddenInVase>(stem.gameObject);
            Undo.RecordObject(hider, "Set up vases");
            hider.rimHeight = vase.position.y + 0.2f;
            PrefabUtility.RecordPrefabInstancePropertyModifications(hider);
            // how far from the middle the stem is when it passes the neck and the rim
            foreach (float height in new[] { 0.11f, 0.2f })
            {
                Vector3 at = offset + stem.up * ((height - offset.y) / stem.up.y);
                widest = Mathf.Max(widest, new Vector2(at.x, at.z).magnitude);
            }
        }

        if (widest <= StemRadius + 0.001f) return 0;
        float k = StemRadius / widest;

        foreach (Transform stem in mine)
        {
            Undo.RecordObject(stem, "Set up vases");
            Vector3 offset = stem.position - vase.position;
            Vector3 up = stem.up;
            Vector3 straighter = new Vector3(up.x * k, up.y, up.z * k).normalized;
            stem.rotation = Quaternion.FromToRotation(up, straighter) * stem.rotation;
            stem.position = vase.position + new Vector3(offset.x * k, offset.y, offset.z * k);
            PrefabUtility.RecordPrefabInstancePropertyModifications(stem);
        }
        return mine.Count;
    }

    // ProBuilder would build the old cylinder again, so it has to go.
    // The old mesh is kept: the vase collider still uses it.
    static void RemoveProBuilder(GameObject vase)
    {
        Component shape = vase.GetComponent("ProBuilderShape");   // internal class, found by name
        if (shape != null) Undo.DestroyObjectImmediate(shape);

        var builder = vase.GetComponent<UnityEngine.ProBuilder.ProBuilderMesh>();
        if (builder == null) return;
        builder.preserveMeshAssetOnDestroy = true;
        Undo.DestroyObjectImmediate(builder);
    }

    static Mesh LoadMesh(string model)
    {
        // the guide outline needs to read the mesh
        var importer = AssetImporter.GetAtPath(Models + model + ".fbx") as ModelImporter;
        if (importer != null && !importer.isReadable)
        {
            importer.isReadable = true;
            importer.SaveAndReimport();
        }

        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(Models + model + ".fbx"))
        {
            Mesh mesh = asset as Mesh;
            if (mesh == null) continue;
            // the models are 40 cm tall, with the pivot in the middle, like the graybox cylinders
            if (Mathf.Abs(mesh.bounds.size.y - 0.4f) < 0.08f) return mesh;
            Debug.LogError("Set Up Vases: " + model + " has the wrong size or axis: " + mesh.bounds.size);
            return null;
        }
        Debug.LogError("Set Up Vases: model not found: " + Models + model + ".fbx");
        return null;
    }

    // Same as above, then every vase becomes the same ivory metal bucket, and the stands are set up too.
    [MenuItem("Little Bloom/Set Up Buckets (all vases)")]
    public static void RunWithBuckets()
    {
        Run();

        Mesh bucket = LoadMesh("Bucket_Zinc");
        if (bucket == null) return;
        Material zinc = ZincMaterial();
        MakePrefab("Bucket_Zinc", zinc);

        int count = 0;
        foreach (MeshFilter filter in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!Regex.IsMatch(filter.name, @"^Vase\d+$")) continue;

            Undo.RecordObject(filter, "Zinc buckets");
            filter.sharedMesh = bucket;
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);

            MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                Undo.RecordObject(renderer, "Zinc buckets");
                renderer.sharedMaterials = new[] { zinc };
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            count++;
        }

        RemoveReflections();
        CaptureReflections("VaseRow1");
        CaptureReflections("VaseRow2");
        StandSetup.Run();
        NameTagSetup.Run();
        AssetDatabase.SaveAssets();
        Debug.Log("Set Up Vases: " + count + " ivory buckets. Press Ctrl+S.");
    }

    // Shiny metal needs something to mirror: a picture of the shop, taken once above the first row,
    // used by a reflection probe that covers only that row (one probe for each row). Costs nothing while playing.
    static void CaptureReflections(string rowName)
    {
        GameObject row = GameObject.Find(rowName);
        if (row == null) return;

        Bounds area = new Bounds();
        bool first = true;
        foreach (Transform child in row.transform)
        {
            if (!Regex.IsMatch(child.name, @"^Vase\d+$")) continue;
            if (first) area = new Bounds(child.position, Vector3.zero);
            else area.Encapsulate(child.position);
            first = false;
        }
        if (first) return;

        var cube = new Cubemap(256, TextureFormat.RGBA32, true);
        var eye = new GameObject("TempEye").AddComponent<Camera>();
        eye.transform.position = area.center + Vector3.up * 0.55f;
        eye.nearClipPlane = 0.05f;
        eye.RenderToCubemap(cube);
        Object.DestroyImmediate(eye.gameObject);

        string path = Models + "Reflections_" + rowName + ".cubemap";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(cube, path);

        var holder = new GameObject(ProbeName + "_" + rowName);
        Undo.RegisterCreatedObjectUndo(holder, "Zinc buckets");
        holder.transform.position = area.center;
        ReflectionProbe probe = holder.AddComponent<ReflectionProbe>();
        probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
        probe.customBakedTexture = cube;
        probe.size = area.size + new Vector3(0.5f, 0.6f, 0.4f);
    }

    static void RemoveReflections()
    {
        foreach (ReflectionProbe probe in Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
        {
            if (probe.name.StartsWith(ProbeName)) Undo.DestroyObjectImmediate(probe.gameObject);
        }
    }

    // Glossy ivory metal. What it mirrors comes from the reflection probe over the row.
    static Material ZincMaterial()
    {
        Material material = VaseMaterial("Bucket_Zinc", "#F6EEDB");
        material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(Models + "Zinc_Spangle.png");
        material.SetFloat("_Metallic", 0.55f);
        material.SetFloat("_Glossiness", 0.74f);
        EditorUtility.SetDirty(material);
        return material;
    }

    // The color follows the place of the vase in its row, so neighbors are different.
    // The second row starts three colors later.
    static int ColorIndex(Transform vase, MeshFilter[] all, int count)
    {
        int place = 0;
        foreach (MeshFilter other in all)
        {
            Transform t = other.transform;
            if (t != vase && t.parent == vase.parent && Regex.IsMatch(t.name, @"^Vase\d+$")
                && t.position.z < vase.position.z) place++;
        }
        bool secondRow = vase.parent != null && vase.parent.name == "VaseRow2";
        return (place + (secondRow ? 3 : 0)) % count;
    }

    static Material VaseMaterial(string name, string hex)
    {
        string path = Models + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = material == null;
        if (isNew) material = new Material(Shader.Find("Standard"));

        Color color;
        ColorUtility.TryParseHtmlString(hex, out color);
        material.color = color;
        material.SetFloat("_Metallic", 0f);
        material.SetFloat("_Glossiness", 0.3f);

        if (isNew) AssetDatabase.CreateAsset(material, path);
        else EditorUtility.SetDirty(material);
        return material;
    }

    static void MakePrefab(string model, Material material)
    {
        string path = Prefabs + "/" + model + ".prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;

        Mesh mesh = LoadMesh(model);
        if (mesh == null) return;
        if (!AssetDatabase.IsValidFolder(Prefabs)) AssetDatabase.CreateFolder("Assets/Prefabs", "Vases");

        var vase = new GameObject(model);
        vase.AddComponent<MeshFilter>().sharedMesh = mesh;
        vase.AddComponent<MeshRenderer>().sharedMaterial = material;
        CapsuleCollider capsule = vase.AddComponent<CapsuleCollider>();
        capsule.height = mesh.bounds.size.y;
        capsule.radius = Mathf.Max(mesh.bounds.extents.x, mesh.bounds.extents.z);
        PrefabUtility.SaveAsPrefabAsset(vase, path);
        Object.DestroyImmediate(vase);
    }
}
