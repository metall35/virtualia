using UnityEngine;
using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(CharacterController))]
public class Recorrido : MonoBehaviour
{
    public Transform eyes;
    float pitch;
    bool turning;
    CharacterController walker;

    void Start()
    {
        walker = GetComponent<CharacterController>();
        if (eyes == null)
        {
            var cam = GetComponentInChildren<Camera>();
            if (cam != null) eyes = cam.transform;
        }
        if (!XRSettings.isDeviceActive)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    void Update()
    {
        if (walker == null || eyes == null) return;
        Vector2 move = Vector2.zero;

        if (XRSettings.isDeviceActive)
        {
            var left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            left.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxis, out move);
            right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxis, out Vector2 stick);
            if (!turning && Mathf.Abs(stick.x) > .7f)
                transform.RotateAround(eyes.position, Vector3.up, Mathf.Sign(stick.x) * 30);
            turning = Mathf.Abs(stick.x) > .5f;
            var headDevice = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (headDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation, out Quaternion headRot))
                eyes.localRotation = headRot;
            Vector3 head = Vector3.zero;
            headDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.devicePosition, out head);
            eyes.localPosition = head + Vector3.up * (head.y < .6f ? 1.63f : 0);
        }
        else
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 delta = mouse.delta.ReadValue();
                transform.Rotate(0, delta.x * 0.14f, 0);
                pitch = Mathf.Clamp(pitch - delta.y * 0.14f, -80, 80);
                eyes.localRotation = Quaternion.Euler(pitch, 0, 0);
            }
            if (kb != null)
            {
                float h = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f)
                        - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
                float v = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f)
                        - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
                move = new Vector2(h, v);
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Escape)) Cursor.lockState = CursorLockMode.None;
            if (Input.GetMouseButtonDown(0)) Cursor.lockState = CursorLockMode.Locked;
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                transform.Rotate(0, Input.GetAxis("Mouse X") * 2, 0);
                pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * 2, -80, 80);
                eyes.localRotation = Quaternion.Euler(pitch, 0, 0);
            }
            move = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
        }

        Vector3 forward = Vector3.ProjectOnPlane(eyes.forward, Vector3.up).normalized;
        Vector3 direction = forward * move.y + Vector3.Cross(Vector3.up, forward) * move.x;
        walker.SimpleMove(Vector3.ClampMagnitude(direction, 1) * 2.4f);
        if (transform.position.y < -3)
        {
            walker.enabled = false;
            transform.position = new Vector3(-1.8f, .08f, -11);
            walker.enabled = true;
        }
    }
}
