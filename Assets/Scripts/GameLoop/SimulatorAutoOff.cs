using UnityEngine;
using UnityEngine.XR;

// The XR Device Simulator (keyboard + mouse controls) stays on in the scene,
// so anyone can test on a laptop without a headset.
// It turns itself off when it would get in the way:
// - in the build that runs on the headset
// - in the editor when a real headset is connected (Quest Link)
// Nothing to tick or untick before building.
public static class SimulatorAutoOff
{
    const string SimulatorName = "XR Device Simulator";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void CheckSimulator()
    {
        bool realHeadset = !Application.isEditor || XRSettings.isDeviceActive;
        if (!realHeadset) return;

        GameObject simulator = GameObject.Find(SimulatorName);
        if (simulator != null)
        {
            simulator.SetActive(false);
            Debug.Log("XR Device Simulator turned off (a real headset is used).");
        }
    }
}
