using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// The receiver of the ShopPhone: an object to grab that stands up in the hand,
// with the speaker side toward the palm (= toward the face when it is at the ear).
// The attach transform is turned for the left or the right hand just before the grab.
public class PhoneReceiver : XRGrabInteractable
{
    protected override void OnSelectEntering(SelectEnterEventArgs args)
    {
        if (attachTransform != null)
        {
            bool left = args.interactorObject.handedness == InteractorHandedness.Left;
            Vector3 forward = left ? Vector3.back : Vector3.forward;
            Vector3 up = left ? Vector3.left : Vector3.right;
            attachTransform.localRotation = Quaternion.Inverse(Quaternion.LookRotation(forward, up));
        }
        base.OnSelectEntering(args);
    }
}
