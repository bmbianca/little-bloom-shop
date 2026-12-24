using System.Collections.Generic;
using UnityEngine;

// The leaves below the rim would poke through the wall of the vase.
// They are hidden while the flower stands in its place, and come back as soon as it is taken out.
// Added by Little Bloom > Set Up Vases.
public class LeavesHiddenInVase : MonoBehaviour
{
    [Tooltip("World height of the vase rim")]
    public float rimHeight;

    readonly List<Renderer> leaves = new List<Renderer>();
    Vector3 placeInVase;

    void Start()
    {
        placeInVase = transform.position;

        foreach (Renderer part in GetComponentsInChildren<Renderer>())
        {
            if (part.name.StartsWith("Lea") && part.bounds.min.y < rimHeight) leaves.Add(part);
        }
        Show(false);
    }

    void Update()
    {
        if ((transform.position - placeInVase).sqrMagnitude < 0.0004f) return;   // still in the vase

        Show(true);
        enabled = false;
    }

    void Show(bool visible)
    {
        foreach (Renderer leaf in leaves)
        {
            if (leaf != null) leaf.enabled = visible;   // a cut leaf is already gone
        }
    }
}
