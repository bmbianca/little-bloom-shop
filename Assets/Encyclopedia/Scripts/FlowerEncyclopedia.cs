using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The Flower Encyclopedia book.
// Touch the right half of the book for the next page and the left half for the previous one
// (the halves are TouchButtons wired to NextPage / PreviousPage).
// The first touch opens the cover; going back from the first spread closes it again.
//
// Every entry is one page. Flower pages show their locked picture until that flower
// is in the shop (an active FlowerItem with the same name / color), like EncyclopediaPage.
// Spread 0 = inside of the cover on the left, entries[0] on the right.
// Spread s = entries[2s - 1] on the left, entries[2s] on the right.
public class FlowerEncyclopedia : MonoBehaviour
{
    [System.Serializable]
    public class Entry
    {
        [Tooltip("Leave empty for pages that are always visible (intro, notes...)")]
        public string flowerName;
        [Tooltip("Leave empty to unlock the page with any color of the flower")]
        public string colorName;
        public Texture2D page;
        [Tooltip("Shown while the flower is not discovered. Empty = Default Locked Page")]
        public Texture2D lockedPage;
    }

    [Header("Pages")]
    public List<Entry> entries = new List<Entry>();
    public Texture2D insideCover;
    public Texture2D blankPage;
    public Texture2D defaultLockedPage;
    [Tooltip("Shows every page as discovered (for testing the pages)")]
    public bool unlockEverything = false;

    [Header("Book parts")]
    public Renderer leftPage;
    public Renderer rightPage;
    [Tooltip("Two materials: element 0 = front (right side), element 1 = back (left side)")]
    public MeshRenderer turningPage;
    [Tooltip("Hinge of the front cover, rotates around its local Z axis (the spine)")]
    public Transform coverHinge;
    [Tooltip("Hinge of the spine at the bottom edge of the back cover, turns half as much as the cover")]
    public Transform spineHinge;

    [Header("Page size (meters)")]
    public float pageWidth = 0.15f;
    public float pageHeight = 0.212f;
    [Tooltip("How far the turning page floats above the pages under it")]
    public float pageLift = 0.0012f;

    [Header("Animation")]
    public float turnDuration = 0.85f;
    public float coverDuration = 1.0f;
    [Tooltip("How much the near corner of the page goes ahead of the far corner")]
    [Range(0f, 0.4f)] public float cornerLead = 0.2f;
    [Tooltip("Bigger = the page bends more near its free edge")]
    [Range(1f, 4f)] public float curl = 2.2f;
    [Tooltip("Turns waiting in line play faster, so quick taps flip through the book")]
    public float queuedSpeedUp = 1.8f;
    public bool startClosed = true;
    public bool canClose = true;

    [Header("Sound")]
    public AudioSource audioSource;
    public AudioClip[] pageSounds;
    public AudioClip coverOpenSound;
    public AudioClip coverCloseSound;
    [Range(0f, 0.3f)] public float pitchVariation = 0.08f;

    public int Spread { get { return spread; } }
    public bool IsOpen { get { return isOpen; } }
    public int LastSpread { get { return entries.Count / 2; } }
    // true while a page or the cover is moving
    public bool IsBusy { get { return busy; } }

    // the entries on the open pages (null for the inside of the cover or an empty page)
    public Entry LeftEntry { get { return spread > 0 ? EntryAt(2 * spread - 1) : null; } }
    public Entry RightEntry { get { return EntryAt(2 * spread); } }

    public Entry EntryAt(int index)
    {
        if (index < 0 || index >= entries.Count) return null;
        return entries[index];
    }

    // true while the real picture of the entry is on that page (not its locked picture)
    public bool IsShowing(Renderer page, Entry entry)
    {
        if (page == null || entry == null || entry.page == null) return false;
        page.GetPropertyBlock(block);
        return block.GetTexture(MainTex) == entry.page;
    }

    const int Columns = 28;
    const int Rows = 8;
    static readonly int MainTex = Shader.PropertyToID("_MainTex");

    int spread;
    bool isOpen;
    bool busy;
    readonly Queue<int> queue = new Queue<int>();
    readonly HashSet<string> unlocked = new HashSet<string>();
    MaterialPropertyBlock block;

    Mesh curlMesh;
    Vector3[] vertices;
    float[] angles = new float[Columns + 1];

    void Awake()
    {
        block = new MaterialPropertyBlock();
        BuildCurlMesh();
        turningPage.enabled = false;
    }

    void Start()
    {
        isOpen = !startClosed;
        SetCoverAngle(isOpen ? 180f : 0f);
        Refresh();
    }

    void OnDestroy()
    {
        if (curlMesh != null) Destroy(curlMesh);
    }

    // ================= public =================

    public void NextPage()
    {
        Request(1);
    }

    public void PreviousPage()
    {
        Request(-1);
    }

    public void Open()
    {
        if (!isOpen) Request(1);
    }

