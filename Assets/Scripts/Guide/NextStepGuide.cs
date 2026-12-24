using UnityEngine;

// The "next step" guide: it knows where the game is (shop closed, new order, flowers, paper,
// ribbon, bell...) and makes the object you have to touch now glow with a golden outline.
// When you do the step, the outline moves to the next object. If you wait a long time, it becomes
// thicker and brighter.
// Objects get a GuideTarget with the name of their step. Little Bloom > Set Up Next-Step Guide
// adds them all by itself.
//
// Steps: sign -> phone -> notebook -> paper -> vase (flowers) -> flap (fold) -> ribbon -> bell
// While you make the bouquet, the vases with the flowers of the order stay marked (a bit softer)
// until you start folding the paper, so you can add as many flowers as you want.
public class NextStepGuide : MonoBehaviour
{
    public GameLoop gameLoop;
    public bool guideEnabled = true;
#if ENABLE_INPUT_SYSTEM
    [Tooltip("Press this key to turn the guide on or off (for the PC / simulator)")]
    public UnityEngine.InputSystem.Key toggleKey = UnityEngine.InputSystem.Key.F2;
#endif

    [Header("Waiting")]
    [Tooltip("Seconds without a new step before the outline becomes thicker")]
    public float idleDelay = 12f;
    [Tooltip("Seconds the outline takes to reach its strongest look")]
    public float idleRamp = 8f;

    [Header("Bouquet")]
    [Tooltip("With this many flowers on the paper, the paper flaps get the main outline (the vases stay marked, softer)")]
    public int minFlowersToFold = 2;
    [Range(0f, 1f), Tooltip("How strong the second hint looks, compared to the main one")]
    public float secondaryStrength = 0.55f;

    [Header("Trash")]
    [Tooltip("Glow a cut-off piece once it has settled, and glow the bin, so the player throws it away")]
    public bool glowScraps = true;

    [Header("State (read only)")]
    public string currentStep = "";
    public string secondaryStep = "";
    public float secondsOnThisStep;

    float stepStartTime;
    InstantCamera instantCamera;

    void Reset()
    {
        gameLoop = GetComponent<GameLoop>();
    }

    void Start()
    {
        if (gameLoop == null) gameLoop = FindFirstObjectByType<GameLoop>();
        stepStartTime = Time.time;
        MarkNewVases();
    }

    float nextVaseScan;

    // Vases added later by anyone on the team get the guide automatically:
    // any object that holds a flower waiting to be picked is a vase.
    void MarkNewVases()
    {
        FlowerItem[] flowers = FindObjectsByType<FlowerItem>(FindObjectsSortMode.None);
        for (int i = 0; i < flowers.Length; i++)
        {
            FlowerItem flower = flowers[i];
            if (!GuideTarget.IsWaitingInVase(flower)) continue;

            Transform vase = flower.transform.parent;
            if (vase == null) continue;
            if (vase.GetComponentInParent<GuideTarget>() != null) continue;

            // if the flowers sit in a group object, go up to the object that has the vase mesh
            for (int up = 0; up < 3 && vase.parent != null && vase.GetComponent<MeshRenderer>() == null; up++)
            {
                vase = vase.parent;
            }
            if (vase.GetComponentInParent<GuideTarget>() != null) continue;

            GuideTarget target = vase.gameObject.AddComponent<GuideTarget>();
            target.stepId = "vase";
        }
    }

    // Turn the guide on or off (used by the toggle button, the key, or a UnityEvent).
    public void ToggleGuide() { guideEnabled = !guideEnabled; }
    public void SetGuideEnabled(bool on) { guideEnabled = on; }
    public bool IsGuideOn { get { return guideEnabled; } }

    void Update()
    {
#if ENABLE_INPUT_SYSTEM
        UnityEngine.InputSystem.Keyboard keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard != null && keyboard[toggleKey].wasPressedThisFrame) ToggleGuide();
#endif
        if (Time.time >= nextVaseScan)
        {
            nextVaseScan = Time.time + 3f;
            MarkNewVases();
        }

        string primary = "";
        string secondary = "";
        if (guideEnabled) ComputeSteps(out primary, out secondary);

        if (primary != currentStep)
        {
            currentStep = primary;
            stepStartTime = Time.time;
        }
        secondaryStep = secondary;

        secondsOnThisStep = Time.time - stepStartTime;
        if (Time.time >= nextScrapScan) { nextScrapScan = Time.time + 0.3f; HandleScraps(); }
        float boost = idleRamp <= 0f ? 1f : Mathf.Clamp01((secondsOnThisStep - idleDelay) / idleRamp);

