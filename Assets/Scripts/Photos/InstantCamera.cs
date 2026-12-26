using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// The instant camera on the wrapping table.
//
// - Pick it up (Grip): the small screen on the back shows what the lens sees.
// - Press the Trigger: flash, and the photo slides out of the slot and develops.
// - What the flowers mean is written under the picture.
// - If the camera falls on the floor, it comes back to its place.
[RequireComponent(typeof(XRGrabInteractable))]
public class InstantCamera : MonoBehaviour
{
    [Header("Parts")]
    public Camera lens;
    public Renderer screen;
    public Light flash;
    [Tooltip("Where the photo comes out (blue arrow = out)")]
    public Transform slot;
    public Polaroid photoPrefab;
    public GameLoop gameLoop;

    [Header("Screen")]
    public int screenSize = 192;
    public float screenFps = 12f;      // the lens is not drawn every frame, to keep the game fast

    [Header("Photo")]
    public int photoSize = 512;
    public float cooldown = 1.8f;
    public float maxDistance = 2.5f;   // flowers farther than this are not written on the photo

    XRGrabInteractable grab;
    Rigidbody body;
    RenderTexture screenTexture;
    Material screenMaterial;
    float nextScreen;
    float lastShot = -10f;
    Polaroid photoInSlot;
    OrderData lastOrder;

    Vector3 homePosition;
    Quaternion homeRotation;
    float timeOnFloor;

    void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        body = GetComponent<Rigidbody>();
        grab.activated.AddListener(OnTrigger);

        lens.enabled = false;   // it is drawn only when it is needed
        flash.enabled = false;

