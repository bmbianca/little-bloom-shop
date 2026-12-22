using System.Collections.Generic;
using UnityEngine;

// Puts the flowers of the bouquet into the wrapped paper, a bit more like a real florist:
// - the heads make a dome: big flowers in the middle, small ones around, green fillers at the back and sides
// - a flower put on the left side of the paper stays on the left side of the bouquet
// - the back is higher than the front, and the heads look a bit toward the player
// - the stems come together at the ribbon and go straight down, side by side (BentStem)
// - a stem cut shorter sits lower
// - leaves on the part of the stem inside the paper are stripped, like a florist does
// When the ribbon is tied, the long stems are cut to the same length (TrimStems).
// Used instead of Bouquet.ArrangeInCone when the station has one.
public class BouquetArranger : MonoBehaviour
{
    [Header("Paper shape (bouquet local space, the front is -z)")]
    public Vector3 neck = new Vector3(0f, 0.061f, -0.026f);   // where the ribbon is
    public float rimHeight = 0.32f;                           // top edge of the paper
    public Vector2 opening = new Vector2(0.118f, 0.078f);     // half width / half depth the heads can use

    [Header("Dome (bottom of the heads, above the rim)")]
    public float middleAboveRim = 0.035f;
    public float edgeAboveRim = -0.005f;
    public float backHigher = 0.025f;       // the back is this much higher, the front this much lower
    public float shortStemLower = 0.05f;    // a short stem can lower the head at most this much
    public float leanToPlayer = 12f;        // degrees

    [Header("Stems")]
    public float bendBelowRim = 0.10f;      // the stem starts to bend this far under the rim
    public float bundleRadius = 0.013f;     // all stems fit in this circle at the ribbon
    public float stemsEnd = -0.10f;         // bottom of the stems after they are cut
    public float endToFront = 0.019f;       // the stems leave the paper a bit to the front (the paper has a corner at the back)

    [Header("Variety")]
    public float heightJitter = 0.006f;     // meters
    public int seed = 7;

    [Header("Lying on the paper (before wrapping)")]
    public float spreadSide = 0.12f;     // flowers lie up to this far left / right of the middle
    public float spreadAlong = 0.04f;    // and this far toward / away from the heads
    public float spreadTurn = 10f;       // degrees, turned a bit on the paper

    [Header("Leaves")]
    public float keepLeavesAbove = 0.30f;   // leaves lower than this (bouquet space) are removed

    class Placed
    {
        public FlowerItem flower;
        public Bounds head;        // flower space
        public float size;         // radius of the head, seen from above
        public Vector2 spot;       // where the head is in the opening (x, z), from its middle
        public Vector2 wish;       // where it would like to be
        public Vector2 slot;       // where the stem is at the ribbon
        public float stemEnd;      // flower space
        public Cuttable stem;
        public BentStem bent;
    }

    public void Arrange(Bouquet bouquet)
    {
        List<Placed> list = new List<Placed>();
        for (int i = 0; i < bouquet.flowers.Count; i++)
        {
            FlowerItem f = bouquet.flowers[i];
            if (f == null) continue;
            Placed p = new Placed();
            p.flower = f;
            p.bent = f.GetComponent<BentStem>();
            if (p.bent == null) p.bent = f.gameObject.AddComponent<BentStem>();
            p.bent.Restore();
            p.head = BoundsIn(f.transform, HeadRenderers(f));
            p.size = Mathf.Max(p.head.size.x, p.head.size.z) * 0.5f;
            FindStem(p);
            list.Add(p);
        }
        if (list.Count == 0) return;

        System.Random random = new System.Random(seed + list.Count);
        PlaceHeads(list, random);

        Transform space = bouquet.transform;
        for (int i = 0; i < list.Count; i++) PlaceFlower(space, list[i], random);

        PlaceStemSlots(list);
        for (int i = 0; i < list.Count; i++)
        {
            float bendAt = BendStem(space, list[i]);
            StripLeaves(space, list[i].flower, bendAt);
        }
    }

