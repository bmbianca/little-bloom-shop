using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class TrashBin : MonoBehaviour
{
    [Tooltip("How far above the rim the throw area goes (long paper or ribbon rests on the rim)")]
    public float aboveRim = 0.06f;

    readonly HashSet<GameObject> thrownItems = new HashSet<GameObject>();
    Bouquet lastThrownBouquet;
    int lastThrownBouquetFrame = -1;

    // The throw area is the whole bin, plus a bit above the rim
    void Awake()
    {
        Renderer[] parts = GetComponentsInChildren<Renderer>();
        if (parts.Length == 0) return;
        Bounds b = parts[0].bounds;
        for (int i = 1; i < parts.Length; i++) b.Encapsulate(parts[i].bounds);

        GameObject area = new GameObject("ThrowArea");
        area.transform.SetParent(transform, false);
        BoxCollider box = area.AddComponent<BoxCollider>();
        box.isTrigger = true;
        Vector3 center = transform.InverseTransformPoint(b.center + Vector3.up * aboveRim * 0.5f);
        Vector3 size = b.size + Vector3.up * aboveRim;
        Vector3 scale = transform.lossyScale;
        box.center = center;
        box.size = new Vector3(size.x / scale.x, size.y / scale.y, size.z / scale.z);
    }

    // Anything dropped in the bin is thrown away: scraps, flowers, paper, ribbon...
    // except the scissors. The bouquet is not destroyed (the game needs it):
    // it is emptied and goes back to the wrapping table.
    private void OnTriggerEnter(Collider other)
    {
        ThrowAway(other);
    }

    private void OnTriggerStay(Collider other)
    {
        ThrowAway(other);
    }

    void ThrowAway(Collider other)
    {
        Rigidbody body = other.attachedRigidbody;
        if (body == null || body.transform.IsChildOf(transform)) return;   // walls, tables, the bin itself
        GameObject item = body.gameObject;

        // the scissors stay
        if (item.GetComponentInChildren<ScissorsController>() != null) return;

        // the TAKEN stamp stays too
        if (item.GetComponentInChildren<TakenStamp>() != null) return;

        // the broom and the dustpan too
        if (item.GetComponentInChildren<CleaningTool>() != null) return;

        // the camera too (it goes back to its table by itself)
        if (item.GetComponentInChildren<InstantCamera>() != null) return;

        // only something the player can hold (or a cut scrap), and only once it is let go
        XRGrabInteractable grab = item.GetComponent<XRGrabInteractable>();
        if (grab == null && !item.CompareTag("Scrap")) return;
        if (grab != null && grab.isSelected) return;

        Bouquet bouquet = item.GetComponent<Bouquet>();
        if (bouquet != null)
        {
            if (bouquet == lastThrownBouquet && Time.frameCount == lastThrownBouquetFrame) return;
            lastThrownBouquet = bouquet;
            lastThrownBouquetFrame = Time.frameCount;

            Feedback.Play("trash_throw", item.transform.position);
            ThrowAwayBouquet(bouquet);
            return;
        }

        thrownItems.RemoveWhere(x => x == null);
        if (!thrownItems.Add(item)) return;

        Feedback.Play("trash_throw", item.transform.position);
        Destroy(item);
    }

    void ThrowAwayBouquet(Bouquet bouquet)
    {
        WrappingStation[] stations = FindObjectsByType<WrappingStation>(FindObjectsSortMode.None);
        for (int i = 0; i < stations.Length; i++)
        {
            if (stations[i].bouquet == bouquet) stations[i].ResetStation();
        }
    }

    // From the team contract with Person A (section 6)
    // Called by DayCycle at the end of the day to clean the whole shop
    public void CleanUpScraps()
    {
        GameObject[] remainingScraps = GameObject.FindGameObjectsWithTag("Scrap");
        foreach (GameObject scrap in remainingScraps)
        {
            Destroy(scrap);
        }
    }
}
