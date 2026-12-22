using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// A photo from the instant camera: it slides out, develops slowly, and can be hung on the PhotoWall.
[RequireComponent(typeof(XRGrabInteractable))]
public class Polaroid : MonoBehaviour
{
    public Renderer picture;
    public TextMeshPro meaningText;
    public TextMeshPro flowersText;
    public TextMeshPro forText;

    [Header("Times (seconds)")]
    public float slideTime = 1.3f;
    public float developTime = 7f;

    [Header("Sliding out")]
    public float slideFrom = -0.038f;   // from the slot, along its blue arrow
    public float slideTo = 0.045f;

    XRGrabInteractable grab;
    Rigidbody body;
    Material pictureMaterial;
    Texture2D texture;
    Transform slot;
    float slotTime;

    public PhotoWall Wall { get; set; }   // the wall it hangs on now, or null
    public bool IsHeld { get { return grab.isSelected; } }

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        grab.throwOnDetach = false;
        grab.selectEntered.AddListener(OnGrab);
        grab.selectExited.AddListener(OnRelease);
    }

    void OnDestroy()
    {
        if (Wall != null) Wall.Free(this);
        if (pictureMaterial != null) Destroy(pictureMaterial);
        if (texture != null) Destroy(texture);
    }

    public void Print(Texture2D photo, string meaning, string flowers, string writtenFor, Transform cameraSlot)
    {
        texture = photo;
        pictureMaterial = picture.material;
        pictureMaterial.mainTexture = photo;
        meaningText.text = meaning;
        flowersText.text = flowers;
        forText.text = writtenFor;
        slot = cameraSlot;
        FollowSlot();
        StartCoroutine(Develop());
    }

    // from almost black to the full picture
    IEnumerator Develop()
    {
        Color dark = new Color(0.13f, 0.11f, 0.10f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / developTime)
        {
            pictureMaterial.color = Color.Lerp(dark, Color.white, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        pictureMaterial.color = Color.white;
    }

    void LateUpdate()
    {
        if (slot != null) FollowSlot();
    }

    // Until it is taken, the photo stays in the slot of the camera, picture up.
    void FollowSlot()
    {
        slotTime += Time.deltaTime;
        float out01 = Mathf.Clamp01(slotTime / slideTime);
        Vector3 position = slot.position + slot.forward * Mathf.Lerp(slideFrom, slideTo, out01);
        transform.SetPositionAndRotation(position, Quaternion.LookRotation(slot.up, slot.forward));
    }

    public void LeaveSlot()
    {
        if (slot == null) return;
        slot = null;
        body.isKinematic = false;
    }

    void OnGrab(SelectEnterEventArgs args)
    {
        slot = null;
        StopCoroutine("MoveTo");
        if (Wall != null) Wall.Free(this);
        Wall = null;
        Feedback.Play("paper_tear", transform.position, args.interactorObject.transform);
    }

    void OnRelease(SelectExitEventArgs args)
    {
        if (isActiveAndEnabled) StartCoroutine(AfterRelease());
    }

    IEnumerator AfterRelease()
    {
        yield return null;   // the grab gives the photo back first
        if (grab.isSelected) yield break;
        if (PhotoWall.TryHang(this)) yield break;
        body.isKinematic = false;
        body.useGravity = true;
    }

    // called by the wall
    public void Hang(Vector3 position, Quaternion rotation)
    {
        body.isKinematic = true;
        StartCoroutine("MoveTo", new Pose(position, rotation));
    }

    IEnumerator MoveTo(Pose target)
    {
        Vector3 fromPosition = transform.position;
        Quaternion fromRotation = transform.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.2f)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            transform.SetPositionAndRotation(Vector3.Lerp(fromPosition, target.position, k), Quaternion.Slerp(fromRotation, target.rotation, k));
            yield return null;
        }
        transform.SetPositionAndRotation(target.position, target.rotation);
        Feedback.Play("photo_pin", target.position);
    }
}