        screenTexture = new RenderTexture(screenSize, screenSize, 16);
        screenMaterial = screen.material;
        screenMaterial.color = Color.black;
        homePosition = transform.position;
        homeRotation = transform.rotation;
    }

    void OnDestroy()
    {
        if (grab != null) grab.activated.RemoveListener(OnTrigger);
        if (screenTexture != null) screenTexture.Release();
        if (screenMaterial != null) Destroy(screenMaterial);
    }

    // used by the guide: was there already a photo for this order?
    public bool HasPhotoOf(OrderData order)
    {
        return order != null && lastOrder == order;
    }

    void Update()
    {
        bool held = grab.isSelected;
        screenMaterial.color = held ? Color.white : Color.black;
        if (held)
        {
            screenMaterial.mainTexture = screenTexture;
            timeOnFloor = 0f;
            if (Time.time >= nextScreen)
            {
                nextScreen = Time.time + 1f / screenFps;
                lens.targetTexture = screenTexture;
                lens.Render();
            }
            return;
        }

        // on the floor or in the bin: back to the table after a moment
        timeOnFloor = transform.position.y < 0.6f ? timeOnFloor + Time.deltaTime : 0f;
        if (timeOnFloor > 2f)
        {
            timeOnFloor = 0f;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(homePosition, homeRotation);
        }
    }

    void OnTrigger(ActivateEventArgs args)
    {
        TakePhoto(args.interactorObject != null ? args.interactorObject.transform : null);
    }

    public Polaroid TakePhoto(Transform hand)
    {
        if (Time.time - lastShot < cooldown) return null;
        lastShot = Time.time;

        // the last photo is still in the slot: it falls out
        if (photoInSlot != null) photoInSlot.LeaveSlot();

        Texture2D picture = DrawPicture();
        string meaning, flowers;
        ReadFlowers(out meaning, out flowers);

        photoInSlot = Instantiate(photoPrefab, slot.position, slot.rotation);
        photoInSlot.Print(picture, meaning, flowers, WrittenFor(), slot);

        Feedback.Play("camera_shutter", transform.position, hand);
        StartCoroutine(Flash());
        return photoInSlot;
    }

    // One picture with the flash on.
    Texture2D DrawPicture()
    {
        RenderTexture target = RenderTexture.GetTemporary(photoSize, photoSize, 24, RenderTextureFormat.ARGB32);
        flash.enabled = true;
        lens.targetTexture = target;
        lens.Render();
        flash.enabled = false;

        RenderTexture before = RenderTexture.active;
        RenderTexture.active = target;
        Texture2D picture = new Texture2D(photoSize, photoSize, TextureFormat.RGB24, true);
        picture.ReadPixels(new Rect(0, 0, photoSize, photoSize), 0, 0);
        picture.Apply(true, true);
        RenderTexture.active = before;

        lens.targetTexture = screenTexture;
        RenderTexture.ReleaseTemporary(target);
        return picture;
    }

    IEnumerator Flash()
    {
        flash.enabled = true;
        yield return new WaitForSeconds(0.08f);
        flash.enabled = false;
    }

    // ================= the text under the picture =================

    // The meaning of the flowers in the picture: the bouquet first, or the flower in the middle.
    void ReadFlowers(out string meaning, out string names)
    {
        List<FlowerItem> seen = new List<FlowerItem>();
        Bouquet bouquet = gameLoop != null && gameLoop.station != null ? gameLoop.station.bouquet : null;
        if (bouquet != null)
        {
            bool inPicture = false;
            for (int i = 0; i < bouquet.flowers.Count; i++)
            {
                FlowerItem flower = bouquet.flowers[i];
                if (flower == null) continue;
                seen.Add(flower);
                if (IsInPicture(flower, 0.02f)) inPicture = true;
            }
            if (inPicture && gameLoop.state == GameLoop.State.Working && bouquet.isTied) lastOrder = gameLoop.CurrentOrder;
            if (!inPicture) seen.Clear();
        }
        if (seen.Count == 0)
        {
            FlowerItem closest = ClosestFlower();
            if (closest != null) seen.Add(closest);
        }

        // at most two kinds of flowers fit on the paper; the plants between them only if there is nothing else
        List<string> meanings = new List<string>();
        List<string> kinds = new List<string>();
        for (int pass = 0; pass < 2 && kinds.Count == 0; pass++)
        {
            for (int i = 0; i < seen.Count && kinds.Count < 2; i++)
            {
                if (seen[i].isFiller != (pass == 1)) continue;
                string kind = seen[i].colorName + " " + seen[i].flowerName;
                if (kinds.Contains(kind)) continue;
                kinds.Add(kind);

                string first = seen[i].meaning.Split(',')[0].Trim();
                if (first != "" && !meanings.Contains(first)) meanings.Add(first);
            }
        }

        names = string.Join(" & ", kinds);
        meaning = meanings.Count > 0 ? string.Join(" & ", meanings) : "Little Bloom Shop";
    }

    string WrittenFor()
    {
        if (gameLoop == null) return "";
        string day = "day " + Mathf.Max(1, gameLoop.day);
        bool working = gameLoop.state == GameLoop.State.Working && gameLoop.CurrentOrder != null;
        return working ? "for " + gameLoop.CurrentOrder.clientName + ", " + day : day;
    }

    FlowerItem ClosestFlower()
    {
        FlowerItem best = null;
        float bestDistance = maxDistance;
        foreach (FlowerItem flower in FindObjectsByType<FlowerItem>(FindObjectsSortMode.None))
        {
            float distance = Vector3.Distance(lens.transform.position, flower.HeadCenter());
            if (distance >= bestDistance || !IsInPicture(flower, 0.2f)) continue;
            best = flower;
            bestDistance = distance;
        }
        return best;
    }

    // border = how far from the edge of the picture (0..0.5)
    bool IsInPicture(FlowerItem flower, float border)
    {
        Vector3 p = lens.WorldToViewportPoint(flower.HeadCenter());
        return p.z > 0f && p.z < maxDistance && p.x > border && p.x < 1f - border && p.y > border && p.y < 1f - border;
    }
}
