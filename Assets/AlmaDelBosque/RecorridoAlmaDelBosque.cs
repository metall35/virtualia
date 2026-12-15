using UnityEngine;
using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace AlmaDelBosque
{
    [RequireComponent(typeof(CharacterController))]
    public class RecorridoAlmaDelBosque : MonoBehaviour
    {
        public Transform eyes;
        public float walkSpeed = 2.8f;
        public float sprintMultiplier = 1.8f;
        public float mouseSensitivity = 0.14f;
        public Vector3 spawnPosition = new Vector3(-13.4f, 0.06f, 0f);
        public float spawnYaw = 90f;

        [Header("Atajos de camara (teclas 1-6)")]
        public Vector3[] viewpoints;
        public Vector3[] viewTargets;

        private float pitch;
        private bool turning;
        private CharacterController walker;

        private void Start()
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

        private void Update()
        {
            if (walker == null || eyes == null) return;

            Vector2 move = Vector2.zero;
            float speed = walkSpeed;

            if (XRSettings.isDeviceActive)
            {
                var left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
                var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
                left.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxis, out move);
                right.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxis, out Vector2 stick);
                if (!turning && Mathf.Abs(stick.x) > 0.7f)
                    transform.RotateAround(eyes.position, Vector3.up, Mathf.Sign(stick.x) * 30f);
                turning = Mathf.Abs(stick.x) > 0.5f;

                var headDevice = InputDevices.GetDeviceAtXRNode(XRNode.Head);
                if (headDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.deviceRotation, out Quaternion headRot))
                    eyes.localRotation = headRot;
                Vector3 head = Vector3.zero;
                headDevice.TryGetFeatureValue(UnityEngine.XR.CommonUsages.devicePosition, out head);
                eyes.localPosition = head + Vector3.up * (head.y < 0.6f ? 1.63f : 0f);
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
                    transform.Rotate(0f, delta.x * mouseSensitivity, 0f);
                    pitch = Mathf.Clamp(pitch - delta.y * mouseSensitivity, -80f, 80f);
                    eyes.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                }

                if (kb != null)
                {
                    float h = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f)
                            - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
                    float v = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f)
                            - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
                    move = new Vector2(h, v);

                    if (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed)
                        speed *= sprintMultiplier;

                    if (kb.digit1Key.wasPressedThisFrame) TeleportTo(0);
                    if (kb.digit2Key.wasPressedThisFrame) TeleportTo(1);
                    if (kb.digit3Key.wasPressedThisFrame) TeleportTo(2);
                    if (kb.digit4Key.wasPressedThisFrame) TeleportTo(3);
                    if (kb.digit5Key.wasPressedThisFrame) TeleportTo(4);
                    if (kb.digit6Key.wasPressedThisFrame) TeleportTo(5);
                }
#elif ENABLE_LEGACY_INPUT_MANAGER
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
                if (Input.GetMouseButtonDown(0))
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
                if (Cursor.lockState == CursorLockMode.Locked)
                {
                    transform.Rotate(0f, Input.GetAxis("Mouse X") * 2.0f, 0f);
                    pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * 2.0f, -80f, 80f);
                    eyes.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                }
                move = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
                    speed *= sprintMultiplier;

                if (Input.GetKeyDown(KeyCode.Alpha1)) TeleportTo(0);
                if (Input.GetKeyDown(KeyCode.Alpha2)) TeleportTo(1);
                if (Input.GetKeyDown(KeyCode.Alpha3)) TeleportTo(2);
                if (Input.GetKeyDown(KeyCode.Alpha4)) TeleportTo(3);
                if (Input.GetKeyDown(KeyCode.Alpha5)) TeleportTo(4);
                if (Input.GetKeyDown(KeyCode.Alpha6)) TeleportTo(5);
#endif
            }

            Vector3 forward = Vector3.ProjectOnPlane(eyes.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.001f) forward = transform.forward;
            Vector3 rightDir = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 direction = forward * move.y + rightDir * move.x;
            walker.SimpleMove(Vector3.ClampMagnitude(direction, 1f) * speed);

            if (transform.position.y < -4f)
            {
                walker.enabled = false;
                transform.position = spawnPosition;
                transform.rotation = Quaternion.Euler(0f, spawnYaw, 0f);
                pitch = 0f;
                eyes.localRotation = Quaternion.identity;
                walker.enabled = true;
            }
        }

        public void TeleportTo(int index)
        {
            if (viewpoints == null || index < 0 || index >= viewpoints.Length) return;
            walker.enabled = false;
            transform.position = viewpoints[index];
            if (viewTargets != null && index < viewTargets.Length)
            {
                Vector3 eyePos = transform.position + Vector3.up * 1.63f;
                Vector3 toTarget = viewTargets[index] - eyePos;
                Vector3 flat = new Vector3(toTarget.x, 0f, toTarget.z);
                if (flat.sqrMagnitude > 0.001f)
                {
                    transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
                    pitch = Mathf.Clamp(-Mathf.Atan2(toTarget.y, flat.magnitude) * Mathf.Rad2Deg, -80f, 80f);
                    eyes.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                }
            }
            walker.enabled = true;
        }
    }
}
