using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Little Bloom > Set Up Next-Step Guide
// Adds NextStepGuide to the GameLoop and a GuideTarget (with its step name) to the objects of the
// shop: door sign, notebook, desk bell, paper rolls, ribbon spools, paper flaps and the vases.
// It can be run again at any time: it never adds the same step twice to an object.
public static class GuideSetup
{
    static Dictionary<string, int> counts;

    [MenuItem("Little Bloom/Set Up Next-Step Guide")]
    static void Run()
    {
        GameLoop loop = Object.FindFirstObjectByType<GameLoop>();
        if (loop == null)
        {
            EditorUtility.DisplayDialog("Next-Step Guide", "No GameLoop found in the open scene.\nOpen ver2_scene first.", "OK");
            return;
        }

        counts = new Dictionary<string, int>();

        NextStepGuide guide = loop.GetComponent<NextStepGuide>();
        if (guide == null) guide = Undo.AddComponent<NextStepGuide>(loop.gameObject);
        Undo.RecordObject(guide, "Next-Step Guide");
        guide.gameLoop = loop;
        EditorUtility.SetDirty(guide);

        // sign, notebook and bell: the touch buttons that call the GameLoop
        TouchButton[] buttons = Object.FindObjectsByType<TouchButton>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int b = 0; b < buttons.Length; b++)
        {
            int events = buttons[b].onPressed.GetPersistentEventCount();
            for (int i = 0; i < events; i++)
            {
                string method = buttons[b].onPressed.GetPersistentMethodName(i);
                if (method == "OnSignPressed") Mark(buttons[b].gameObject, "sign");
                else if (method == "OnNotebookPressed") Mark(buttons[b].gameObject, "notebook");
                else if (method == "OnBellPressed") Mark(buttons[b].gameObject, "bell");
            }
        }
        // if no button was found, use the objects the GameLoop knows
        if (Count("sign") == 0 && loop.sign != null) Mark(loop.sign.gameObject, "sign");
        if (Count("notebook") == 0 && loop.notebook != null) Mark(loop.notebook.gameObject, "notebook");

        // paper rolls and ribbon spools
        PaperRoll[] rolls = Object.FindObjectsByType<PaperRoll>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < rolls.Length; i++) Mark(rolls[i].gameObject, "paper");

        WrapDispenser[] dispensers = Object.FindObjectsByType<WrapDispenser>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < dispensers.Length; i++)
        {
            bool ribbon = false;
            if (dispensers[i].itemPrefab != null)
            {
                WrapItem item = dispensers[i].itemPrefab.GetComponent<WrapItem>();
                ribbon = item != null && item.isRibbon;
            }
            Mark(dispensers[i].gameObject, ribbon ? "ribbon" : "paper");
        }

        // paper flaps
        PaperFlap[] flaps = Object.FindObjectsByType<PaperFlap>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < flaps.Length; i++) Mark(flaps[i].gameObject, "flap");

        // vases
        for (int v = 1; v <= 10; v++)
        {
            GameObject vase = GameObject.Find("Vase" + v);
            if (vase != null) Mark(vase, "vase");
        }

        EditorSceneManager.MarkSceneDirty(loop.gameObject.scene);

        string report = "Next-Step Guide set up.\n\nNew GuideTargets added:\n";
        string[] steps = { "sign", "notebook", "paper", "vase", "flap", "ribbon", "bell" };
        for (int i = 0; i < steps.Length; i++)
        {
            report += "  " + steps[i] + ": " + Count(steps[i]) + "\n";
        }
        report += "\nA step with 0 means nothing was found for it: add a GuideTarget by hand on that object.";
        report += "\nSave the scene (Ctrl+S).";
        Debug.Log("[Guide] " + report);
        EditorUtility.DisplayDialog("Next-Step Guide", report, "OK");
    }

    static void Mark(GameObject go, string step)
    {
        GuideTarget[] existing = go.GetComponents<GuideTarget>();
        for (int i = 0; i < existing.Length; i++)
        {
            if (existing[i].stepId == step) return;
        }

        GuideTarget target = Undo.AddComponent<GuideTarget>(go);
        target.stepId = step;
        EditorUtility.SetDirty(target);

        if (!counts.ContainsKey(step)) counts[step] = 0;
        counts[step]++;
    }

    static int Count(string step)
    {
        int n;
        return counts.TryGetValue(step, out n) ? n : 0;
    }
}
