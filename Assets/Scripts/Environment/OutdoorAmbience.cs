using System;
using UnityEngine;

// The mood of the street seen through the windows, and of the light in the shop.
// It follows the sun of the DayCycle: morning -> noon -> afternoon -> sunset -> night.
// The colors go to the "LittleBloom/Outdoor ..." shaders; in the shop only the ambient light changes.
[ExecuteAlways]
public class OutdoorAmbience : MonoBehaviour
{
    [Serializable]
    public class Mood
    {
        // every color has its own brightness (Power)
        public Color skyTop;       public float skyTopPower = 1f;
        public Color skyHorizon;   public float skyHorizonPower = 1f;
        public Color sun;          public float sunPower = 1f;
        public Color skyLight;     public float skyLightPower = 1f;
        public Color groundLight;  public float groundLightPower = 1f;
        public Color haze;         public float hazePower = 1f;
        [Tooltip("Ambient light in the shop, compared to noon")]
        public Color shopLight;    public float shopLightPower = 1f;
        public float hazeAmount;
        [Tooltip("Street lamps and lit windows, 0 = off")]
        public float lamps;
    }

    [Tooltip("Auto-found if empty")]
    public DayCycle dayCycle;
    [Tooltip("Direction to the moon (the same as in the sky material)")]
    public Vector3 moonDirection = new Vector3(0.33f, 0.40f, 0.86f);

    [Header("Preview in the editor (not used in Play)")]
    [Range(0f, 1f)] public float previewTime = 0.33f;   // 0 = morning, 1 = sunset
    [Range(0f, 1f)] public float previewNight = 0f;

    [Header("Moods")]
    public Mood morning = new Mood
    {
        skyTop = new Color(0.47f, 0.68f, 0.9f), skyTopPower = 1f,
        skyHorizon = new Color(1f, 0.87f, 0.74f), skyHorizonPower = 1f,
        sun = new Color(1f, 0.84f, 0.62f), sunPower = 1.1f,
        skyLight = new Color(0.78f, 0.78f, 0.86f), skyLightPower = 0.8f,
        groundLight = new Color(0.8f, 0.66f, 0.54f), groundLightPower = 0.65f,
        haze = new Color(0.98f, 0.87f, 0.78f), hazePower = 0.85f,
        shopLight = new Color(1f, 0.93f, 0.84f), shopLightPower = 0.9f,
        hazeAmount = 0.008f, lamps = 0.32f
    };
    public Mood noon = new Mood
    {
        skyTop = new Color(0.34f, 0.6f, 0.9f), skyTopPower = 1f,
        skyHorizon = new Color(0.86f, 0.92f, 0.96f), skyHorizonPower = 1f,
        sun = new Color(1f, 0.94f, 0.82f), sunPower = 1.1f,
        skyLight = new Color(0.9f, 0.9f, 0.94f), skyLightPower = 0.95f,
        groundLight = new Color(0.88f, 0.76f, 0.62f), groundLightPower = 0.85f,
        haze = new Color(0.9f, 0.9f, 0.9f), hazePower = 0.9f,
        shopLight = new Color(1f, 1f, 1f), shopLightPower = 1f,
        hazeAmount = 0.005f, lamps = 0.15f
    };
    public Mood afternoon = new Mood
    {
        skyTop = new Color(0.42f, 0.62f, 0.86f), skyTopPower = 1f,
        skyHorizon = new Color(1f, 0.88f, 0.7f), skyHorizonPower = 1f,
        sun = new Color(1f, 0.82f, 0.54f), sunPower = 1.15f,
        skyLight = new Color(0.94f, 0.84f, 0.78f), skyLightPower = 0.95f,
        groundLight = new Color(0.94f, 0.74f, 0.52f), groundLightPower = 0.9f,
        haze = new Color(0.98f, 0.86f, 0.7f), hazePower = 0.85f,
        shopLight = new Color(1f, 0.93f, 0.82f), shopLightPower = 0.95f,
        hazeAmount = 0.006f, lamps = 0.35f
    };
    public Mood sunset = new Mood
    {
        skyTop = new Color(0.46f, 0.4f, 0.64f), skyTopPower = 1f,
        skyHorizon = new Color(1f, 0.62f, 0.38f), skyHorizonPower = 1.1f,
        sun = new Color(1f, 0.56f, 0.3f), sunPower = 0.9f,
        skyLight = new Color(0.8f, 0.62f, 0.66f), skyLightPower = 0.65f,
        groundLight = new Color(0.78f, 0.5f, 0.38f), groundLightPower = 0.5f,
        haze = new Color(0.96f, 0.6f, 0.44f), hazePower = 0.6f,
        shopLight = new Color(1f, 0.8f, 0.66f), shopLightPower = 0.7f,
        hazeAmount = 0.009f, lamps = 0.85f
    };
    public Mood night = new Mood
    {
        skyTop = new Color(0.05f, 0.08f, 0.2f), skyTopPower = 1f,
        skyHorizon = new Color(0.16f, 0.21f, 0.38f), skyHorizonPower = 1f,
        sun = new Color(0.5f, 0.6f, 0.9f), sunPower = 0.12f,
        skyLight = new Color(0.32f, 0.4f, 0.64f), skyLightPower = 0.5f,
        groundLight = new Color(0.26f, 0.26f, 0.36f), groundLightPower = 0.3f,
        haze = new Color(0.14f, 0.18f, 0.32f), hazePower = 1f,
        shopLight = new Color(0.88f, 0.74f, 0.64f), shopLightPower = 0.45f,
        hazeAmount = 0.01f, lamps = 1.35f
    };

