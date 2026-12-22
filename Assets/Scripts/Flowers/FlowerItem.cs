using UnityEngine;

// Flower data.
public class FlowerItem : MonoBehaviour
{
    public string flowerName = "Rose";
    public string colorName = "Red";
    [TextArea] public string meaning = "";
    [Tooltip("Filler plants (baby's breath, eucalyptus, fern) don't count when the bouquet is scored")]
    public bool isFiller = false;

    // how far left (-) or right (+) of the middle the player put it on the paper, in meters
    [System.NonSerialized] public float placedSide;

    // World-space center of the flower head mesh (works even when the Blender pivot is at the stem base).
    public Vector3 HeadCenter()
    {
        Transform head = transform.Find("Head");
        if (head == null) return transform.position;

        Renderer[] renderers = head.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return head.position;

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b.center;
    }
}