    // Finds a spot for each head: near its wish, without covering the others.
    void PlaceHeads(List<Placed> list, System.Random random)
    {
        float biggest = 0.01f, area = 0f;
        for (int i = 0; i < list.Count; i++)
        {
            if (!list[i].flower.isFiller) biggest = Mathf.Max(biggest, list[i].size);
        }

        // all flowers put on one side: move them back toward the middle, so the bouquet is not crooked
        float middle = 0f;
        for (int i = 0; i < list.Count; i++) middle += list[i].flower.placedSide / list.Count;
        // a few flowers stay close together, many flowers fill the paper
        float wide = Mathf.Lerp(0.4f, 0.85f, (list.Count - 3) / 6f);

        for (int i = 0; i < list.Count; i++)
        {
            Placed p = list[i];
            float side = list.Count == 1 ? 0f : Mathf.Clamp((p.flower.placedSide - middle * 0.8f) / spreadSide, -1f, 1f) * opening.x;
            if (p.flower.isFiller)
            {
                // fillers: behind the flowers and at the sides
                if (Mathf.Abs(side) < opening.x * 0.5f) side = opening.x * 0.5f * (i % 2 == 0 ? 1f : -1f);
                p.wish = new Vector2(side * wide, opening.y * 0.55f);
                p.size *= 0.6f;     // light and airy, they can go between the flowers
            }
            else
            {
                // small flowers go a bit to the front, big ones stay in the middle
                // and tall ones (lavender) a bit to the back
                float small = p.head.size.y > 0.12f ? -0.4f : 1f - p.size / biggest;
                p.wish = new Vector2(side * wide, -small * opening.y);
            }
            p.spot = p.wish + new Vector2(Range(random, 0.01f), Range(random, 0.01f));
            area += p.size * p.size;
        }

        // many big heads: they have to sit closer together
        float room = Mathf.Sqrt(opening.x * opening.y) + biggest * 0.5f;
        float fit = Mathf.Clamp(room / Mathf.Sqrt(area), 0.6f, 0.9f);

        for (int pass = 0; pass < 80; pass++)
        {
            for (int i = 0; i < list.Count; i++)
            {
                list[i].spot = Vector2.Lerp(list[i].spot, list[i].wish, 0.04f);
            }
            for (int i = 0; i < list.Count; i++)
            {
                for (int j = i + 1; j < list.Count; j++) PushApart(ref list[i].spot, ref list[j].spot, (list[i].size + list[j].size) * fit);
            }
            for (int i = 0; i < list.Count; i++)
            {
                // stay inside the opening of the paper
                Vector2 in01 = new Vector2(list[i].spot.x / opening.x, list[i].spot.y / opening.y);
                float limit = list[i].flower.isFiller ? 0.55f : 1f;   // fillers are wide and long, they need more room
                if (in01.magnitude > limit) list[i].spot *= limit / in01.magnitude;
            }
        }
    }

    static void PushApart(ref Vector2 a, ref Vector2 b, float distance)
    {
        Vector2 d = b - a;
        float dist = d.magnitude;
        if (dist >= distance) return;
        d = dist < 0.0001f ? Vector2.right : d / dist;
        a -= d * (distance - dist) * 0.5f;
        b += d * (distance - dist) * 0.5f;
    }

    // The flower itself: the head at its place in the dome, the stem pointing to the ribbon.
    void PlaceFlower(Transform space, Placed p, System.Random random)
    {
        Vector2 in01 = new Vector2(p.spot.x / opening.x, p.spot.y / opening.y);
        float height = rimHeight + Mathf.Lerp(middleAboveRim, edgeAboveRim, in01.sqrMagnitude) + in01.y * backHigher;
        height += Range(random, heightJitter);

        // long heads (lavender, fern) go deeper, so they don't tower over the others
        height -= Mathf.Max(0f, p.head.size.y - 0.09f) * (p.flower.isFiller ? 0.2f : 0.35f);

        // a short stem that doesn't reach the end sits lower
        float missing = (height - stemsEnd) - (p.head.min.y - p.stemEnd);
        height -= Mathf.Clamp(missing, 0f, shortStemLower);

        Vector3 head = new Vector3(p.spot.x, height, p.spot.y - 0.005f);
        Vector3 dir = (head - neck).normalized;
        // (fillers stay straight: their stem would push out the back of the paper)
        if (!p.flower.isFiller) dir = Quaternion.AngleAxis(-leanToPlayer, Vector3.right) * dir;

        // a head that looks to one side is turned to the player, a round one is turned at random
        Vector3 top = StemTop(p);
        Vector3 look = new Vector3(p.head.center.x - top.x, 0f, p.head.center.z - top.z);
        float spin = (float)random.NextDouble() * 360f;
        if (look.magnitude > (p.flower.isFiller ? 0.003f : 0.012f))
        {
            Vector3 front = new Vector3(p.spot.x * 3f, 0f, -0.3f);
            spin = Vector3.SignedAngle(look, front, Vector3.up) + Range(random, 15f);
        }

        Transform f = p.flower.transform;
        f.localRotation = Quaternion.FromToRotation(Vector3.up, dir) * Quaternion.AngleAxis(spin, Vector3.up);
        Vector3 headLow = new Vector3(p.head.center.x, p.head.min.y, p.head.center.z);
        f.localPosition = Vector3.zero;
        f.localPosition = head - space.InverseTransformPoint(f.TransformPoint(headLow));
    }

