using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Little Bloom > Add Guide Toggle Button
// Builds a small, round brass-and-marble push button and wires it to the next-step guide.
// It is placed on the front counter (where the notebook is), off to one side so it is out of the way.
// Run it in EDIT mode (not Play). Running it again rebuilds the button from scratch.
public static class GuideToggleSetup
{
    const string MaterialFolder = "Assets/Materials/GuideToggle";

    [MenuItem("Little Bloom/Add Guide Toggle Button")]
    static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Guide toggle", "Stop Play mode first, then run this again.", "OK");
            return;
        }

        NextStepGuide guide = Object.FindFirstObjectByType<NextStepGuide>();
        if (guide == null)
        {
            EditorUtility.DisplayDialog("Guide toggle", "No NextStepGuide in the open scene.\nRun Little Bloom > Set Up Next-Step Guide first.", "OK");
            return;
        }

        foreach (GuideToggleButton old in Object.FindObjectsByType<GuideToggleButton>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Undo.DestroyObjectImmediate(old.gameObject);

        Vector3 position; Quaternion rotation;
        FindSpot(guide, out position, out rotation);

        GameObject root = new GameObject("GuideToggle");
        Undo.RegisterCreatedObjectUndo(root, "Add Guide Toggle Button");
        root.transform.SetPositionAndRotation(position, rotation);   // forward points at the player

        // marble base, a brass ring, a glowing dome button, and a little sign plaque behind it.
        // root.forward points at the player, so the plaque faces the player and reads upright.
        Material marble = GetMaterial("GuideToggle_Base",   new Color(0.95f, 0.93f, 0.88f), 0f, 0.5f);
        Material brass  = GetMaterial("GuideToggle_Brass",  new Color(0.83f, 0.62f, 0.26f), 1f, 0.85f);
        Material cap    = GetMaterial("GuideToggle_Cap",    new Color(0.45f, 0.45f, 0.45f), 0.2f, 0.9f);
        Material plate  = GetMaterial("GuideToggle_Plate",  new Color(0.14f, 0.12f, 0.10f), 0.2f, 0.4f);

        // one touch collider around the button part (not the plaque)
        GameObject button = new GameObject("Button");
        button.transform.SetParent(root.transform, false);
        BoxCollider box = button.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.025f, 0f);
        box.size = new Vector3(0.12f, 0.06f, 0.12f);
        Undo.AddComponent<XRSimpleInteractable>(button);
        TouchButton touch = Undo.AddComponent<TouchButton>(button);
        touch.pressDepth = 0.005f;

        Part(PrimitiveType.Cylinder, "Base", button.transform, new Vector3(0f, 0.008f, 0f), new Vector3(0.11f, 0.008f, 0.11f), marble);
        Part(PrimitiveType.Cylinder, "Ring", button.transform, new Vector3(0f, 0.016f, 0f), new Vector3(0.078f, 0.005f, 0.078f), brass);
        GameObject lamp = Part(PrimitiveType.Sphere, "Dome", button.transform, new Vector3(0f, 0.018f, 0f), new Vector3(0.062f, 0.036f, 0.062f), cap);
        touch.pressPart = lamp.transform;

        // the sign: a thin post and a plaque standing behind the button, facing the player
        Part(PrimitiveType.Cylinder, "Post", root.transform, new Vector3(0f, 0.04f, -0.064f), new Vector3(0.009f, 0.05f, 0.009f), brass);   // behind the plaque, hidden, so it never covers the text
        Part(PrimitiveType.Cube, "PlaqueBack", root.transform, new Vector3(0f, 0.088f, -0.0585f), new Vector3(0.215f, 0.064f, 0.004f), brass);
        Part(PrimitiveType.Cube, "Plaque", root.transform, new Vector3(0f, 0.088f, -0.056f), new Vector3(0.20f, 0.052f, 0.006f), plate);

        // the label, centered on the plaque, facing the player
        GameObject labelObject = new GameObject("Label");
        labelObject.transform.SetParent(root.transform, false);
        labelObject.transform.localPosition = new Vector3(0f, 0.088f, -0.052f);
        labelObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // readable side toward the player
        TextMeshPro label = labelObject.AddComponent<TextMeshPro>();
        label.text = "Guide  On";
        label.fontSize = 0.2f;
        label.fontStyle = FontStyles.Bold;
        label.enableAutoSizing = false;
        label.alignment = TextAlignmentOptions.Center;     // horizontal + vertical center
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        label.margin = Vector4.zero;
        label.color = new Color(0.96f, 0.93f, 0.86f);
        label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        label.rectTransform.sizeDelta = new Vector2(0.19f, 0.055f);

        GuideToggleButton toggle = Undo.AddComponent<GuideToggleButton>(root);
        toggle.guide = guide;
        toggle.lamp = lamp.GetComponent<Renderer>();
        toggle.label = label;
        UnityEventTools.AddVoidPersistentListener(touch.onPressed, toggle.Press);

        EditorUtility.SetDirty(touch);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        EditorGUIUtility.PingObject(root);
    }

    // Right next to the desk bell, on the same counter.
    static void FindSpot(NextStepGuide guide, out Vector3 position, out Quaternion rotation)
    {
        GameLoop loop = guide.gameLoop != null ? guide.gameLoop : Object.FindFirstObjectByType<GameLoop>();

        // the bell = the touch button wired to OnBellPressed
        Transform bell = null;
        foreach (TouchButton b in Object.FindObjectsByType<TouchButton>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            int events = b.onPressed.GetPersistentEventCount();
            for (int i = 0; i < events; i++)
            {
                if (b.onPressed.GetPersistentMethodName(i) == "OnBellPressed") { bell = b.transform; break; }
            }
            if (bell != null) break;
        }

        Transform anchor = bell != null ? bell : (loop != null && loop.notebook != null ? loop.notebook : null);
        Vector3 basePos = anchor != null ? anchor.position : new Vector3(0f, 1.1f, 0f);

        // the top of the counter = the lowest point of the bell (its base sits on the counter)
        float deskTop = basePos.y;
        if (bell != null)
        {
            Renderer[] own = bell.GetComponentsInChildren<Renderer>();
            if (own.Length > 0)
            {
                float lowest = own[0].bounds.min.y;
                for (int i = 1; i < own.Length; i++) lowest = Mathf.Min(lowest, own[i].bounds.min.y);
                deskTop = lowest;
            }
        }

        // player direction (horizontal), so we can offset sideways along the counter
        Vector3 toPlayer = Vector3.back;
        Camera cam = Camera.main;
        if (cam != null)
        {
            Vector3 d = cam.transform.position - basePos; d.y = 0f;
            if (d.sqrMagnitude > 0.0001f) toPlayer = d.normalized;
        }
        Vector3 right = Vector3.Cross(Vector3.up, toPlayer).normalized;

        // beside the bell (to the player's left) and a touch toward the player
        position = basePos + (-right) * 0.17f + toPlayer * 0.04f;
        position.y = deskTop;

        // face straight toward the player, snapped to the nearest world axis (no diagonal)
        Vector3 facing = Mathf.Abs(toPlayer.x) > Mathf.Abs(toPlayer.z)
            ? new Vector3(Mathf.Sign(toPlayer.x), 0f, 0f)
            : new Vector3(0f, 0f, Mathf.Sign(toPlayer.z));
        rotation = Quaternion.LookRotation(facing, Vector3.up);
    }

    static GameObject Part(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 scale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = material;
        return part;
    }

    static Material GetMaterial(string name, Color color, float metallic, float smoothness)
    {
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
            AssetDatabase.CreateFolder("Assets/Materials", "GuideToggle");
        }
        string path = MaterialFolder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.color = color;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        return material;
    }
}