    public void Close()
    {
        if (!isOpen) return;
        queue.Clear();
        GoTo(0);
        if (canClose) Request(-1);
    }

    // jumps to a spread without animation (0 .. LastSpread)
    public void GoTo(int newSpread)
    {
        spread = Mathf.Clamp(newSpread, 0, LastSpread);
        Refresh();
    }

    // re-checks which flowers are discovered and redraws the open pages
    public void Refresh()
    {
        RefreshUnlocked();
        SetTexture(leftPage, -1, LeftOf(spread));
        SetTexture(rightPage, -1, RightOf(spread));
    }

    // ================= turning =================

    void Request(int direction)
    {
        if (queue.Count >= 3) return;
        queue.Enqueue(direction);
        if (!busy) StartCoroutine(PlayQueue());
    }

    IEnumerator PlayQueue()
    {
        busy = true;
        RefreshUnlocked();
        while (queue.Count > 0)
        {
            int direction = queue.Dequeue();
            if (!isOpen)
            {
                if (direction > 0) yield return MoveCover(true);
                continue;
            }
            if (direction < 0 && spread == 0)
            {
                if (canClose) yield return MoveCover(false);
                continue;
            }
            if (direction > 0 && spread >= LastSpread) continue;

            yield return TurnPage(direction);
        }
        busy = false;
    }

    IEnumerator TurnPage(int direction)
    {
        int from = spread;
        int to = spread + direction;

        // the turning sheet: front = right page of the lower spread, back = left page of the higher one
        int low = Mathf.Min(from, to);
        SetTexture(turningPage, 0, RightOf(low));
        SetTexture(turningPage, 1, LeftOf(low + 1));

        // the page under the lifted sheet shows the new spread right away
        if (direction > 0) SetTexture(rightPage, -1, RightOf(to));
        else SetTexture(leftPage, -1, LeftOf(to));

        Bend(0f, direction);
        turningPage.enabled = true;
        PlayPageSound();

        float duration = turnDuration / (queue.Count > 0 ? queuedSpeedUp : 1f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.05f, duration))
        {
            Bend(t, direction);
            yield return null;
        }
        Bend(1f, direction);

