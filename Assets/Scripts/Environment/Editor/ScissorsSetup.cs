using System.Linq;
using UnityEditor;
using UnityEngine;

// Little Bloom > Set Up Scissors
// Gives the Scissors prefab the florist scissors model. The old ProBuilder parts stay (only hidden),
// so grabbing and collisions work as before. Safe to run again.
public static class ScissorsSetup
{
    const string PrefabPath = "Assets/Prefabs/Cutting/Scissors.prefab";
    const string Folder = "Assets/Models/Tools/";
    static readonly Vector3 Pivot = new Vector3(0f, 0.005f, 0f);
    static readonly Vector3 CutZonePosition = new Vector3(0f, 0.005f, 0.085f);

    [MenuItem("Little Bloom/Set Up Scissors")]
    public static void Run()
    {
        string modelPath = Folder + "Florist_Scissors.fbx";
        var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
        if (importer == null) { Debug.LogError("Set Up Scissors: missing " + modelPath); return; }
        if (!importer.isReadable || importer.materialImportMode != ModelImporterMaterialImportMode.None)
        {
            importer.isReadable = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.SaveAndReimport();
        }
        var meshes = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<Mesh>().ToDictionary(m => m.name);

        Material steel = MakeMaterial("Scissors_Steel", new Color(0.82f, 0.84f, 0.87f), 0.75f, 0.72f);
        Material grip = MakeMaterial("Scissors_Grip", new Color(0.91f, 0.62f, 0.69f), 0f, 0.55f);
        Material gold = MakeMaterial("Scissors_Gold", new Color(0.91f, 0.76f, 0.47f), 0.8f, 0.7f);

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var controller = root.GetComponent<ScissorsController>();
            Renderer bladeA = SetUpHalf(controller.halfA, meshes["A_Blade"], meshes["A_Grip"], steel, grip);
            Renderer bladeB = SetUpHalf(controller.halfB, meshes["B_Blade"], meshes["B_Grip"], steel, grip);
            controller.bladeRenderers = new[] { bladeA, bladeB };
            controller.halfA.localEulerAngles = controller.openRotationA;
            controller.halfB.localEulerAngles = controller.openRotationB;

            Part(root.transform, "Screw", meshes["Screw"], gold).transform.localPosition = Pivot;

            // the cutting zone sits between the new blades
            Transform zone = controller.cutZoneTrigger.transform;
            zone.localPosition = CutZonePosition;
            zone.localRotation = Quaternion.identity;

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Set Up Scissors: done.");
    }

    static Renderer SetUpHalf(Transform half, Mesh blade, Mesh handle, Material steel, Material grip)
    {
        // move the turning point to the screw without moving the old colliders
        Vector3 shift = half.localPosition - Pivot;
        foreach (Transform child in half)
        {
            if (!child.name.StartsWith("Model_")) child.localPosition += shift;
        }
        half.localPosition = Pivot;

        foreach (MeshRenderer old in half.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!old.name.StartsWith("Model_")) old.enabled = false;
        }

        Part(half, "Model_Grip", handle, grip);
        return Part(half, "Model_Blade", blade, steel);
    }

    static MeshRenderer Part(Transform parent, string name, Mesh mesh, Material material)
    {
        Transform part = parent.Find(name);
        if (part == null)
        {
            part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
            part.SetParent(parent, false);
        }
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = part.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        return renderer;
    }

    static Material MakeMaterial(string name, Color color, float metallic, float smoothness)
    {
        string path = Folder + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.color = color;
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Glossiness", smoothness);
        EditorUtility.SetDirty(material);
        return material;
    }
}
