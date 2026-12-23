using UnityEngine;

// Makes a voice louder than volume 1 (the most an AudioSource can do).
// The loud parts are rounded, so the voice does not crackle.
// It works on the AudioSource from the same object.
[RequireComponent(typeof(AudioSource))]
public class VoiceBoost : MonoBehaviour
{
    [Range(1f, 6f)] public float boost = 2.5f;

    const float Knee = 0.6f;   // under this nothing is rounded

    public static void AddTo(AudioSource source, float boost)
    {
        source.gameObject.AddComponent<VoiceBoost>().boost = boost;
    }

    // runs on the audio thread
    void OnAudioFilterRead(float[] data, int channels)
    {
        for (int i = 0; i < data.Length; i++)
        {
            float x = data[i] * boost;
            float size = Mathf.Abs(x);
            if (size > Knee) x = Mathf.Sign(x) * (Knee + (1f - Knee) * (float)System.Math.Tanh((size - Knee) / (1f - Knee)));
            data[i] = x;
        }
    }
}