        if (direction > 0) SetTexture(leftPage, -1, LeftOf(to));
        else SetTexture(rightPage, -1, RightOf(to));
        turningPage.enabled = false;
        spread = to;
    }

    IEnumerator MoveCover(bool open)
    {
        if (open)
        {
            spread = 0;
            Refresh();
        }
        Play(open ? coverOpenSound : coverCloseSound, 1f);

        float start = open ? 0f : 180f;
        float end = open ? 180f : 0f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.05f, coverDuration))
        {
            SetCoverAngle(Mathf.Lerp(start, end, EaseInOut(t)));
            yield return null;
        }
        SetCoverAngle(end);
        isOpen = open;
    }

    // 0 = closed, 180 = open. The spine folds down under the book while the cover opens.
    void SetCoverAngle(float angle)
    {
        if (coverHinge != null) coverHinge.localRotation = Quaternion.Euler(0f, 0f, angle);
        if (spineHinge != null) spineHinge.localRotation = Quaternion.Euler(0f, 0f, angle * 0.5f);
    }

    // Shapes the sheet for turn progress t (0..1).
    // Each row of the sheet is a curve that starts at the spine: the free edge lifts first
    // and the part near the spine follows, so the paper bends while it turns.
    void Bend(float t, int direction)
    {
        float step = pageWidth / Columns;
        int perSide = (Columns + 1) * (Rows + 1);

        for (int j = 0; j <= Rows; j++)
        {
            float v = (float)j / Rows;
            float lead = cornerLead * (1f - v) * Mathf.Sin(Mathf.PI * t);   // near corner (v = 0) goes first

            float tip = Smooth(Mathf.Clamp01(t * 1.3f + lead));
            float root = Smooth(Mathf.Clamp01((t - 0.25f) / 0.75f + lead * 0.5f));

            for (int i = 0; i <= Columns; i++)
            {
                float a = Mathf.PI * Mathf.Lerp(root, tip, Mathf.Pow((float)i / Columns, curl));
                angles[i] = direction > 0 ? a : Mathf.PI - a;
            }

            float z = (v - 0.5f) * pageHeight;
            float x = 0f, y = pageLift;
            vertices[j * (Columns + 1)] = new Vector3(x, y, z);
            for (int i = 1; i <= Columns; i++)
            {
                float a = (angles[i - 1] + angles[i]) * 0.5f;
                x += Mathf.Cos(a) * step;
                y += Mathf.Sin(a) * step;
                vertices[j * (Columns + 1) + i] = new Vector3(x, y, z);
            }
        }

        System.Array.Copy(vertices, 0, vertices, perSide, perSide);
        curlMesh.vertices = vertices;
        curlMesh.RecalculateNormals();
        curlMesh.RecalculateBounds();
    }

    void BuildCurlMesh()
    {
        int perSide = (Columns + 1) * (Rows + 1);
        vertices = new Vector3[perSide * 2];
        Vector2[] uv = new Vector2[perSide * 2];
        for (int j = 0; j <= Rows; j++)
        {
            for (int i = 0; i <= Columns; i++)
            {
                int index = j * (Columns + 1) + i;
                float u = (float)i / Columns;
                float v = (float)j / Rows;
                uv[index] = new Vector2(u, v);                  // front: the spine is the left edge of the picture
                uv[index + perSide] = new Vector2(1f - u, v);   // back: the spine is the right edge of the picture
            }
        }

        int[] front = new int[Columns * Rows * 6];
        int[] back = new int[Columns * Rows * 6];
        int k = 0;
        for (int j = 0; j < Rows; j++)
        {
            for (int i = 0; i < Columns; i++)
            {
                int a = j * (Columns + 1) + i;
                int b = a + 1;
                int c = a + Columns + 1;
                int d = c + 1;
                front[k] = a; front[k + 1] = c; front[k + 2] = b;
                front[k + 3] = c; front[k + 4] = d; front[k + 5] = b;
                back[k] = a + perSide; back[k + 1] = b + perSide; back[k + 2] = c + perSide;
                back[k + 3] = c + perSide; back[k + 4] = b + perSide; back[k + 5] = d + perSide;
                k += 6;
            }
        }

        curlMesh = new Mesh();
        curlMesh.name = "TurningPage";
        curlMesh.MarkDynamic();
        curlMesh.vertices = vertices;
        curlMesh.uv = uv;
        curlMesh.subMeshCount = 2;
        curlMesh.SetTriangles(front, 0);
        curlMesh.SetTriangles(back, 1);

        MeshFilter filter = turningPage.GetComponent<MeshFilter>();
        filter.sharedMesh = curlMesh;
        Bend(0f, 1);
    }

    // ================= pages =================

    Texture LeftOf(int s)
    {
        if (s <= 0) return insideCover != null ? insideCover : blankPage;
        return PageAt(2 * s - 1);
    }

    Texture RightOf(int s)
    {
        return PageAt(2 * s);
    }

    Texture PageAt(int index)
    {
        if (index < 0 || index >= entries.Count || entries[index] == null) return blankPage;
        Entry entry = entries[index];
        if (IsDiscovered(entry)) return entry.page != null ? entry.page : blankPage;
        if (entry.lockedPage != null) return entry.lockedPage;
        return defaultLockedPage != null ? defaultLockedPage : blankPage;
    }

    public bool IsDiscovered(Entry entry)
    {
        if (unlockEverything || string.IsNullOrEmpty(entry.flowerName)) return true;
        string key = Key(entry.flowerName, entry.colorName);
        return unlocked.Contains(key) || (string.IsNullOrEmpty(entry.colorName) && unlocked.Contains(Key(entry.flowerName, "*")));
    }

    // a flower counts as discovered when at least one copy of it is visible in the shop
    void RefreshUnlocked()
    {
        unlocked.Clear();
        if (unlockEverything) return;
        FlowerItem[] flowers = FindObjectsByType<FlowerItem>(FindObjectsSortMode.None);
        for (int i = 0; i < flowers.Length; i++)
        {
            if (!flowers[i].gameObject.activeInHierarchy) continue;
            unlocked.Add(Key(flowers[i].flowerName, flowers[i].colorName));
            unlocked.Add(Key(flowers[i].flowerName, "*"));
        }
    }

    static string Key(string flowerName, string colorName)
    {
        return (flowerName + "|" + colorName).Trim().ToLowerInvariant();
    }

    void SetTexture(Renderer target, int materialIndex, Texture texture)
    {
        if (target == null) return;
        if (materialIndex < 0) target.GetPropertyBlock(block);
        else target.GetPropertyBlock(block, materialIndex);

        if (texture != null) block.SetTexture(MainTex, texture);
        else block.Clear();

        if (materialIndex < 0) target.SetPropertyBlock(block);
        else target.SetPropertyBlock(block, materialIndex);
    }

    // ================= sound =================

    void PlayPageSound()
    {
        if (pageSounds == null || pageSounds.Length == 0) return;
        Play(pageSounds[Random.Range(0, pageSounds.Length)], 1f + Random.Range(-pitchVariation, pitchVariation));
    }

    void Play(AudioClip clip, float pitch)
    {
        if (clip == null || audioSource == null) return;
        audioSource.pitch = pitch;
        audioSource.PlayOneShot(clip);
    }

    // ================= easing =================

    static float Smooth(float x)
    {
        return x * x * (3f - 2f * x);
    }

    static float EaseInOut(float x)
    {
        x = Mathf.Clamp01(x);
        return x < 0.5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) / 2f;
    }
}
