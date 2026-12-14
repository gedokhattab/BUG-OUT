using UnityEngine;

namespace BugOut.World
{
    public class CameraSweepPreview : MonoBehaviour
    {
        public Transform yawPivot;
        public float sweepAngle = 38f;
        public float sweepSpeed = 0.65f;
        public float phaseOffset;

        private Quaternion _initialLocalRot;

        private void Start()
        {
            if (yawPivot == null)
            {
                yawPivot = transform.Find("Yaw_Pivot");
            }
            if (yawPivot != null)
            {
                _initialLocalRot = yawPivot.localRotation;
            }
        }

        private void Update()
        {
            if (yawPivot == null) return;
            float angle = Mathf.Sin((Time.time + phaseOffset) * sweepSpeed) * sweepAngle;
            yawPivot.localRotation = _initialLocalRot * Quaternion.Euler(0f, angle, 0f);
        }
    }
}
