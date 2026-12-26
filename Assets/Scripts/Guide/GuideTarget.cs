using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Put this on an object the player has to touch at some step of the game.
// "Step Id" tells the NextStepGuide when this object is the next thing to do:
//   sign, phone, notebook, paper, vase, flap, ribbon, bell, camera
// When it is the next step, a golden outline pulses around the object (its real shape),
// with a very faint glow behind it. Everything is made in code: no prefab, no material to set up.
// The outline shader is Assets/Resources/GuideOutline.shader.
public class GuideTarget : MonoBehaviour
{
    public static readonly List<GuideTarget> All = new List<GuideTarget>();

    [Tooltip("sign, phone, notebook, paper, vase, flap, ribbon, bell, camera, scrap or trash")]
    public string stepId = "";
    [Tooltip("Optional: the object that glows, if it is not this one (the paper roll, for its invisible handle)")]
    public Transform glowOn;
    [Tooltip("On = this target lights itself (scraps, trash bin); the step guide does not control it")]
    public bool standalone = false;

    [Header("Look (optional)")]
    [Tooltip("Color of the bright inner edge")]
    public Color glowInner = new Color(1f, 0.97f, 0.78f);
    [Tooltip("Color in the middle of the glow")]
    public Color glowMid = new Color(1f, 0.80f, 0.38f);
    [Tooltip("Color of the outer, fading part of the glow")]
    public Color glowOuter = new Color(1f, 0.62f, 0.30f);
    [Tooltip("Thickness of the inner edge in meters, at about 1 m from the player. The whole glow is several times wider")]
    public float glowWidth = 0.006f;
    [Range(0f, 0.5f), Tooltip("Soft light behind the object. 0 = none")]
    public float backGlow = 0.12f;
    [Tooltip("Glow size. 0 = taken from the object")]
    public float haloSize = 0f;
    public float pulseSpeed = 0.45f;    // pulses per second

    bool lit;
    float boost;      // 0..1, grows when the player waits too long
    float strength = 1f;   // 1 = main step, less = a second hint at the same time
    float fade;       // 0..1, soft in / out

    readonly Dictionary<Renderer, GameObject> outlines = new Dictionary<Renderer, GameObject>();
    readonly HashSet<Renderer> wanted = new HashSet<Renderer>();
    readonly List<Renderer> toRemove = new List<Renderer>();
    Material outlineMaterial;
    bool outlineSupported = true;

    Transform glow;
    Material glowMaterial;
    Bounds bounds;
    bool hasBounds;
    float nextRefresh;