    static readonly int SunDirId = Shader.PropertyToID("_OutdoorSunDir");
    static readonly int SunColorId = Shader.PropertyToID("_OutdoorSunColor");
    static readonly int LightId = Shader.PropertyToID("_OutdoorLight");
    static readonly int BounceId = Shader.PropertyToID("_OutdoorBounce");
    static readonly int SkyTopId = Shader.PropertyToID("_OutdoorSkyTop");
    static readonly int SkyHorizonId = Shader.PropertyToID("_OutdoorSkyHorizon");
    static readonly int FogId = Shader.PropertyToID("_OutdoorFog");
    static readonly int GlowId = Shader.PropertyToID("_OutdoorGlow");
    static readonly int NightId = Shader.PropertyToID("_OutdoorNight");

    UnityEngine.Rendering.SphericalHarmonicsL2 noonAmbient;   // the ambient light the scene was made with
    float noonReflections;
    float shownTime = -1f;
    float shownNight = -1f;

    void OnEnable()
    {
        shownTime = -1f;
        if (Application.isPlaying)
        {
            if (dayCycle == null) dayCycle = FindFirstObjectByType<DayCycle>();
            noonAmbient = RenderSettings.ambientProbe;
            noonReflections = RenderSettings.reflectionIntensity;
        }
        else
        {
            Show(previewTime, previewNight);
        }
    }

    void OnValidate()
    {
        if (!Application.isPlaying && isActiveAndEnabled) Show(previewTime, previewNight);
    }

    // after the DayCycle moved the sun
    void LateUpdate()
    {
        if (!Application.isPlaying || dayCycle == null || dayCycle.sun == null) return;

        float time = Mathf.InverseLerp(dayCycle.morningAngle, dayCycle.sunsetAngle, SunAngle(dayCycle.sun.transform));
        float night = Mathf.InverseLerp(dayCycle.dayIntensity, dayCycle.nightIntensity, dayCycle.sun.intensity);
        if (Mathf.Approximately(time, shownTime) && Mathf.Approximately(night, shownNight)) return;
        Show(time, night);
    }

    // degrees since sunrise: 90 = the sun is above, over 90 = it goes down
    static float SunAngle(Transform sun)
    {
        Vector3 ahead = Vector3.Cross(sun.right, Vector3.up);
        return Mathf.Atan2(-sun.forward.y, Vector3.Dot(sun.forward, ahead)) * Mathf.Rad2Deg;
    }

    void Show(float time, float night)
    {
        shownTime = time;
        shownNight = night;

        Mood from, to;
        float k = time * 3f;
        if (k < 1f) { from = morning; to = noon; }
        else if (k < 2f) { from = noon; to = afternoon; k -= 1f; }
        else { from = afternoon; to = sunset; k -= 2f; }

        Vector3 sunDirection = SunDirection(time);
        Shader.SetGlobalVector(SunDirId, Vector3.Slerp(sunDirection, -moonDirection.normalized, night).normalized);
        Shader.SetGlobalVector(SunColorId, Mix(from.sun, from.sunPower, to.sun, to.sunPower, this.night.sun, this.night.sunPower, k, night));
        Shader.SetGlobalVector(LightId, Mix(from.skyLight, from.skyLightPower, to.skyLight, to.skyLightPower, this.night.skyLight, this.night.skyLightPower, k, night));
        Shader.SetGlobalVector(BounceId, Mix(from.groundLight, from.groundLightPower, to.groundLight, to.groundLightPower, this.night.groundLight, this.night.groundLightPower, k, night));
        Shader.SetGlobalVector(SkyTopId, Mix(from.skyTop, from.skyTopPower, to.skyTop, to.skyTopPower, this.night.skyTop, this.night.skyTopPower, k, night));
        Shader.SetGlobalVector(SkyHorizonId, Mix(from.skyHorizon, from.skyHorizonPower, to.skyHorizon, to.skyHorizonPower, this.night.skyHorizon, this.night.skyHorizonPower, k, night));

        Vector4 fog = Mix(from.haze, from.hazePower, to.haze, to.hazePower, this.night.haze, this.night.hazePower, k, night);
        fog.w = Mathf.Lerp(Mathf.Lerp(from.hazeAmount, to.hazeAmount, k), this.night.hazeAmount, night);
        Shader.SetGlobalVector(FogId, fog);
        Shader.SetGlobalFloat(GlowId, Mathf.Lerp(Mathf.Lerp(from.lamps, to.lamps, k), this.night.lamps, night));
        Shader.SetGlobalFloat(NightId, night);

        if (Application.isPlaying)
        {
            LightShop(Mix(from.shopLight, from.shopLightPower, to.shopLight, to.shopLightPower, this.night.shopLight, this.night.shopLightPower, k, night));
        }
    }

    Vector3 SunDirection(float time)
    {
        if (Application.isPlaying) return dayCycle.sun.transform.forward;
        return Quaternion.Euler(Mathf.Lerp(15f, 165f, time), -30f, 0f) * Vector3.forward;
    }

    // the ambient light and the reflections in the shop, tinted by the hour
    void LightShop(Vector4 tint)
    {
        UnityEngine.Rendering.SphericalHarmonicsL2 ambient = noonAmbient;
        for (int i = 0; i < 9; i++)
        {
            ambient[0, i] *= tint.x;
            ambient[1, i] *= tint.y;
            ambient[2, i] *= tint.z;
        }
        RenderSettings.ambientProbe = ambient;
        RenderSettings.reflectionIntensity = noonReflections * Mathf.Clamp01(tint.y);
    }

    // the color between two moods of the day, then towards the night (linear, as the shaders need it)
    static Vector4 Mix(Color a, float aPower, Color b, float bPower, Color n, float nPower, float k, float night)
    {
        Color day = Color.Lerp(a, b, k).linear * Mathf.Lerp(aPower, bPower, k);
        return Color.Lerp(day, n.linear * nPower, night);
    }
}
