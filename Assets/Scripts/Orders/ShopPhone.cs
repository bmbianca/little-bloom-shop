using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

// The pink phone on the main desk. The customers call to order their bouquets.
//
// - The GameLoop makes it ring. It rings until the player picks up the receiver (no timer).
// - The customer talks in the receiver.
// - Let go of the receiver anywhere: it goes back on the phone by itself (= hang up).
public class ShopPhone : MonoBehaviour
{
    [Header("Parts")]
    public PhoneReceiver receiver;

    [Header("Ringing")]
    public AudioClip ringSound;
    [Range(0f, 1f)] public float ringVolume = 0.25f;
    [Tooltip("How much the phone shakes while the bell is ringing (degrees)")]
    public float shakeAngle = 0.8f;
    [Tooltip("The bell is heard only in the first part of the sound, the rest is a pause (seconds)")]
    public float shakeTime = 1.7f;

    [Header("Voice")]
    [Range(0f, 1f)] public float voiceVolume = 0.5f;
    [Tooltip("Makes the voice louder than volume 1")]
    [Range(1f, 6f)] public float voiceBoost = 1.2f;

    [Header("Hang up")]
    public float returnTime = 0.3f;

    AudioSource ringSource;
    AudioSource voiceSource;
    Vector3 restPosition;
    Quaternion restRotation;
    Quaternion phoneRotation;
    bool ringing;
    Coroutine returning;

    public bool IsRinging { get { return ringing; } }
    public bool IsLifted { get { return receiver.isSelected; } }
    public bool IsTalking { get { return voiceSource.isPlaying; } }

    // how much of the order was said, 0..1
    public float TalkProgress
    {
        get { return voiceSource.clip != null ? Mathf.Clamp01(voiceSource.time / voiceSource.clip.length) : 1f; }
    }

    void Awake()
    {
        restPosition = receiver.transform.localPosition;
        restRotation = receiver.transform.localRotation;
        phoneRotation = transform.localRotation;

        ringSource = gameObject.AddComponent<AudioSource>();
        ringSource.playOnAwake = false;
        ringSource.loop = true;
        ringSource.clip = ringSound;
        ringSource.volume = ringVolume;
        ringSource.spatialBlend = 1f;
        ringSource.minDistance = 1.5f;
        ringSource.maxDistance = 15f;

        // the voice comes out of the receiver and sounds like an old phone line
        voiceSource = Voice.MakeSource(receiver.gameObject, voiceVolume);
        voiceSource.spatialBlend = 0.6f;   // a bit in both ears, so it is easy to understand
        voiceSource.minDistance = 1f;
        voiceSource.maxDistance = 4f;
        voiceSource.gameObject.AddComponent<AudioHighPassFilter>().cutoffFrequency = 300f;
        voiceSource.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 5000f;
        VoiceBoost.AddTo(voiceSource, voiceBoost);   // after the filters, they make it quieter

        receiver.selectEntered.AddListener(OnPickUp);
        receiver.selectExited.AddListener(OnLetGo);
    }

    void OnDestroy()
    {
        if (receiver == null) return;
        receiver.selectEntered.RemoveListener(OnPickUp);
        receiver.selectExited.RemoveListener(OnLetGo);
    }

    // ================= used by the GameLoop =================

    public void StartRinging()
    {
        if (ringing) return;
        ringing = true;
        if (ringSound != null) ringSource.Play();
    }

    public void StopRinging()
    {
        ringing = false;
        ringSource.Stop();
        transform.localRotation = phoneRotation;
    }

    public void Talk(AudioClip clip)
    {
        Voice.PlayOn(voiceSource, clip);
    }

    public void StopTalking()
    {
        voiceSource.Stop();
    }

    // ================= receiver =================

    void Update()
    {
        if (!ringing) return;

        bool bell = ringSource.isPlaying && ringSource.time < shakeTime;
        float angle = bell ? Mathf.Sin(Time.time * 70f) * shakeAngle : 0f;
        transform.localRotation = phoneRotation * Quaternion.Euler(0f, 0f, angle);
    }

    void OnPickUp(SelectEnterEventArgs args)
    {
        if (returning != null) StopCoroutine(returning);
        returning = null;
        Feedback.Play("phone_pick_up", receiver.transform.position, args.interactorObject.transform);
    }

    void OnLetGo(SelectExitEventArgs args)
    {
        StopTalking();
        if (isActiveAndEnabled) returning = StartCoroutine(PutBack());
    }

    IEnumerator PutBack()
    {
        yield return null;   // the grab gives the receiver back to the phone first

        Transform part = receiver.transform;
        part.SetParent(transform, true);
        Vector3 fromPosition = part.localPosition;
        Quaternion fromRotation = part.localRotation;

        float t = 0f;
        while (t < 1f)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / Mathf.Max(0.01f, returnTime));
            float k = Mathf.SmoothStep(0f, 1f, t);
            // it comes down from above, not through the phone
            Vector3 lift = Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.05f;
            part.localPosition = Vector3.Lerp(fromPosition, restPosition, k) + lift;
            part.localRotation = Quaternion.Slerp(fromRotation, restRotation, k);
            yield return null;
        }

        returning = null;
        Feedback.Play("phone_hang_up", part.position);
    }
}
