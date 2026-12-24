using UnityEngine;

// The guide for the cleaning corner. It works together with the NextStepGuide and only when that one is on.
// The golden outline stays for the next step of the order; here everything has the light blue of the scraps:
//   a few things on the floor  -> the broom, the dustpan and the flower of the sweeper
//   the broom is in the hand   -> the dustpan, until it is taken off the rack
//   the dustpan has things in  -> the dustpan, when the sweeping is done (the NextStepGuide lights the bin)
// One or two pieces do not need the broom: only they and the bin glow, like before.
public class CleaningGuide : MonoBehaviour
{
    [Tooltip("With this many things on the floor it shows the cleaning tools. They stay marked until the floor is clean")]
    public int messToShow = 3;
    [Range(0f, 1f), Tooltip("How strong it looks, compared to the main step")]
    public float strength = 0.7f;

    NextStepGuide guide;
    Broom broom;
    Dustpan dustpan;
    FloorSweeper sweeper;
    GuideTarget broomTarget;
    GuideTarget dustpanTarget;
    GuideTarget flowerTarget;
    bool messy;
    float nextLook;

    void Start()
    {
        guide = FindFirstObjectByType<NextStepGuide>();
        broom = GetComponentInChildren<Broom>();
        dustpan = GetComponentInChildren<Dustpan>();
        sweeper = GetComponentInChildren<FloorSweeper>();

        if (broom != null) broomTarget = MakeTarget(broom.gameObject, "broom");
        if (dustpan != null) dustpanTarget = MakeTarget(dustpan.gameObject, "dustpan");
        TouchButton flower = sweeper != null ? sweeper.GetComponentInChildren<TouchButton>() : null;
        if (flower != null) flowerTarget = MakeTarget(FlowerOf(flower), "sweeper");
    }

    // The button is the whole back of the sweeper; only the flower on it glows
    static GameObject FlowerOf(TouchButton button)
    {
        Transform flower = button.transform.Find("Flower");
        return flower != null ? flower.gameObject : button.gameObject;
    }

    static GuideTarget MakeTarget(GameObject item, string step)
    {
        GuideTarget target = item.AddComponent<GuideTarget>();
        target.stepId = step;
        target.standalone = true;
        target.glowInner = new Color(0.85f, 0.95f, 1f);
        target.glowMid = new Color(0.55f, 0.80f, 1f);
        target.glowOuter = new Color(0.40f, 0.65f, 0.95f);
        target.glowWidth = 0.004f;
        target.backGlow = 0.05f;
        return target;
    }

    void Update()
    {
        if (Time.time < nextLook) return;
        nextLook = Time.time + 0.3f;
        if (guide == null || broom == null || dustpan == null || sweeper == null) return;

        int mess = FloorMess.FindOnFloor(transform.position.y).Count;
        if (mess >= messToShow) messy = true;
        else if (mess == 0) messy = false;

        bool on = guide.IsGuideOn && guide.glowScraps;
        bool help = on && messy && !sweeper.IsWorking;
        bool emptying = dustpan.HasPieces && (dustpan.IsHeld || !broom.IsHeld);

        Show(broomTarget, help && !broom.IsHeld && !emptying);
        Show(dustpanTarget, !dustpan.IsHeld && (help && dustpan.IsAtHome || on && dustpan.HasPieces && (mess == 0 || !broom.IsHeld)));
        Show(flowerTarget, help && !broom.IsHeld && !dustpan.IsHeld && !emptying);
    }

    void Show(GuideTarget target, bool on)
    {
        if (target != null) target.SetGuide(on, 0f, strength);
    }
}