        OrderData order = gameLoop != null ? gameLoop.CurrentOrder : null;
        for (int i = 0; i < GuideTarget.All.Count; i++)
        {
            GuideTarget target = GuideTarget.All[i];
            if (target.standalone) continue;   // scraps / trash bin light themselves

            bool isMain = primary != "" && target.stepId == primary;
            bool isSecond = !isMain && secondary != "" && target.stepId == secondary;
            bool on = (isMain || isSecond) && target.IsRelevant(order);

            target.SetGuide(on, isMain ? boost : 0f, isMain ? 1f : secondaryStrength);
        }
    }

    // ---------- trash: cut-off pieces and the bin ----------

    float nextScrapScan;
    GuideTarget trashTarget;
    Dustpan dustpan;

    void HandleScraps()
    {
        if (!glowScraps)
        {
            if (trashTarget != null) trashTarget.SetGuide(false, 0f, 0f);
            return;
        }

        GameObject[] scraps = GameObject.FindGameObjectsWithTag("Scrap");
        bool anyResting = false;
        for (int i = 0; i < scraps.Length; i++)
        {
            GameObject sc = scraps[i];
            if (sc == null) continue;

            GuideTarget t = sc.GetComponent<GuideTarget>();
            if (t == null) t = MakeScrapTarget(sc);

            // light it only once it has come to rest (fell on the floor / the desk), not while held or flying
            Rigidbody rb = sc.GetComponent<Rigidbody>();
            // and not once it is swept into the dustpan
            bool resting = rb == null || (rb.IsSleeping() && !FloorMess.IsPickedUp(rb));
            t.SetGuide(resting, 0f, 1f);
            if (resting) anyResting = true;
        }

        EnsureTrashTarget();
        if (dustpan == null) dustpan = FindFirstObjectByType<Dustpan>();
        bool fullDustpan = guideEnabled && dustpan != null && dustpan.HasPieces;
        if (trashTarget != null) trashTarget.SetGuide(anyResting || fullDustpan, 0f, 0.85f);
    }

    GuideTarget MakeScrapTarget(GameObject sc)
    {
        GuideTarget t = sc.AddComponent<GuideTarget>();
        t.stepId = "scrap";
        t.standalone = true;
        t.glowInner = new Color(0.85f, 0.95f, 1f);
        t.glowMid = new Color(0.55f, 0.80f, 1f);
        t.glowOuter = new Color(0.40f, 0.65f, 0.95f);
        t.glowWidth = 0.004f;
        t.backGlow = 0.05f;
        return t;
    }

    void EnsureTrashTarget()
    {
        if (trashTarget != null) return;
        TrashBin bin = FindFirstObjectByType<TrashBin>();
        if (bin == null) return;

        trashTarget = bin.GetComponent<GuideTarget>();
        if (trashTarget == null)
        {
            trashTarget = bin.gameObject.AddComponent<GuideTarget>();
            trashTarget.stepId = "trash";
            trashTarget.standalone = true;
            trashTarget.glowInner = new Color(0.80f, 1f, 0.85f);
            trashTarget.glowMid = new Color(0.45f, 0.85f, 0.55f);
            trashTarget.glowOuter = new Color(0.30f, 0.70f, 0.45f);
            trashTarget.glowWidth = 0.005f;
        }
    }

    // What should the player do now? One main step, and sometimes a second one next to it.
    void ComputeSteps(out string primary, out string secondary)
    {
        primary = "";
        secondary = "";
        if (gameLoop == null) return;

        switch (gameLoop.state)
        {
            case GameLoop.State.Closed:
            case GameLoop.State.DayOver:
                primary = "sign";
                return;
            case GameLoop.State.PhoneRinging:
                primary = "phone";
                return;
            case GameLoop.State.OnPhone:
                return;   // the customer is talking
            case GameLoop.State.OrderWaiting:
                primary = "notebook";
                return;
            case GameLoop.State.WaitingForOrder:
                return;   // the customer is coming: nothing to touch
        }

        // Working: the bouquet
        WrappingStation station = gameLoop.station;
        if (station == null || station.bouquet == null) return;
        Bouquet bouquet = station.bouquet;

        if (bouquet.isTied)
        {
            primary = "bell";
            // a softer hint: a photo before the customer takes the bouquet
            if (instantCamera == null) instantCamera = FindFirstObjectByType<InstantCamera>();
            if (instantCamera != null && !instantCamera.HasPhotoOf(gameLoop.CurrentOrder)) secondary = "camera";
            return;
        }
        if (bouquet.isWrapped) { primary = "ribbon"; return; }
        if (station.laidPaper == null || !station.laidPaper.activeSelf) { primary = "paper"; return; }

        if (BouquetEvaluator.CountFlowers(bouquet) < minFlowersToFold)
        {
            primary = "vase";
            return;
        }

        // enough flowers: fold the paper. Until the first fold, more flowers can still be added.
        primary = "flap";
        if (!AnyFlapFolded(station)) secondary = "vase";
    }

    static bool AnyFlapFolded(WrappingStation station)
    {
        if (station.flaps == null) return false;
        for (int i = 0; i < station.flaps.Length; i++)
        {
            if (station.flaps[i] != null && station.flaps[i].isFolded) return true;
        }
        return false;
    }
}
