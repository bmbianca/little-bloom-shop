using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// What counts as mess on the shop floor: cut stems and leaves, paper balls, loose flowers,
// paper and ribbon. The tools (scissors, stamp, broom...) and the bouquet are never mess.
// Used by the broom, the dustpan and the little floor sweeper.
public static class FloorMess
{
    const float LowHeight = 0.12f;   // higher than this it is on a table, not on the floor

    // Something loose that can be swept: not held, not waiting in a vase, not already picked up
    public static bool IsMess(Rigidbody body)
    {
        if (body == null || body.isKinematic) return false;
        if (body.constraints == RigidbodyConstraints.FreezeAll) return false;

        XRGrabInteractable grab = body.GetComponent<XRGrabInteractable>();
        if (grab != null && grab.isSelected) return false;

        return body.CompareTag("Scrap")
            || body.GetComponent<FlowerItem>() != null
            || body.GetComponent<WrapItem>() != null;
    }

    public static bool IsOnFloor(Rigidbody body, float floorHeight)
    {
        Collider[] colliders = body.GetComponentsInChildren<Collider>();
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i].bounds.min.y < floorHeight + LowHeight) return true;
        }
        return false;
    }

    // All the mess lying on the floor right now
    public static List<Rigidbody> FindOnFloor(float floorHeight)
    {
        List<Rigidbody> found = new List<Rigidbody>();

        GameObject[] scraps = GameObject.FindGameObjectsWithTag("Scrap");
        for (int i = 0; i < scraps.Length; i++) AddIfMess(scraps[i], floorHeight, found);

        FlowerItem[] flowers = Object.FindObjectsByType<FlowerItem>(FindObjectsSortMode.None);
        for (int i = 0; i < flowers.Length; i++) AddIfMess(flowers[i].gameObject, floorHeight, found);

        WrapItem[] wraps = Object.FindObjectsByType<WrapItem>(FindObjectsSortMode.None);
        for (int i = 0; i < wraps.Length; i++) AddIfMess(wraps[i].gameObject, floorHeight, found);

        return found;
    }

    static void AddIfMess(GameObject item, float floorHeight, List<Rigidbody> found)
    {
        Rigidbody body = item.GetComponent<Rigidbody>();
        if (!IsMess(body) || found.Contains(body)) return;
        if (IsOnFloor(body, floorHeight)) found.Add(body);
    }

    // Takes a piece out of the physics and puts it in a holder placed in its middle,
    // so it can be moved and made smaller whatever its pivot is. A sheet of paper is crumpled first.
    public static Transform PickUp(Rigidbody body)
    {
        WrapItem wrap = body.GetComponent<WrapItem>();
        if (wrap != null && !wrap.isRibbon) body = Crumple(body);

        XRGrabInteractable grab = body.GetComponent<XRGrabInteractable>();
        if (grab != null) grab.enabled = false;

        body.detectCollisions = false;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.interpolation = RigidbodyInterpolation.None;
        body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        body.isKinematic = true;

        Transform holder = new GameObject("PickedUp").transform;
        holder.position = BoundsOf(body.transform).center;
        body.transform.SetParent(holder, true);
        return holder;
    }

    // In the dustpan or on its way into the sweeper
    public static bool IsPickedUp(Rigidbody body) { return !body.detectCollisions; }

    // The opposite of PickUp: the piece is loose again, where it is now, and flies this way
    public static void LetGo(Transform holder, Vector3 velocity)
    {
        Rigidbody body = holder.GetComponentInChildren<Rigidbody>();
        holder.SetParent(null, true);
        holder.localScale = Vector3.one;
        if (body != null)
        {
            body.transform.SetParent(null, true);
            body.isKinematic = false;
            body.detectCollisions = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.linearVelocity = velocity;

            XRGrabInteractable grab = body.GetComponent<XRGrabInteractable>();
            if (grab != null) grab.enabled = true;
        }
        Object.Destroy(holder.gameObject);
    }

    static Rigidbody Crumple(Rigidbody sheet)
    {
        Renderer paper = sheet.GetComponentInChildren<Renderer>();
        GameObject ball = CrumpledPaper.Spawn(paper != null ? paper.sharedMaterial : null, BoundsOf(sheet.transform).center, null, null, 0f);
        ball.transform.localScale *= 1.6f;   // a wrapping sheet is bigger than a notepad page

        sheet.isKinematic = true;   // not mess any more, in case it is found again this frame
        sheet.gameObject.SetActive(false);
        Object.Destroy(sheet.gameObject);
        return ball.GetComponent<Rigidbody>();
    }

    public static Bounds BoundsOf(Transform item)
    {
        Renderer[] renderers = item.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(item.position, Vector3.zero);

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }

    // Moves a picked up piece to a place inside target, with a small hop, while it changes size
    public static IEnumerator MoveInto(Transform holder, Transform target, Vector3 localPosition, float scale, float duration)
    {
        Vector3 startPosition = holder.position;
        Vector3 startScale = holder.localScale;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / duration;
            if (holder == null || target == null) yield break;

            float k = Mathf.SmoothStep(0f, 1f, t);
            Vector3 hop = Vector3.up * (0.04f * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI));
            holder.position = Vector3.Lerp(startPosition, target.TransformPoint(localPosition), k) + hop;
            holder.localScale = startScale * Mathf.Lerp(1f, scale, k);
            yield return null;
        }
    }
}
