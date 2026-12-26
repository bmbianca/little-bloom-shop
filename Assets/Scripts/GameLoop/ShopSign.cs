using System.Collections;
using UnityEngine;

// The OPEN / CLOSED sign on the door. Flips 180 degrees to show the other side.
// If it shows the wrong side, tick or untick "Shows Open In Scene".
public class ShopSign : MonoBehaviour
{
    public bool showsOpenInScene = true;   // the sign as it is placed in the scene is the one for an open shop (OPEN toward the street)
    public float flipDuration = 0.4f;
    [Tooltip("While it turns, the sign comes this far away from the door, so it does not go through the glass")]
    public float awayFromDoor = 0.17f;

    [Header("Sound (optional)")]
    public AudioClip flipSound;
    [Range(0f, 1f)]
    public float flipVolume = 0.8f;

    [Header("State (read only)")]
    public bool isOpen;

    Quaternion sceneRotation;
    Vector3 scenePosition;

    void Awake()
    {
        sceneRotation = transform.localRotation;
        scenePosition = transform.localPosition;
        isOpen = showsOpenInScene;
    }

    public void SetOpen(bool open, bool instant)
    {
        isOpen = open;
        Quaternion target = sceneRotation;
        if (open != showsOpenInScene) target = sceneRotation * Quaternion.Euler(0f, 180f, 0f);

        StopAllCoroutines();
        if (instant)
        {
            transform.localRotation = target;
            transform.localPosition = scenePosition;
        }
        else
        {
            if (flipSound != null) AudioSource.PlayClipAtPoint(flipSound, transform.position, flipVolume);
            StartCoroutine(Flip(target));
        }
    }

    IEnumerator Flip(Quaternion target)
    {
        Quaternion start = transform.localRotation;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / flipDuration;
            transform.localRotation = Quaternion.Slerp(start, target, Mathf.SmoothStep(0f, 1f, t));
            transform.localPosition = scenePosition + Vector3.back * (awayFromDoor * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t)));
            yield return null;
        }
        transform.localRotation = target;
        transform.localPosition = scenePosition;
    }
}
