using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// The flower stays fixed in its vase until it is grabbed for the first time.
[RequireComponent(typeof(Rigidbody), typeof(XRGrabInteractable))]
public class FlowerRest : MonoBehaviour
{
    Rigidbody rb;
    XRGrabInteractable grab;
    bool takenFromVase;
    bool isFlower;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        grab = GetComponent<XRGrabInteractable>();
        isFlower = GetComponent<FlowerItem>() != null;
        rb.constraints = RigidbodyConstraints.FreezeAll;
        grab.selectEntered.AddListener(OnGrabbed);
    }

    void OnDestroy()
    {
        if (grab != null) grab.selectEntered.RemoveListener(OnGrabbed);
    }

    void OnGrabbed(SelectEnterEventArgs args)
    {
        rb.constraints = RigidbodyConstraints.None;
        if (!takenFromVase && isFlower)
        {
            takenFromVase = true;
            Transform hand = args.interactorObject != null ? args.interactorObject.transform : null;
            Feedback.Play("flower_grab", transform.position, hand);
        }
    }
}