    static Texture2D glowTexture;
    static Shader outlineShader;
    static Camera cam;
    static readonly Dictionary<Mesh, Mesh> outlineMeshes = new Dictionary<Mesh, Mesh>();
    static bool warnedNoShader;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        All.Clear();
        glowTexture = null;
        outlineShader = null;
        cam = null;
        outlineMeshes.Clear();
        warnedNoShader = false;
    }

    void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
    }

    void OnDisable()
    {
        All.Remove(this);
        lit = false;
        fade = 0f;
        DestroyOutlines();
        if (glow != null) glow.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        DestroyOutlines();
        if (glow != null) Destroy(glow.gameObject);
        if (glowMaterial != null) Destroy(glowMaterial);
        if (outlineMaterial != null) Destroy(outlineMaterial);
    }

    // ---------- used by NextStepGuide ----------

    public bool IsLit { get { return lit; } }
    public Vector3 Center { get { return hasBounds ? bounds.center : (glowOn != null ? glowOn : transform).position; } }

    public void SetGuide(bool on, float boostAmount, float strengthAmount)
    {
        lit = on;
        boost = on ? Mathf.Clamp01(boostAmount) : 0f;
        strength = Mathf.Clamp01(strengthAmount);
    }

    // Is this object really the next thing to do right now?
    public bool IsRelevant(OrderData order)
    {
        // a flap that is already folded (or can't fold yet) does not need a hint
        PaperFlap flap = GetComponent<PaperFlap>();
        if (flap != null && (flap.isFolded || !flap.canFold)) return false;

        return true;
    }

    // A flower waits in its vase while it is still frozen (FlowerRest unfreezes it at the first grab).
    public static bool IsWaitingInVase(FlowerItem flower)
    {
        Rigidbody body = flower.GetComponent<Rigidbody>();
        return body != null && body.constraints == RigidbodyConstraints.FreezeAll;
    }

    // Same rule as the order scoring: "Name/Color" or just "Name".
    static bool OrderWants(OrderData order, FlowerItem flower)
    {
        if (order.goodFlowers == null) return false;

        for (int i = 0; i < order.goodFlowers.Length; i++)
        {
            string wantedFlower = order.goodFlowers[i];
            if (string.IsNullOrEmpty(wantedFlower)) continue;

            string wantedName = wantedFlower;
            string wantedColor = "";
            int slash = wantedFlower.IndexOf('/');
            if (slash >= 0)
            {
                wantedName = wantedFlower.Substring(0, slash);
                wantedColor = wantedFlower.Substring(slash + 1);
            }

            bool sameName = Same(flower.flowerName, wantedName);
            bool sameColor = wantedColor == "" || Same(flower.colorName, wantedColor);
            if (sameName && sameColor) return true;
        }
        return false;
    }

    static bool Same(string a, string b)
    {
        return (a ?? "").Trim().ToLower() == (b ?? "").Trim().ToLower();
    }

    // ---------- drawing ----------

    void LateUpdate()
    {
        fade = Mathf.MoveTowards(fade, lit ? 1f : 0f, Time.deltaTime * 3f);

        if (fade <= 0f)
        {
            if (outlines.Count > 0) DestroyOutlines();
            if (glow != null && glow.gameObject.activeSelf) glow.gameObject.SetActive(false);
            return;
        }

        if (cam == null) cam = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
        if (cam == null) return;

        if (Time.time >= nextRefresh)
        {
            RefreshOutlines();
            nextRefresh = Time.time + 0.25f;
        }

        Vector3 center = hasBounds ? bounds.center : transform.position;
        float distance = Vector3.Distance(cam.transform.position, center);

        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed * 2f * Mathf.PI);   // 0..1
        float power = Mathf.Lerp(0.55f, 1f, strength);

        // vases are big and there are many of them: a calmer glow, so they don't overwhelm the player
        float bigness = 0f;
        if (stepId == "vase")
        {
            float biggest = hasBounds ? Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z)) : 0f;
            bigness = Mathf.InverseLerp(0.08f, 0.3f, biggest);   // 0 = small, 1 = big
        }

        // per-step strength:
        //  - the shop sign has writing on it: a soft light only around the board, nothing over the letters
        //  - the wrapping paper and flaps are big flat surfaces, so they glow softer
        float gain = 1f;
        bool isSign = stepId == "sign";
        if (isSign) gain = 0.8f;
        else if (stepId == "paper" || stepId == "flap" || stepId == "ribbon") gain = 0.85f;
        else if (stepId == "scrap" || stepId == "trash") gain = 0.6f;

        // the outline
        if (outlineMaterial != null)
        {
            float width = glowWidth * Mathf.Clamp(distance, 0.7f, 3f);
            width *= 0.7f * (0.95f + 0.1f * pulse) * (1f + Mathf.Lerp(0.3f, 0.1f, bigness) * boost) * power * Mathf.Lerp(1f, 0.6f, bigness) * gain;

            Color color = glowInner;
            color.a = fade * power;
            outlineMaterial.SetColor("_Color", color);
            outlineMaterial.SetColor("_ColorMid", glowMid);
            outlineMaterial.SetColor("_ColorOuter", glowOuter);
            outlineMaterial.SetFloat("_Width", width);
            outlineMaterial.SetFloat("_RimStrength", isSign ? 0f : 0.45f);
            outlineMaterial.SetFloat("_Intensity", (1f + Mathf.Lerp(0.4f, 0.15f, bigness) * boost) * Mathf.Lerp(0.8f, 1f, pulse) * Mathf.Lerp(1f, 0.5f, bigness) * gain);
        }

        // the faint glow behind (it is the only hint if the outline shader is not available)
        float glowStrength = outlineSupported ? backGlow : Mathf.Max(backGlow, 0.25f);
        if (outlineSupported) glowStrength = 0f;   // the thin aura is enough, and nothing covers the object
        if (glowStrength > 0f) DrawGlow(center, distance, glowStrength * Mathf.Lerp(1f, 0.08f, bigness) * gain, pulse, power);
        else if (glow != null && glow.gameObject.activeSelf) glow.gameObject.SetActive(false);
    }

    void RefreshOutlines()
    {
        // which renderers get an outline
        wanted.Clear();
        hasBounds = false;

        Renderer[] all = (glowOn != null ? glowOn : transform).GetComponentsInChildren<Renderer>(false);
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (!IsOutlineable(r)) continue;

            wanted.Add(r);
            if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
            else bounds.Encapsulate(r.bounds);
        }

        if (!EnsureOutlineMaterial()) return;

        // outlines of renderers that are gone (a flower that was taken) or no longer wanted
        toRemove.Clear();
        foreach (KeyValuePair<Renderer, GameObject> pair in outlines)
        {
            if (pair.Key == null || !wanted.Contains(pair.Key)) toRemove.Add(pair.Key);
        }
        for (int i = 0; i < toRemove.Count; i++)
        {
            GameObject old;
            if (outlines.TryGetValue(toRemove[i], out old) && old != null) Destroy(old);
            outlines.Remove(toRemove[i]);
        }

        // new ones
        foreach (Renderer r in wanted)
        {
            if (outlines.ContainsKey(r)) continue;
            GameObject outline = CreateOutline((MeshRenderer)r);
            if (outline != null) outlines.Add(r, outline);
        }
    }

    bool IsOutlineable(Renderer r)
    {
        MeshRenderer meshRenderer = r as MeshRenderer;
        if (meshRenderer == null || !meshRenderer.enabled) return false;
        if (r.gameObject.name.StartsWith("GuideOutline")) return false;
        if (r.GetComponent<TMP_Text>() != null) return false;   // text is not outlined

        MeshFilter filter = r.GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null) return false;

        // the sign: only the board, not the string
        if (stepId == "sign" && r.name == "String") return false;

        // vases: only the vase itself is outlined, never the flowers inside it
        if (stepId == "vase" && r.GetComponentInParent<FlowerItem>() != null) return false;
        return true;
    }

    bool EnsureOutlineMaterial()
    {
        if (outlineMaterial != null) return true;

        if (outlineShader == null) outlineShader = Resources.Load<Shader>("GuideOutline");
        if (outlineShader == null || !outlineShader.isSupported)
        {
            if (!warnedNoShader)
            {
                warnedNoShader = true;
                Debug.LogWarning("[Guide] Outline shader not found or not supported (Assets/Resources/GuideOutline.shader). Using the glow only.");
            }
            outlineSupported = false;
            return false;
        }

        outlineMaterial = new Material(outlineShader);
        outlineSupported = true;
        return true;
    }

    GameObject CreateOutline(MeshRenderer source)
    {
        Mesh sourceMesh = source.GetComponent<MeshFilter>().sharedMesh;

        GameObject go = new GameObject("GuideOutline");
        go.layer = source.gameObject.layer;
        go.transform.SetParent(source.transform, false);

        MeshFilter filter = go.AddComponent<MeshFilter>();
        filter.sharedMesh = GetOutlineMesh(sourceMesh);

        MeshRenderer meshRenderer = go.AddComponent<MeshRenderer>();
        Material[] materials = new Material[Mathf.Max(1, sourceMesh.subMeshCount)];
        for (int i = 0; i < materials.Length; i++) materials[i] = outlineMaterial;
        meshRenderer.sharedMaterials = materials;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        meshRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        meshRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        meshRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        return go;
    }

    // A copy of the mesh with "smooth" normals (the same at every vertex in the same place),
    // so the outline has no gaps at the hard edges of boxes. A mesh that can't be read stays as it is.
    static Mesh GetOutlineMesh(Mesh source)
    {
        Mesh cached;
        if (outlineMeshes.TryGetValue(source, out cached)) return cached;

        Mesh result = source;
        if (source.isReadable)
        {
            Vector3[] vertices = source.vertices;
            Vector3[] normals = source.normals;
            if (vertices.Length > 0 && normals.Length == vertices.Length)
            {
                Dictionary<Vector3Int, Vector3> sums = new Dictionary<Vector3Int, Vector3>();
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3Int key = Key(vertices[i]);
                    Vector3 sum;
                    sums[key] = sums.TryGetValue(key, out sum) ? sum + normals[i] : normals[i];
                }

                Vector3[] smooth = new Vector3[vertices.Length];
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 sum = sums[Key(vertices[i])];
                    smooth[i] = sum.sqrMagnitude > 0.0001f ? sum.normalized : normals[i];
                }

                result = Instantiate(source);
                result.name = source.name + "_Outline";
                result.normals = smooth;
            }
        }

        outlineMeshes[source] = result;
        return result;
    }

    static Vector3Int Key(Vector3 v)
    {
        return new Vector3Int(Mathf.RoundToInt(v.x * 10000f), Mathf.RoundToInt(v.y * 10000f), Mathf.RoundToInt(v.z * 10000f));
    }

    void DestroyOutlines()
    {
        foreach (KeyValuePair<Renderer, GameObject> pair in outlines)
        {
            if (pair.Value != null) Destroy(pair.Value);
        }
        outlines.Clear();
    }

    // ---------- the faint glow ----------

    void DrawGlow(Vector3 center, float distance, float amount, float pulse, float power)
    {
        if (glow == null && !CreateGlow()) return;
        if (!glow.gameObject.activeSelf) glow.gameObject.SetActive(true);

        float size = haloSize;
        if (size <= 0f)
        {
            float biggest = hasBounds ? Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z)) : 0.1f;
            size = Mathf.Clamp(biggest * 1.5f + 0.06f, 0.15f, 0.8f);
        }

        float alpha = Mathf.Min(0.85f, amount * (1f + 2f * boost)) * (0.6f + 0.4f * pulse) * fade * power;
        Vector3 toCamera = (cam.transform.position - center).normalized;
        glow.position = center + toCamera * size * 0.25f;
        glow.rotation = cam.transform.rotation;
        glow.localScale = Vector3.one * size * (1f + 0.06f * pulse);

        Color color = glowMid;
        color.a = alpha;
        glowMaterial.color = color;
    }

    bool CreateGlow()
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("UI/Default");
        if (shader == null) return false;

        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "GuideGlow_" + name;
        Collider collider = quad.GetComponent<Collider>();
        if (collider != null) Destroy(collider);

        glowMaterial = new Material(shader);
        glowMaterial.mainTexture = GetGlowTexture();

        MeshRenderer meshRenderer = quad.GetComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = glowMaterial;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;

        glow = quad.transform;
        return true;
    }

    // Soft round glow: opaque in the middle, fading to nothing at the edge.
    static Texture2D GetGlowTexture()
    {
        if (glowTexture != null) return glowTexture;

        const int n = 64;
        glowTexture = new Texture2D(n, n, TextureFormat.RGBA32, false);
        glowTexture.wrapMode = TextureWrapMode.Clamp;
        glowTexture.filterMode = FilterMode.Bilinear;

        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f;
                float dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Pow(Mathf.Clamp01(1f - r), 1.6f);
                glowTexture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        glowTexture.Apply();
        return glowTexture;
    }
}
