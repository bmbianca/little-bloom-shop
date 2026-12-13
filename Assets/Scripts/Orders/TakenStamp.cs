using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// The wooden TAKEN stamp next to the notepad.
// Pick it up and press it on the order in the notepad: it leaves the TAKEN mark and the order is taken.
// Let go of it and it falls where it is, like any object (the bin does not take it).
[RequireComponent(typeof(XRGrabInteractable))]
public class TakenStamp : MonoBehaviour
{
    public Notepad notepad;
    [Tooltip("Middle of the rubber; its Y points up into the handle, its Z is the top of the mark")]
    public Transform face;
    public float cooldown = 0.6f;

    XRGrabInteractable grab;
    Rigidbody body;
    float lastStamp = -10f;

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        body = GetComponent<Rigidbody>();
        if (face == null) face = transform;

        // it is let go, not thrown
        grab.throwOnDetach = false;
        grab.selectExited.AddListener(OnRelease);
    }

    void OnDestroy()
    {
        if (grab != null) grab.selectExited.RemoveListener(OnRelease);
    }

    // Let go inside the notepad or the desk: it is lifted out first, so it does not get stuck.
    void OnRelease(SelectExitEventArgs args)
    {
        Collider[] own = GetComponentsInChildren<Collider>();
        Transform hands = args.interactorObject != null ? args.interactorObject.transform.root : null;
        Physics.SyncTransforms();
        for (int step = 0; step < 20 && IsInsideSomething(own, hands); step++)
        {
            transform.position += Vector3.up * 0.01f;
            if (body != null) body.position = transform.position;
            Physics.SyncTransforms();
        }
    }

    bool IsInsideSomething(Collider[] own, Transform hands)
    {
        foreach (Collider mine in own)
        {
            if (mine.isTrigger || !mine.enabled) continue;
            foreach (Collider other in Physics.OverlapBox(mine.bounds.center, mine.bounds.extents * 0.9f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            {
                if (other.transform.IsChildOf(transform)) continue;
                if (hands != null && other.transform.IsChildOf(hands)) continue;   // the player's hands
                if (other.attachedRigidbody != null && !other.attachedRigidbody.isKinematic) continue;
                return true;
            }
        }
        return false;
    }

    void OnTriggerEnter(Collider other)
    {
        TryStamp(other);
    }

    void OnTriggerStay(Collider other)
    {
        TryStamp(other);
    }

    void TryStamp(Collider other)
    {
        if (notepad == null || !grab.isSelected) return;
        if (Time.time - lastStamp < cooldown) return;

        NotepadPage page = other.GetComponentInParent<NotepadPage>();
        if (page == null) return;

        // only with the rubber flat on the page
        if (Vector3.Dot(face.up, page.transform.up) < 0.7f) return;

        if (notepad.TryStamp(page, face.position, face.forward))
        {
            lastStamp = Time.time;
            Vibrate();
        }
    }

    void Vibrate()
    {
        if (grab.interactorsSelecting.Count == 0) return;
        Transform hand = grab.interactorsSelecting[0].transform;
        HapticImpulsePlayer haptics = hand != null ? hand.GetComponentInParent<HapticImpulsePlayer>() : null;
        if (haptics != null) haptics.SendHapticImpulse(0.6f, 0.08f);
    }
}