    // Each stem gets its own place at the ribbon, on the same side as its head, so stems don't cross.
    void PlaceStemSlots(List<Placed> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            list[i].slot = new Vector2(list[i].spot.x / opening.x, list[i].spot.y / opening.y) * bundleRadius;
        }
        for (int pass = 0; pass < 40; pass++)
        {
            for (int i = 0; i < list.Count; i++)
            {
                list[i].slot *= 0.97f;    // the ribbon pulls them together
                for (int j = i + 1; j < list.Count; j++) PushApart(ref list[i].slot, ref list[j].slot, 0.0075f);
            }
            for (int i = 0; i < list.Count; i++) list[i].slot = Vector2.ClampMagnitude(list[i].slot, bundleRadius);
        }
    }

    // Returns the height where the stem bends (bouquet space).
    float BendStem(Transform space, Placed p)
    {
        float bendAt = rimHeight - bendBelowRim;
        if (p.stem == null) return bendAt;

        Transform f = p.flower.transform;
        // the point of the stem at the bend height, in flower space
        Vector3 up = space.InverseTransformDirection(f.up);
        float local = (bendAt - f.localPosition.y) / up.y / f.localScale.y;
        local = Mathf.Min(local, p.head.min.y - 0.005f);   // never through the head

        Vector3 join;
        if (!p.bent.CutAt(p.stem, local, p.stemEnd, out join)) return bendAt;

        Vector3 start = space.InverseTransformPoint(f.TransformPoint(join));

        // the stem must be inside the paper here: if not, the flower turns around its head
        // (a fern is all leaf down to here, so it moves instead)
        Vector3 inside = InsidePaper(start);
        if (inside != start)
        {
            Vector3 head = space.InverseTransformPoint(f.TransformPoint(new Vector3(p.head.center.x, p.head.min.y, p.head.center.z)));
            Quaternion turn = Quaternion.identity;
            if (Vector3.Distance(start, head) > 0.08f) turn = Quaternion.FromToRotation(start - head, inside - head);
            else f.localPosition += inside - start;
            f.localRotation = turn * f.localRotation;
            if (turn != Quaternion.identity) f.localPosition = head + turn * (f.localPosition - head);
            start = space.InverseTransformPoint(f.TransformPoint(join));
            up = space.InverseTransformDirection(f.up);
        }

        Vector3 atNeck = new Vector3(neck.x + p.slot.x, neck.y + 0.02f, neck.z + p.slot.y);
        float pull = (start.y - atNeck.y) * (p.flower.isFiller ? 0.3f : 0.45f);
        Vector3 c1 = start - up * pull;
        Vector3 c2 = atNeck + Vector3.up * pull;

        List<Vector3> points = new List<Vector3>();
        const int steps = 12;
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps, u = 1f - t;
            Vector3 q = u * u * u * start + 3f * u * u * t * c1 + 3f * u * t * t * c2 + t * t * t * atNeck;
            points.Add(space.TransformPoint(q));
        }
        // straight down, opening a very little under the ribbon
        points.Add(space.TransformPoint(new Vector3(atNeck.x, neck.y - 0.02f, atNeck.z)));
        points.Add(space.TransformPoint(new Vector3(neck.x + p.slot.x * 1.25f, stemsEnd, neck.z - endToFront + p.slot.y * 1.25f)));
        points.Add(space.TransformPoint(new Vector3(neck.x + p.slot.x * 1.7f, stemsEnd - 0.4f, neck.z - endToFront * 2f + p.slot.y * 1.7f)));

        p.bent.Bend(points, (join.y - p.stemEnd) * f.localScale.y);
        return start.y;
    }

    // The closest point inside the paper at this height (the paper gets wide above the ribbon, like a funnel).
    Vector3 InsidePaper(Vector3 p)
    {
        float width = Mathf.Max(0.01f, 0.012f + (p.y - neck.y - 0.05f) * 0.55f);
        Vector2 d = Vector2.ClampMagnitude(new Vector2(p.x - neck.x, (p.z - neck.z) * 1.15f), width);
        return new Vector3(neck.x + d.x, p.y, neck.z + d.y / 1.15f);
    }

    // The ribbon is tied: the stems that are too long are cut at the bottom.
    public void TrimStems(Bouquet bouquet)
    {
        System.Random random = new System.Random(seed);
        bool cut = false;
        for (int i = 0; i < bouquet.flowers.Count; i++)
        {
            if (bouquet.flowers[i] == null) continue;
            BentStem bent = bouquet.flowers[i].GetComponent<BentStem>();
            if (bent != null && bent.Trim(bouquet.transform, stemsEnd + Range(random, 0.006f))) cut = true;
        }
        if (cut) Feedback.Play("cut_stem", bouquet.transform.TransformPoint(new Vector3(neck.x, stemsEnd, neck.z)));
    }

    // Leaves (and other small parts on the stem) that are inside the paper are hidden.
    void StripLeaves(Transform space, FlowerItem flower, float bendAt)
    {
        Cuttable[] parts = flower.GetComponentsInChildren<Cuttable>(true);
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].cutType != Cuttable.CutType.Stem) continue;
            Renderer[] onStem = parts[i].GetComponentsInChildren<Renderer>(true);
            for (int k = 0; k < onStem.Length; k++)
            {
                if (onStem[k].transform == parts[i].transform) continue;
                Bounds leaf = BoundsIn(space, new[] { onStem[k] });
                onStem[k].gameObject.SetActive(leaf.max.y >= keepLeavesAbove && leaf.min.y >= bendAt);
            }
        }
    }

    static void FindStem(Placed p)
    {
        p.stemEnd = 0f;
        Cuttable[] parts = p.flower.GetComponentsInChildren<Cuttable>();
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].cutType != Cuttable.CutType.Stem) continue;
            p.stem = parts[i];
            p.stemEnd = p.flower.transform.InverseTransformPoint(parts[i].StemBottomWorld()).y;
            return;
        }
    }

    // Where the head sits on the stem: the flower's own up axis.
    static Vector3 StemTop(Placed p)
    {
        return new Vector3(0f, p.head.min.y, 0f);
    }

    static float Range(System.Random random, float size)
    {
        return ((float)random.NextDouble() * 2f - 1f) * size;
    }

    static Renderer[] HeadRenderers(FlowerItem flower)
    {
        Transform head = flower.transform.Find("Head");
        return head != null ? head.GetComponentsInChildren<Renderer>() : flower.GetComponentsInChildren<Renderer>();
    }

    // Bounds of some meshes in the space of "space" (real mesh corners, not world boxes)
    static Bounds BoundsIn(Transform space, Renderer[] parts)
    {
        bool first = true;
        Bounds result = new Bounds();
        for (int i = 0; i < parts.Length; i++)
        {
            MeshFilter mf = parts[i].GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            for (int c = 0; c < 8; c++)
            {
                Vector3 corner = new Vector3(
                    (c & 1) == 0 ? mb.min.x : mb.max.x,
                    (c & 2) == 0 ? mb.min.y : mb.max.y,
                    (c & 4) == 0 ? mb.min.z : mb.max.z);
                Vector3 p = space.InverseTransformPoint(parts[i].transform.TransformPoint(corner));
                if (first) { result = new Bounds(p, Vector3.zero); first = false; }
                else result.Encapsulate(p);
            }
        }
        return result;
    }

    // A new flower on the flat paper lies on the side where the player put it,
    // a bit away from the flowers that are already there. Wrapping gathers them again.
    public void SpreadOnPaper(Bouquet bouquet, FlowerItem flower, int index)
    {
        Random.State old = Random.state;
        Random.InitState(seed * 131 + index);

        float side = FreeSide(bouquet, index, Mathf.Clamp(flower.placedSide, -spreadSide, spreadSide));
        flower.placedSide = side;
        float along = Random.Range(-spreadAlong, spreadAlong);
        float turn = Random.Range(-spreadTurn, spreadTurn);
        Random.state = old;

        Vector3 alongDir = Vector3.ProjectOnPlane(bouquet.transform.up, Vector3.up).normalized;
        Vector3 sideDir = Vector3.ProjectOnPlane(bouquet.transform.right, Vector3.up).normalized;
        Vector3 offset = sideDir * side + alongDir * along;

        flower.transform.position += offset;
        flower.transform.RotateAround(bouquet.transform.position + offset, Vector3.up, turn);
    }

    // The closest place to "side" that has no other flower.
    float FreeSide(Bouquet bouquet, int index, float side)
    {
        float gap = Mathf.Min(0.035f, spreadSide / (index + 1f));
        for (int step = 0; step < 12; step++)
        {
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float test = side + sign * step * gap * 0.5f;
                if (Mathf.Abs(test) > spreadSide) continue;
                bool free = true;
                for (int i = 0; i < index && free; i++)
                {
                    if (bouquet.flowers[i] != null && Mathf.Abs(bouquet.flowers[i].placedSide - test) < gap) free = false;
                }
                if (free) return test;
            }
        }
        return side;
    }
}
