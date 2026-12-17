using System.Collections.Generic;
using BugOut.Core;
using BugOut.Interaction;
using BugOut.Judge;
using BugOut.UI;
using UnityEngine;

namespace BugOut.World
{
    /// <summary>
    /// Level 2 decoy: WrongAnswer on Executive Lift slides open Frankie Russo's door and arms him for 5s after terminal closes.
    /// </summary>
    public class DecoyDoor : MonoBehaviour
    {
        public GuardAI russo;
        public float slideDistance = 1.0f, slideSeconds = 0.85f, autoCloseDelay = 5f;

        private readonly List<(Transform t, Vector3 closed, Vector3 open)> _doors = new List<(Transform, Vector3, Vector3)>();
        private bool _isOpen;
        private float _t, _openTimer;

        private void Start()
        {
            foreach (var d in GetComponentsInChildren<Transform>(true))
            {
                if (!d.name.StartsWith("Door_Left") && !d.name.StartsWith("Door_Right")) continue;
                if (d.parent != null && (d.parent.name.StartsWith("Door_Left") || d.parent.name.StartsWith("Door_Right"))) continue;
                var rend = d.GetComponent<Renderer>();
                Vector3 side = (rend != null ? rend.bounds.center : d.position) - transform.position;
                side.y = 0f;
                if (Mathf.Abs(side.z) >= Mathf.Abs(side.x)) side.x = 0f; else side.z = 0f;
                side = side.sqrMagnitude < 0.0001f ? (d.name.StartsWith("Door_Left") ? -transform.right : transform.right) : side.normalized;
                _doors.Add((d, d.position, d.position + side * slideDistance));

                var mf = d.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null && d.GetComponent<Collider>() == null)
                {
                    var bc = d.gameObject.AddComponent<BoxCollider>();
                    bc.center = mf.sharedMesh.bounds.center; bc.size = mf.sharedMesh.bounds.size;
                }
            }
        }

        private void OnEnable() { var jm = CodeJudge.EnsureInstance(); jm.OnTaskJudged -= HandleJudged; jm.OnTaskJudged += HandleJudged; }
        private void OnDisable() { if (CodeJudge.Instance != null) CodeJudge.Instance.OnTaskJudged -= HandleJudged; }

        private void HandleJudged(Terminal term, TaskId taskId, JudgeVerdict v)
        {
            if (taskId != TaskId.Level2_ElevatorPassword || v == null) return;
            if (v.Passed) SetDoorOpen(false);
            else if (v.Kind == VerdictKind.WrongAnswer)
            {
                SetDoorOpen(true);
                _openTimer = autoCloseDelay;
                AlertHUD.EnsureInstance().ShowAlertBanner("DECOY DOOR OPENED", "Wrong camera ID unlocked Agent Russo's booth — stay out of his sight!", 3.5f);
            }
        }

        private void SetDoorOpen(bool open)
        {
            _isOpen = open;
            foreach (var d in _doors) foreach (var col in d.t.GetComponentsInChildren<Collider>(true)) col.enabled = !open;
            if (russo != null) russo.decoyArmed = open;
        }

        private void Update()
        {
            bool terminalOpen = TerminalUI.Instance != null && TerminalUI.Instance.IsOpen;
            if (_isOpen && !terminalOpen && (russo == null || russo.State == GuardState.Routine) && (_openTimer -= Time.deltaTime) <= 0f)
                SetDoorOpen(false);

            float target = _isOpen ? 1f : 0f;
            if (Mathf.Approximately(_t, target)) return;
            _t = Mathf.MoveTowards(_t, target, Time.deltaTime / slideSeconds);
            float e = Mathf.SmoothStep(0f, 1f, _t);
            bool hide = _t >= 0.96f;
            foreach (var d in _doors)
            {
                if (d.t == null) continue;
                d.t.position = Vector3.Lerp(d.closed, d.open, e);
                if (d.t.gameObject.activeSelf == hide) d.t.gameObject.SetActive(!hide);
            }
        }
    }
}
