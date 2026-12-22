using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// The bouquet: its flowers and its wrapping state.
// The wrapping code sets isWrapped / isTied / wrapColor; flowers are added with AddFlower.
public class Bouquet : MonoBehaviour
{
    public List<FlowerItem> flowers = new List<FlowerItem>();
    public bool isWrapped;
    public bool isTied;
    public string wrapColor = "";

    public bool AddFlower(FlowerItem flower)
    {
        if (flower == null || flowers.Contains(flower)) return false;
        if (isWrapped) return false;   // no new flowers once the paper is wrapped

        var grab = flower.GetComponent<XRGrabInteractable>();
        if (grab != null && grab.isSelected) return false;

        var rest = flower.GetComponent<FlowerRest>();
        if (rest != null) Destroy(rest);

        if (grab != null) Destroy(grab);

        var rb = flower.GetComponent<Rigidbody>();
        if (rb != null)
        {
            // Destroy happens at the end of the frame. Until then the Rigidbody (with interpolation)
            // would move the flower back to where it was, so switch it off first.
            rb.interpolation = RigidbodyInterpolation.None;
            rb.isKinematic = true;
            rb.detectCollisions = false;
            Destroy(rb);
        }

        foreach (var c in flower.GetComponentsInChildren<Collider>())
            c.enabled = false;

        // remember on which side of the paper it was put, it stays on that side in the bouquet
        flower.placedSide = transform.InverseTransformPoint(flower.HeadCenter()).x;

        // Until the paper is wrapped, the flower lies flat on the paper
        flower.transform.SetParent(transform, false);
        flowers.Add(flower);
        LayOnPaper(flower, flowers.Count - 1);
        Feedback.Play("flower_place", transform.position);
        return true;
    }

    // Small turns left / right (degrees) for the flowers lying on the paper,
    // small enough that the stems stay on the middle of the paper (the flaps fold over them).
    static readonly float[] flatFan = { 0f, 5f, -5f, 9f, -9f, 2.5f, -2.5f };

    // Before wrapping: the flower lies on the paper, the stem pointing to the bouquet base
    // (where the ribbon goes), the head resting on the paper.
    void LayOnPaper(FlowerItem flower, int index)
    {
        Vector3 along = Vector3.ProjectOnPlane(transform.up, Vector3.up).normalized;   // the bouquet direction, flat
        along = Quaternion.AngleAxis(flatFan[index % flatFan.Length], Vector3.up) * along;
        Vector3 stemStart = transform.position + Vector3.up * 0.006f;   // just above the paper
        float paperTop = transform.position.y + 0.004f;

        // a cut flower has a shorter stem: the stem still starts at the base
        float stemBottom = StemBottom(flower);
        flower.transform.rotation = Quaternion.LookRotation(Vector3.up, along);   // stem along the table
        flower.transform.position = stemStart - along * stemBottom;

        // the head is thicker than the stem: tilt the flower up a little so the head rests on the paper
        Transform head = flower.transform.Find("Head");
        Vector3 headCenter = head != null ? HeadBounds(head).center : flower.transform.position + along * 0.5f;
        float sink = paperTop - LowestPoint(flower);
        float headDistance = Vector3.Distance(Flat(headCenter), Flat(stemStart));
        if (sink > 0f && headDistance > 0.01f)
        {
            Vector3 side = Vector3.Cross(Vector3.up, along);
            float angle = Mathf.Atan2(sink, headDistance) * Mathf.Rad2Deg;
            flower.transform.RotateAround(stemStart, side, -angle);
        }

        // anything still under the paper: lift the whole flower a bit
        float stillUnder = paperTop - LowestPoint(flower);
        if (stillUnder > 0f) flower.transform.position += Vector3.up * stillUnder;
    }

    [Header("Cone (bouquet local space)")]
    public float coneRimHeight = 0.30f;    // top edge of the paper cone
    public float stemsMeetHeight = 0.05f;  // all stems cross here, low in the cone (like a tied bouquet)

