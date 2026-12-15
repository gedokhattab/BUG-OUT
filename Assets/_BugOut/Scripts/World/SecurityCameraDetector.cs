using BugOut.UI;
using UnityEngine;

namespace BugOut.World
{
    /// <summary>
    /// Adds range, FOV cone, and line-of-sight player detection to sweeping security cameras.
    /// </summary>
    [RequireComponent(typeof(VisionConeDetector))]
    public class SecurityCameraDetector : MonoBehaviour
    {
        public string cameraLabel = "SECURITY CAM";
        public float detectionRange = 8.0f;
        public float fieldOfView = 48f;
        public float downwardTiltDeg = 42f;
        public float buildUpSeconds = 0.75f;

        private VisionConeDetector _detector;
        private CameraSweepPreview _sweep;
        private Transform _eyeOrigin;

        private void Awake()
        {
            _sweep = GetComponent<CameraSweepPreview>();
            _detector = GetComponent<VisionConeDetector>();
            if (_detector == null) _detector = gameObject.AddComponent<VisionConeDetector>();

            Transform pivot = _sweep != null && _sweep.yawPivot != null
                ? _sweep.yawPivot
                : (transform.Find("Yaw_Pivot") ?? transform);

            var existingEye = pivot.Find("Camera_EyeOrigin");
            if (existingEye != null)
            {
                _eyeOrigin = existingEye;
            }
            else
            {
                var eyeGo = new GameObject("Camera_EyeOrigin");
                eyeGo.transform.SetParent(pivot, false);
                eyeGo.transform.localPosition = new Vector3(0f, -0.05f, 0.15f);
                eyeGo.transform.localRotation = Quaternion.Euler(downwardTiltDeg, 0f, 0f);
                _eyeOrigin = eyeGo.transform;
            }

            _detector.eyeOrigin = _eyeOrigin;
            _detector.detectionRange = detectionRange;
            _detector.fieldOfView = fieldOfView;
            _detector.buildUpSeconds = buildUpSeconds;
            _detector.idleColor = new Color(0f, 0.94f, 1f, 1f);
            _detector.warnColor = new Color(1f, 0.6f, 0f, 1f);
            _detector.alertColor = new Color(1f, 0f, 0.3f, 1f);
        }

        private void Update()
        {
            if (_detector == null) return;
            if (_detector.Evaluate(out _))
            {
                StealthAlertHUD.EnsureInstance().ReportDetection(
                    cameraLabel.ToUpperInvariant(),
                    "Unauthorized movement spotted inside camera sweep cone.");
            }
        }
    }
}
