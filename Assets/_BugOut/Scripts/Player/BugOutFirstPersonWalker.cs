using UnityEngine;
using UnityEngine.InputSystem;

namespace BugOut.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class BugOutFirstPersonWalker : MonoBehaviour
    {
        [Header("Movement")]
        public float walkSpeed = 5.4f, sprintSpeed = 8.6f, crouchSpeed = 3.0f;
        public float groundAccel = 18f, groundDecel = 16f, airAccel = 5.5f;
        public float jumpHeight = 1.35f, gravity = -26f;

        [Header("Capsule & Eye Metrics")]
        public float standHeight = 1.80f, crouchHeight = 1.00f;
        public float standEyeY = 1.65f, crouchEyeY = 0.85f;

        [Header("Look, Head-Bob & Q/E Lean")]
        public Transform cameraPivot;
        public float mouseSensitivity = 0.22f, leanOffset = 0.40f, leanAngle = 10f;
        public float bobFrequency = 9.5f, bobAmplitude = 0.032f;

        public bool InputLocked { get; private set; }
        public int LastRelockFrame { get; private set; } = -1;

        private CharacterController _cc;
        private Camera _cam;
        private Vector3 _horizVel, _focusPos;
        private Quaternion _focusRot;
        private float _pitch, _vertVel, _landingDip, _bobTimer, _eyeY, _leanX, _roll;
        private bool _wasGrounded = true, _hasFocus;
        private const float BaseFov = 72f;

        public void SetInputLocked(bool locked, bool unlockCursor = true)
        {
            InputLocked = locked;
            if (locked && unlockCursor) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            else if (!locked) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; LastRelockFrame = Time.frameCount; }
        }

        public void SetCameraFocus(Vector3 worldPos, Quaternion worldRot) { _hasFocus = true; _focusPos = worldPos; _focusRot = worldRot; }
        public void ClearCameraFocus() => _hasFocus = false;

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (cameraPivot == null) { var c = GetComponentInChildren<Camera>(); if (c != null) cameraPivot = c.transform; }
            if (cameraPivot != null) { _cam = cameraPivot.GetComponent<Camera>(); if (_cam != null) _cam.fieldOfView = BaseFov; }
            _eyeY = standEyeY;
        }

        private void Start()
        {
            if (!InputLocked) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (InputLocked)
            {
                if (_hasFocus && cameraPivot != null)
                {
                    cameraPivot.position = Vector3.Lerp(cameraPivot.position, _focusPos, dt * 8f);
                    cameraPivot.rotation = Quaternion.Slerp(cameraPivot.rotation, _focusRot, dt * 8f);
                }
                return;
            }

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;

            if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                LastRelockFrame = Time.frameCount;
            }

            // 1. Mouse Look
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 delta = mouse.delta.ReadValue() * mouseSensitivity;
                transform.Rotate(Vector3.up * delta.x);
                _pitch = Mathf.Clamp(_pitch - delta.y, -85f, 85f);
            }

            // 2. Movement & Crouch Input
            Vector2 move = new Vector2((kb.dKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed ? 1f : 0f),
                                       (kb.wKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed ? 1f : 0f));
            if (move.sqrMagnitude > 1f) move.Normalize();

            bool crouch = kb.leftCtrlKey.isPressed || kb.cKey.isPressed;
            bool sprint = kb.leftShiftKey.isPressed && move.y > 0.1f;
            if (!crouch && _cc.height < standHeight - 0.1f &&
                Physics.SphereCast(transform.position + Vector3.up * 0.5f, 0.28f, Vector3.up, out _, standHeight - 0.55f))
                crouch = true;

            // 3. Capsule & Eye Height
            _cc.height = Mathf.Lerp(_cc.height, crouch ? crouchHeight : standHeight, dt * 16f);
            _cc.center = new Vector3(0f, _cc.height * 0.5f, 0f);
            _eyeY = Mathf.Lerp(_eyeY, crouch ? crouchEyeY : standEyeY, dt * 16f);

            // 4. Horizontal Velocity & Jump
            float maxSpeed = crouch ? crouchSpeed : (sprint ? sprintSpeed : walkSpeed);
            Vector3 wish = (transform.right * move.x + transform.forward * move.y) * maxSpeed;
            float rate = _cc.isGrounded ? (move.sqrMagnitude > 0.01f ? groundAccel : groundDecel) : airAccel;
            _horizVel = Vector3.Lerp(_horizVel, wish, dt * rate);

            if (_cc.isGrounded)
            {
                if (!_wasGrounded && _vertVel < -6f) _landingDip = -0.11f;
                if (_vertVel < 0f) _vertVel = -2.5f;
                if (kb.spaceKey.wasPressedThisFrame && !crouch) _vertVel = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }
            _wasGrounded = _cc.isGrounded;
            _vertVel += gravity * dt;
            _cc.Move((_horizVel + Vector3.up * _vertVel) * dt);

            // 5. Head-Bob, Landing Dip, Q/E Lean & Sprint FOV
            float speed = _horizVel.magnitude, bobY = 0f, bobX = 0f;
            if (_cc.isGrounded && speed > 0.6f)
            {
                float scale = speed / walkSpeed;
                _bobTimer += dt * bobFrequency * Mathf.Clamp(scale, 0.7f, 1.45f);
                float amp = bobAmplitude * (crouch ? 0.55f : Mathf.Clamp(scale, 0.6f, 1.35f));
                bobY = Mathf.Sin(_bobTimer * 2f) * amp;
                bobX = Mathf.Cos(_bobTimer) * amp * 0.65f;
            }
            _landingDip = Mathf.Lerp(_landingDip, 0f, dt * 11f);

            float leanIn = (kb.eKey.isPressed ? 1f : 0f) - (kb.qKey.isPressed ? 1f : 0f);
            float wantLean = leanIn * leanOffset;
            if (Mathf.Abs(wantLean) > 0.01f && Physics.SphereCast(transform.position + Vector3.up * _eyeY, 0.18f,
                transform.right * Mathf.Sign(wantLean), out RaycastHit hit, Mathf.Abs(wantLean) + 0.12f))
                wantLean = Mathf.Sign(wantLean) * Mathf.Max(0f, hit.distance - 0.14f);

            _leanX = Mathf.Lerp(_leanX, wantLean, dt * 14f);
            _roll = Mathf.Lerp(_roll, -leanIn * leanAngle - move.x * 1.4f, dt * 13f);

            if (cameraPivot != null)
            {
                cameraPivot.localPosition = new Vector3(_leanX + bobX, _eyeY + bobY + _landingDip, 0f);
                cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, _roll);
            }
            if (_cam != null)
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, BaseFov + (sprint && speed > walkSpeed + 0.5f ? 7f : 0f), dt * 10f);
        }

        private void OnGUI()
        {
            if (InputLocked || Cursor.lockState != CursorLockMode.Locked) return;
            Color prev = GUI.color;
            GUI.color = new Color(0f, 0.94f, 1f, 0.85f);
            GUI.DrawTexture(new Rect(Screen.width * 0.5f - 2f, Screen.height * 0.5f - 2f, 4f, 4f), Texture2D.whiteTexture);
            GUI.color = prev;
        }
    }
}
