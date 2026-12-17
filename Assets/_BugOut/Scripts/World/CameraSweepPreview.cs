using BugOut.UI;
using UnityEngine;

namespace BugOut.World
{
    /// <summary>
    /// Sweeps ceiling security cameras and runs VisionConeDetector (+1.0 Heat on spot).
    /// </summary>
    public class CameraSweepPreview : MonoBehaviour
    {
        public Transform yawPivot;
        public float sweepAngle = 38f, sweepSpeed = 0.65f, phaseOffset, detectionRange = 11.5f, fieldOfView = 54f, downwardTiltDeg = 42f, buildUpSeconds = 0.75f;
        public string cameraLabel = "SECURITY CAM";

        private Quaternion _initialLocalRot;
        private VisionConeDetector _detector;

        private void Start()
        {
            if (yawPivot == null) yawPivot = transform.Find("Yaw_Pivot");
            if (yawPivot != null) _initialLocalRot = yawPivot.localRotation;
            EnsureDetector();
        }

        public VisionConeDetector EnsureDetector()
        {
            if (_detector != null) return _detector;
            _detector = GetComponent<VisionConeDetector>();
            if (_detector == null) _detector = gameObject.AddComponent<VisionConeDetector>();
            Transform pivot = yawPivot != null ? yawPivot : transform.Find("Yaw_Pivot");
            if (pivot == null) pivot = transform;

            Transform eye = pivot.Find("Camera_EyeOrigin");
            if (eye == null)
            {
                eye = new GameObject("Camera_EyeOrigin").transform;
                eye.SetParent(pivot, false);
                eye.localPosition = new Vector3(0f, -0.05f, 0.15f);
                eye.localRotation = Quaternion.Euler(downwardTiltDeg, 0f, 0f);
            }
            _detector.eyeOrigin = eye; _detector.detectionRange = detectionRange; _detector.fieldOfView = fieldOfView; _detector.buildUpSeconds = buildUpSeconds;
            return _detector;
        }

        private void Update()
        {
            if (yawPivot != null) yawPivot.localRotation = _initialLocalRot * Quaternion.Euler(0f, Mathf.Sin((Time.time + phaseOffset) * sweepSpeed) * sweepAngle, 0f);
            if (_detector != null && _detector.Evaluate(out _))
                StealthAlertHUD.EnsureInstance().ReportDetection(cameraLabel.ToUpperInvariant(), "Unauthorized movement spotted inside camera sweep cone.");
        }
    }
}
