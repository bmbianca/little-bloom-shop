using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// An object with one place for the left hand and another one for the right hand.
public class HandedGrab : XRGrabInteractable
{
    public Transform leftGrip;
    public Transform rightGrip;

    protected override void OnSelectEntering(SelectEnterEventArgs args)
    {
        bool left = args.interactorObject.handedness == InteractorHandedness.Left;
        attachTransform = left ? leftGrip : rightGrip;
        base.OnSelectEntering(args);
    }
}