    // When the paper is wrapped: the flowers go deep into the cone, only the heads come out
    // (1-4 cm above the paper edge). One flower in the middle, the others in rings around it.
    // Works for any number of flowers and any stem length (cut or not).
    public void ArrangeInCone()
    {
        // the space one head needs in a ring (the biggest head decides)
        float headWidth = 0.04f;
        for (int i = 0; i < flowers.Count; i++)
        {
            if (flowers[i] != null) headWidth = Mathf.Max(headWidth, HeadWidth(flowers[i]));
        }
        float spacing = headWidth * 0.8f;   // heads may touch a little, like in a real bouquet

        Vector3 meetPoint = new Vector3(0, stemsMeetHeight, 0);
        int index = 0;
        int ring = 0;
        int placed = 0;
        int count = CountFlowers();

        while (placed < count)
        {
            // ring 0 = the middle flower, ring 1 = 6 around it, ring 2 = 12 ...
            float radius = ring * spacing;
            int capacity = ring == 0 ? 1 : Mathf.Max(1, Mathf.FloorToInt(2f * Mathf.PI * radius / spacing));
            int inThisRing = Mathf.Min(capacity, count - placed);

            // outer rings sit a bit lower: the middle head is 4 cm above the rim, the outside ones 1-2 cm
            float headHeight = coneRimHeight + Mathf.Max(0.01f, 0.04f - ring * 0.015f);
            float tilt = Mathf.Atan2(radius, headHeight - stemsMeetHeight) * Mathf.Rad2Deg;

            for (int k = 0; k < inThisRing; k++)
            {
                // next flower that still exists
                while (flowers[index] == null) index++;
                FlowerItem flower = flowers[index];
                index++;

                float angle = 360f * k / inThisRing + ring * 30f;
                Quaternion rotation = Quaternion.AngleAxis(angle, Vector3.up) * Quaternion.AngleAxis(tilt, Vector3.right);
                // the flower turns around its stem too, so the heads don't all face the same way
                flower.transform.localRotation = rotation * Quaternion.AngleAxis(angle, Vector3.up);

                // the stem line passes through the meeting point...
                flower.transform.localPosition = meetPoint;
                // ...then the flower slides along its stem until the head is at the right height
                float headLow = HeadLowestLocal(flower);
                Vector3 along = rotation * Vector3.up;
                flower.transform.localPosition = meetPoint + along * ((headHeight - headLow) / along.y);
            }

            placed += inThisRing;
            ring++;
        }
    }

    int CountFlowers()
    {
        int n = 0;
        for (int i = 0; i < flowers.Count; i++) if (flowers[i] != null) n++;
        return n;
    }

    // Renderers of the flower head (or the whole flower if it has no "Head")
    static Renderer[] HeadRenderers(FlowerItem flower)
    {
        Transform head = flower.transform.Find("Head");
        return head != null ? head.GetComponentsInChildren<Renderer>() : flower.GetComponentsInChildren<Renderer>();
    }

    // Width of the head across the stem, in meters
    static float HeadWidth(FlowerItem flower)
    {
        Bounds b = BoundsIn(flower.transform, HeadRenderers(flower));
        return Mathf.Max(b.size.x, b.size.z);
    }

    // Lowest point of the head, in bouquet space
    float HeadLowestLocal(FlowerItem flower)
    {
        return BoundsIn(transform, HeadRenderers(flower)).min.y;
    }

    // Bounds of some meshes, measured in the space of "space" (real mesh size, not world boxes)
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

    static Vector3 Flat(Vector3 v)
    {
        return new Vector3(v.x, 0f, v.z);
    }

    static Bounds HeadBounds(Transform head)
    {
        Renderer[] parts = head.GetComponentsInChildren<Renderer>();
        Bounds b = parts.Length > 0 ? parts[0].bounds : new Bounds(head.position, Vector3.zero);
        for (int i = 1; i < parts.Length; i++) b.Encapsulate(parts[i].bounds);
        return b;
    }

    static float LowestPoint(FlowerItem flower)
    {
        float lowest = float.MaxValue;
        foreach (Renderer r in flower.GetComponentsInChildren<Renderer>())
            lowest = Mathf.Min(lowest, r.bounds.min.y);
        return lowest == float.MaxValue ? flower.transform.position.y : lowest;
    }

    // How high the stem starts above the flower base (0 if it was not cut).
    float StemBottom(FlowerItem flower)
    {
        Cuttable[] parts = flower.GetComponentsInChildren<Cuttable>();
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].cutType != Cuttable.CutType.Stem) continue;
            return flower.transform.InverseTransformPoint(parts[i].StemBottomWorld()).y;
        }
        return 0f;
    }
}