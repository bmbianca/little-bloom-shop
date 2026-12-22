using UnityEngine;

// The warm light bulbs around the photos. The two groups of bulbs glow softly in turns.
public class FairyLights : MonoBehaviour
{
    public Renderer bulbsA;
    public Renderer bulbsB;
    public Renderer glowA;
    public Renderer glowB;
    public Light roomLight;            // one soft light for all the bulbs

    [ColorUsage(false, true)] public Color bulbColor = new Color(1.6f, 1.0f, 0.45f);
    public Color glowColor = new Color(1f, 0.62f, 0.25f, 0.35f);
    public float speed = 0.9f;
    [Range(0f, 1f)] public float twinkle = 0.35f;

    static readonly int Emission = Shader.PropertyToID("_EmissionColor");
    static readonly int Tint = Shader.PropertyToID("_TintColor");
    MaterialPropertyBlock block;
    float lightIntensity;

    void Awake()
    {
        block = new MaterialPropertyBlock();
        if (roomLight != null) lightIntensity = roomLight.intensity;
    }

    void Update()
    {
        float wave = Mathf.Sin(Time.time * speed * Mathf.PI);
        float a = 1f - twinkle * (0.5f + 0.5f * wave);
        float b = 1f - twinkle * (0.5f - 0.5f * wave);
        SetGroup(bulbsA, glowA, a);
        SetGroup(bulbsB, glowB, b);
        if (roomLight != null) roomLight.intensity = lightIntensity * (0.97f + 0.03f * wave);
    }

    void SetGroup(Renderer bulbs, Renderer glow, float strength)
    {
        block.Clear();
        block.SetColor(Emission, bulbColor * strength);
        bulbs.SetPropertyBlock(block);

        block.Clear();
        block.SetColor(Tint, new Color(glowColor.r, glowColor.g, glowColor.b, glowColor.a * strength));
        glow.SetPropertyBlock(block);
    }
}
