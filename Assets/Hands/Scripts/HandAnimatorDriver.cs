using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Citeste valorile analogice de grip si trigger de pe controller
// si le trimite catre Animator (parametrii float Grip si Trigger).
public class HandAnimatorDriver : MonoBehaviour
{
    [Header("Input (din XRI Default Input Actions)")]
    public InputActionProperty gripAction;      // Select Value
    public InputActionProperty triggerAction;   // Activate Value

    [Header("Animatie")]
    public Animator animator;
    public float smoothing = 15f;
    [Tooltip("Pastreaza mana inchisa cat timp interactor-ul tine un obiect (util in modul Toggle din XR Device Simulator).")]
    public bool holdGripWhileSelecting = true;
    public XRBaseInputInteractor selectionInteractor;
    public bool logValues = false;   // bifati pentru test

    static readonly int GripId = Animator.StringToHash("Grip");
    static readonly int TriggerId = Animator.StringToHash("Trigger");

    float grip, trigger;
    public float GripValue { get { return grip; } }         // used by HandFit
    public float TriggerValue { get { return trigger; } }

    void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (selectionInteractor == null && transform.parent != null)
            selectionInteractor = transform.parent.GetComponentInChildren<NearFarInteractor>(true);
    }

    void OnEnable()
    {
        if (gripAction.reference == null)
            gripAction.action?.Enable();
        if (triggerAction.reference == null)
            triggerAction.action?.Enable();
    }

    void Start()
    {
        if (gripAction.action != null && !gripAction.action.enabled)
            gripAction.action.Enable();
        if (triggerAction.action != null && !triggerAction.action.enabled)
            triggerAction.action.Enable();
    }

    void OnDisable()
    {
        if (gripAction.reference == null)
            gripAction.action?.Disable();
        if (triggerAction.reference == null)
            triggerAction.action?.Disable();
    }

    void Reset()
    {
        animator = GetComponentInChildren<Animator>();
    }

    void Update()
    {
        float g = gripAction.action != null ? gripAction.action.ReadValue<float>() : 0f;
        float t = triggerAction.action != null ? triggerAction.action.ReadValue<float>() : 0f;

        if (holdGripWhileSelecting && selectionInteractor != null && selectionInteractor.hasSelection)
            g = Mathf.Max(g, 1f);

        float blend = Mathf.Clamp01(Time.deltaTime * smoothing);
        grip = Mathf.Lerp(grip, g, blend);
        trigger = Mathf.Lerp(trigger, t, blend);

        if (logValues) Debug.Log($"{name}: grip={grip:F2} trigger={trigger:F2}");

        if (animator != null && animator.enabled && animator.runtimeAnimatorController != null)
        {
            animator.SetFloat(GripId, grip);
            animator.SetFloat(TriggerId, trigger);
        }
    }
}
