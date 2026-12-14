using System.Collections.Generic;
using UnityEngine;

// Puts the flowers of the bouquet into the wrapped paper, a bit more like a real florist:
// - all stems cross at the paper neck (where the ribbon is), so nothing pokes through the paper
// - a stem cut shorter sits lower, a long stem sits higher (within limits)
// - small random tilts and turns, so the heads don't all look the same way
// - heads that overlap are pushed apart
// - leaves on the part of the stem inside the paper are stripped (like a florist does),
//   so they don't poke through the paper
// Used instead of Bouquet.ArrangeInCone when the station has one.
public class BouquetArranger : MonoBehaviour
{
    [Header("Paper shape (bouquet local space)")]
    public Vector3 neck = new Vector3(0f, 0.061f, -0.026f);   // where the stems cross
    public float rimHeight = 0.32f;                           // top edge of the paper
    public float maxTilt = 20f;                               // the paper is not wider than this

    [Header("Heights")]
    public float stemBelowNeck = 0.10f;     // a stem goes at most this far below the neck
    public float lowestAboveRim = -0.03f;   // heads stay between these heights above the rim
    public float highestAboveRim = 0.02f;
    public float ringStep = 0.012f;         // each outer ring sits a bit lower

    [Header("Variety")]
    public float tiltJitter = 4f;           // degrees
    public float turnJitter = 12f;          // degrees around the bouquet
    public float heightJitter = 0.01f;      // meters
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
        public Vector3 dir;        // stem direction, from the neck toward the head
        public float height;       // head height in bouquet space
        public float spin;         // turn around its own stem
        public float width;        // head width
    }

    public void Arrange(Bouquet bouquet)
    {
        List<Placed> list = new List<Placed>();
        float headWidth = 0.04f;
        for (int i = 0; i < bouquet.flowers.Count; i++)
        {
            FlowerItem f = bouquet.flowers[i];
            if (f == null) continue;
            Placed p = new Placed();
            p.flower = f;
            p.width = HeadWidth(f);
            headWidth = Mathf.Max(headWidth, p.width);
            list.Add(p);
        }
        if (list.Count == 0) return;

        System.Random random = new System.Random(seed + list.Count);
        float spacing = headWidth * 0.8f;
        float coneHeight = rimHeight - neck.y;

        // 1. directions: one flower in the middle, the others in rings around it
        int placed = 0, ring = 0;
        while (placed < list.Count)
        {
            float radius = ring * spacing;
            int capacity = ring == 0 ? 1 : Mathf.Max(1, Mathf.FloorToInt(2f * Mathf.PI * radius / spacing));
            int inRing = Mathf.Min(capacity, list.Count - placed);
            float tilt = Mathf.Atan2(radius, coneHeight) * Mathf.Rad2Deg;

            for (int k = 0; k < inRing; k++)
            {
                Placed p = list[placed + k];
                float around = 360f * k / inRing + ring * 30f + Range(random, turnJitter);
                float t = Mathf.Clamp(tilt + Range(random, tiltJitter), 0f, maxTilt);
                p.dir = Quaternion.AngleAxis(around, Vector3.up) * Quaternion.AngleAxis(t, Vector3.right) * Vector3.up;
                p.spin = (float)random.NextDouble() * 360f;

                // 2. height from the stem length: the stem end may reach stemBelowNeck under the neck
                float reach = StemToHead(p.flower) - stemBelowNeck;
                float natural = neck.y + p.dir.y * reach;
                float top = rimHeight + highestAboveRim - ring * ringStep;
                float bottom = rimHeight + lowestAboveRim - ring * ringStep;
                p.height = Mathf.Clamp(natural, bottom, top) + Range(random, heightJitter);
            }
            placed += inRing;
            ring++;
        }

        // 3. heads that overlap are pushed apart (seen from above the bouquet)
        for (int pass = 0; pass < 10; pass++)
        {
            for (int i = 0; i < list.Count; i++)
            {
                for (int j = i + 1; j < list.Count; j++)
                {
                    Vector3 a = HeadPoint(list[i]);
                    Vector3 b = HeadPoint(list[j]);
                    Vector2 d = new Vector2(b.x - a.x, b.z - a.z);
                    float minDistance = (list[i].width + list[j].width) * 0.5f * 0.85f;
                    if (Mathf.Abs(a.y - b.y) > minDistance) continue;   // one is much higher: no clash
                    float dist = d.magnitude;
                    if (dist >= minDistance) continue;
                    if (dist < 0.0001f) d = new Vector2(1f, 0f); else d /= dist;
                    float push = (minDistance - dist) * 0.5f;
                    MoveHead(list[i], new Vector3(-d.x, 0f, -d.y) * push);
                    MoveHead(list[j], new Vector3(d.x, 0f, d.y) * push);
                }
            }
        }

        // 4. place the flowers: stem through the neck, head at its height
        for (int i = 0; i < list.Count; i++)
        {
            Placed p = list[i];
            Transform f = p.flower.transform;
            f.localRotation = Quaternion.FromToRotation(Vector3.up, p.dir) * Quaternion.AngleAxis(p.spin, Vector3.up);
            f.localPosition = neck;
            float headLow = HeadLowest(bouquet.transform, p.flower);
            f.localPosition = neck + p.dir * ((p.height - headLow) / p.dir.y);
            StripLeaves(bouquet.transform, p.flower);
        }
    }

    void StripLeaves(Transform space, FlowerItem flower)
    {
        Cuttable[] parts = flower.GetComponentsInChildren<Cuttable>();
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].cutType != Cuttable.CutType.Leaf) continue;
            Renderer r = parts[i].GetComponent<Renderer>();
            if (r == null) continue;
            Bounds leaf = BoundsIn(space, new[] { r });
            if (leaf.max.y < keepLeavesAbove) parts[i].gameObject.SetActive(false);
        }
    }

    static float Range(System.Random random, float size)
    {
        return ((float)random.NextDouble() * 2f - 1f) * size;
    }

    Vector3 HeadPoint(Placed p)
    {
        return neck + p.dir * ((p.height - neck.y) / p.dir.y);
    }

    // Moves the head sideways (keeping its height), the stem still goes through the neck.
    void MoveHead(Placed p, Vector3 offset)
    {
        Vector3 head = HeadPoint(p) + offset;
        Vector3 dir = (head - neck).normalized;
        float tilt = Vector3.Angle(Vector3.up, dir);
        if (tilt > maxTilt) dir = Vector3.Slerp(Vector3.up, dir, maxTilt / tilt);
        p.dir = dir;
    }

    // Distance along the stem from the stem end (cut or not) to the bottom of the head.
    static float StemToHead(FlowerItem flower)
    {
        Bounds head = BoundsIn(flower.transform, HeadRenderers(flower));
        float stemEnd = 0f;
        Cuttable[] parts = flower.GetComponentsInChildren<Cuttable>();
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].cutType != Cuttable.CutType.Stem) continue;
            stemEnd = flower.transform.InverseTransformPoint(parts[i].StemBottomWorld()).y;
            break;
        }
        return (head.min.y - stemEnd) * flower.transform.localScale.y;
    }

    static Renderer[] HeadRenderers(FlowerItem flower)
    {
        Transform head = flower.transform.Find("Head");
        return head != null ? head.GetComponentsInChildren<Renderer>() : flower.GetComponentsInChildren<Renderer>();
    }

    static float HeadWidth(FlowerItem flower)
    {
        Bounds b = BoundsIn(flower.transform, HeadRenderers(flower));
        return Mathf.Max(b.size.x, b.size.z) * flower.transform.localScale.x;
    }

    static float HeadLowest(Transform space, FlowerItem flower)
    {
        return BoundsIn(space, HeadRenderers(flower)).min.y;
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

    // A new flower on the flat paper: move it to its own spot, so the flowers are spread
    // over the paper instead of all lying in the same place. Wrapping gathers them again.
    public void SpreadOnPaper(Bouquet bouquet, FlowerItem flower, int index)
    {
        Random.State old = Random.state;
        Random.InitState(seed * 131 + index);

        // spots go out from the middle: 0, right, left, further right, further left...
        float slot = index == 0 ? 0f : ((index + 1) / 2) * (index % 2 == 1 ? 1f : -1f);
        float side = Mathf.Clamp(slot * spreadSide / 3f + Random.Range(-0.015f, 0.015f), -spreadSide, spreadSide);
        float along = Random.Range(-spreadAlong, spreadAlong);
        float turn = Random.Range(-spreadTurn, spreadTurn);
        Random.state = old;

        Vector3 alongDir = Vector3.ProjectOnPlane(bouquet.transform.up, Vector3.up).normalized;
        Vector3 sideDir = Vector3.Cross(Vector3.up, alongDir);
        Vector3 offset = sideDir * side + alongDir * along;

        flower.transform.position += offset;
        flower.transform.RotateAround(bouquet.transform.position + offset, Vector3.up, turn);
    }
}
