using UnityEngine;

// Keeps the player in the shop. The colliders of the door and windows stop only the joystick,
// not real steps with the headset, so when the head gets to the glass the whole rig is moved back.
// Untick this component to turn it off.
[DefaultExecutionOrder(1000)]   // after the locomotion moved the player
public class StayInShop : MonoBehaviour
{
    [Tooltip("World Z of the shop front (door and windows)")]
    public float frontZ = 3.98f;
    [Tooltip("How close to the glass the head can get, in meters")]
    public float headDistance = 0.18f;

    Transform head;
    Transform rig;
    CharacterController body;

    void LateUpdate()
    {
        if (head == null && !FindPlayer()) return;

        float over = head.position.z - (frontZ - headDistance);
        if (over <= 0f) return;

        // an enabled CharacterController would put the rig back where it was
        bool bodyOn = body != null && body.enabled;
        if (bodyOn) body.enabled = false;
        rig.position += Vector3.back * over;
        if (bodyOn) body.enabled = true;
    }

    bool FindPlayer()
    {
        Camera cam = Camera.main;
        if (cam == null) return false;
        head = cam.transform;
        body = cam.GetComponentInParent<CharacterController>();
        rig = body != null ? body.transform : head.root;
        return true;
    }
}
