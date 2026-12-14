using UnityEngine;
using UnityEngine.InputSystem;

namespace BugOut.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class BugOutFirstPersonWalker : MonoBehaviour
    {
        [Header("Movement Feel (Snappy Stealth-Parkour)")]
        public float walkSpeed = 5.4f;
        public float sprintSpeed = 8.6f;
        public float crouchSpeed = 3.0f;
        public float slideStartSpeed = 10.8f;
        public float slideDuration = 0.65f;
        public float groundAccel = 18f;
        public float groundDecel = 16f;
        public float airAccel = 5.5f;
        public float jumpHeight = 1.35f;
        public float gravity = -26f;

        [Header("Capsule & Eye Metrics (Matches GDD Table)")]
        public float standHeight = 1.80f;
        public float crouchHeight = 1.00f;
        public float slideHeight = 0.55f;
        public float standEyeY = 1.65f;
        public float crouchEyeY = 0.85f;
        public float slideEyeY = 0.45f;

        [Header("Look, Head-Bob & Q/E Corner Lean")]
        public Transform cameraPivot;
        public float mouseSensitivity = 0.22f;
        public float leanOffset = 0.40f;
        public float leanAngle = 10f;
        public float bobFrequency = 9.5f;
        public float bobAmplitude = 0.032f;

        public bool InputLocked { get; private set; }
        public int LastRelockFrame { get; private set; } = -1;

        private CharacterController _cc;
        private Camera _cam;
        private float _pitch;
        private Vector3 _horizVelocity;
        private float _verticalVel;
        private float _slideTimer;
        private Vector3 _slideDir;
        private float _coyoteTimer;
        private float _jumpBufferTimer;
        private bool _wasGrounded = true;
        private float _landingDip;
        private float _bobTimer;
        private float _baseFov = 72f;
        private float _currentEyeY;
        private float _currentLeanX;
        private float _currentRoll;

        private bool _hasCameraFocus;
        private Vector3 _focusWorldPos;
        private Quaternion _focusWorldRot;

        public void SetInputLocked(bool locked, bool unlockCursor = true)
        {
            InputLocked = locked;
            if (locked && unlockCursor)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (!locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                LastRelockFrame = Time.frameCount;
            }
        }

        public void SetCameraFocus(Vector3 worldPos, Quaternion worldRot)
        {
            _hasCameraFocus = true;
            _focusWorldPos = worldPos;
            _focusWorldRot = worldRot;
        }

        public void ClearCameraFocus()
        {
            _hasCameraFocus = false;
        }

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (cameraPivot == null)
            {
                Camera childCam = GetComponentInChildren<Camera>();
                if (childCam != null) cameraPivot = childCam.transform;
            }
            if (cameraPivot != null)
            {
                _cam = cameraPivot.GetComponent<Camera>();
                if (_cam != null)
                {
                    _cam.fieldOfView = _baseFov;
                }
            }
            _currentEyeY = standEyeY;
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void Update()
        {
            if (InputLocked)
            {
                if (_hasCameraFocus && cameraPivot != null)
                {
                    cameraPivot.position = Vector3.Lerp(cameraPivot.position, _focusWorldPos, Time.deltaTime * 8f);
                    cameraPivot.rotation = Quaternion.Slerp(cameraPivot.rotation, _focusWorldRot, Time.deltaTime * 8f);
                }
                return;
            }

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;

            if (kb.escapeKey.wasPressedThisFrame)
            {
                bool locked = Cursor.lockState == CursorLockMode.Locked;
                Cursor.lockState = locked ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = locked;
            }
            if (mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                LastRelockFrame = Time.frameCount;
            }

            // 1. Snappy Mouse Look
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 delta = mouse.delta.ReadValue() * mouseSensitivity;
                transform.Rotate(Vector3.up * delta.x);
                _pitch = Mathf.Clamp(_pitch - delta.y, -85f, 85f);
            }

            // 2. Movement Input
            Vector2 moveInput = Vector2.zero;
            if (kb.wKey.isPressed) moveInput.y += 1f;
            if (kb.sKey.isPressed) moveInput.y -= 1f;
            if (kb.dKey.isPressed) moveInput.x += 1f;
            if (kb.aKey.isPressed) moveInput.x -= 1f;
            if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();

            bool wantsCrouch = kb.leftCtrlKey.isPressed || kb.cKey.isPressed;
            bool crouchJustPressed = kb.leftCtrlKey.wasPressedThisFrame || kb.cKey.wasPressedThisFrame;
            bool wantsSprint = kb.leftShiftKey.isPressed && moveInput.y > 0.1f;

            // Coyote time & jump buffer
            if (_cc.isGrounded)
            {
                if (!_wasGrounded && _verticalVel < -6f) _landingDip = -0.11f;
                _coyoteTimer = 0.12f;
            }
            else
            {
                _coyoteTimer -= Time.deltaTime;
            }
            _wasGrounded = _cc.isGrounded;

            if (kb.spaceKey.wasPressedThisFrame) _jumpBufferTimer = 0.12f;
            else _jumpBufferTimer -= Time.deltaTime;

            // Trigger Kinetic Slide when pressing Crouch while Sprinting
            if (_cc.isGrounded && wantsSprint && crouchJustPressed)
            {
                _slideTimer = slideDuration;
                _slideDir = (transform.right * moveInput.x + transform.forward * moveInput.y).normalized;
                if (_slideDir.sqrMagnitude < 0.01f) _slideDir = transform.forward;
            }
            if (!wantsCrouch) _slideTimer = 0f;
            if (_slideTimer > 0f) _slideTimer -= Time.deltaTime;

            bool isSliding = _slideTimer > 0f;
            bool isCrouching = wantsCrouch && !isSliding;

            // Ceiling check before standing up
            if (!isCrouching && !isSliding && _cc.height < standHeight - 0.1f)
            {
                if (Physics.SphereCast(transform.position + Vector3.up * 0.5f, 0.28f, Vector3.up, out _, standHeight - 0.55f))
                {
                    isCrouching = true;
                }
            }

            // 3. Smooth Capsule & Eye Lerp
            float targetH = isSliding ? slideHeight : (isCrouching ? crouchHeight : standHeight);
            float targetEye = isSliding ? slideEyeY : (isCrouching ? crouchEyeY : standEyeY);
            _cc.height = Mathf.Lerp(_cc.height, targetH, Time.deltaTime * 16f);
            _cc.center = new Vector3(0f, _cc.height * 0.5f, 0f);
            _currentEyeY = Mathf.Lerp(_currentEyeY, targetEye, Time.deltaTime * 16f);

            // 4. Snappy Acceleration, Slide Momentum Decay & Jump
            Vector3 desiredHoriz;
            if (isSliding)
            {
                float slideFrac = Mathf.Clamp01(_slideTimer / slideDuration);
                float curSlideSpeed = Mathf.Lerp(crouchSpeed, slideStartSpeed, slideFrac);
                desiredHoriz = _slideDir * curSlideSpeed;
                _horizVelocity = Vector3.Lerp(_horizVelocity, desiredHoriz, Time.deltaTime * 20f);
            }
            else
            {
                float maxSpeed = isCrouching ? crouchSpeed : (wantsSprint ? sprintSpeed : walkSpeed);
                Vector3 wishDir = transform.right * moveInput.x + transform.forward * moveInput.y;
                desiredHoriz = wishDir * maxSpeed;
                float rate = _cc.isGrounded ? (moveInput.sqrMagnitude > 0.01f ? groundAccel : groundDecel) : airAccel;
                _horizVelocity = Vector3.Lerp(_horizVelocity, desiredHoriz, Time.deltaTime * rate);
            }

            if (_cc.isGrounded && _verticalVel < 0f) _verticalVel = -2.5f;
            if (_coyoteTimer > 0f && _jumpBufferTimer > 0f && !isCrouching)
            {
                _verticalVel = Mathf.Sqrt(jumpHeight * -2f * gravity);
                _coyoteTimer = 0f;
                _jumpBufferTimer = 0f;
                _slideTimer = 0f;
            }
            _verticalVel += gravity * Time.deltaTime;

            _cc.Move((_horizVelocity + Vector3.up * _verticalVel) * Time.deltaTime);

            // 5. Head-Bob, Landing Dip, Q/E Lean & Dynamic FOV
            float horizSpeed = _horizVelocity.magnitude;
            float bobY = 0f;
            float bobX = 0f;
            if (_cc.isGrounded && !isSliding && horizSpeed > 0.6f)
            {
                float speedScale = horizSpeed / walkSpeed;
                _bobTimer += Time.deltaTime * bobFrequency * Mathf.Clamp(speedScale, 0.7f, 1.45f);
                float amp = bobAmplitude * (isCrouching ? 0.55f : Mathf.Clamp(speedScale, 0.6f, 1.35f));
                bobY = Mathf.Sin(_bobTimer * 2f) * amp;
                bobX = Mathf.Cos(_bobTimer) * amp * 0.65f;
            }
            _landingDip = Mathf.Lerp(_landingDip, 0f, Time.deltaTime * 11f);

            float leanInput = 0f;
            if (kb.qKey.isPressed) leanInput -= 1f;
            if (kb.eKey.isPressed) leanInput += 1f;

            float desiredLeanX = leanInput * leanOffset;
            if (Mathf.Abs(desiredLeanX) > 0.01f)
            {
                Vector3 origin = transform.position + Vector3.up * _currentEyeY;
                Vector3 dir = transform.right * Mathf.Sign(desiredLeanX);
                if (Physics.SphereCast(origin, 0.18f, dir, out RaycastHit hit, Mathf.Abs(desiredLeanX) + 0.12f))
                {
                    desiredLeanX = Mathf.Sign(desiredLeanX) * Mathf.Max(0f, hit.distance - 0.14f);
                }
            }

            _currentLeanX = Mathf.Lerp(_currentLeanX, desiredLeanX, Time.deltaTime * 14f);
            float strafeTilt = -moveInput.x * 1.4f;
            float targetRoll = (-leanInput * leanAngle) + strafeTilt + (isSliding ? 7.5f : 0f);
            _currentRoll = Mathf.Lerp(_currentRoll, targetRoll, Time.deltaTime * 13f);

            if (cameraPivot != null)
            {
                cameraPivot.localPosition = new Vector3(_currentLeanX + bobX, _currentEyeY + bobY + _landingDip, 0f);
                cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, _currentRoll);
            }

            if (_cam != null)
            {
                float targetFov = _baseFov + (isSliding ? 12f : (wantsSprint && horizSpeed > walkSpeed + 0.5f ? 7f : 0f));
                _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, Time.deltaTime * 10f);
            }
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
