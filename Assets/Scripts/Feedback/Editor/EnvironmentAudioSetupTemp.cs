using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class EnvironmentAudioSetupTemp
{
    const string ScenePath = "Assets/Scenes/ver2_scene.unity";
    const string DoorBellPath = "Assets/Audio/Environment/freesound_community-door-bell-sound-99933.mp3";
    const string PageFlipPath = "Assets/Audio/Environment/freesound_community-page-flip-47177.mp3";
    const string EveningPath = "Assets/Audio/Environment/freesound_community-suburban-evening-18141.mp3";

    public static void Run()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // Stream the long evening ambience clip to keep RAM low
        AudioImporter eveningImporter = AssetImporter.GetAtPath(EveningPath) as AudioImporter;
        if (eveningImporter != null)
        {
            AudioImporterSampleSettings settings = eveningImporter.defaultSampleSettings;
            if (settings.loadType != AudioClipLoadType.Streaming)
            {
                settings.loadType = AudioClipLoadType.Streaming;
                eveningImporter.defaultSampleSettings = settings;
                eveningImporter.SaveAndReimport();
            }
        }

        AudioClip doorBell = AssetDatabase.LoadAssetAtPath<AudioClip>(DoorBellPath);
        AudioClip pageFlip = AssetDatabase.LoadAssetAtPath<AudioClip>(PageFlipPath);
        AudioClip evening = AssetDatabase.LoadAssetAtPath<AudioClip>(EveningPath);

        EditorSceneManager.OpenScene(ScenePath);

        GameLoop loop = Object.FindFirstObjectByType<GameLoop>();
        if (loop != null && doorBell != null)
        {
            loop.newOrderSound = doorBell;
            EditorUtility.SetDirty(loop);
        }

        ShopSign sign = Object.FindFirstObjectByType<ShopSign>();
        if (sign != null && pageFlip != null)
        {
            sign.flipSound = pageFlip;
            sign.flipVolume = 0.8f;
            EditorUtility.SetDirty(sign);
        }

        EnvironmentAudio env = Object.FindFirstObjectByType<EnvironmentAudio>();
        if (env != null && evening != null)
        {
            env.eveningAmbience = evening;
            env.eveningVolume = 0.16f;
            env.eveningFadeDuration = 2.5f;
            EditorUtility.SetDirty(env);
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();

        Debug.Log($"[EnvironmentAudioSetupTemp] Wired doorBell={(doorBell != null ? doorBell.name : "null")} on GameLoop={(loop != null ? loop.name : "null")}, pageFlip={(pageFlip != null ? pageFlip.name : "null")} on ShopSign={(sign != null ? sign.name : "null")}, evening={(evening != null ? evening.name : "null")} on EnvironmentAudio={(env != null ? env.name : "null")}");
    }
}
