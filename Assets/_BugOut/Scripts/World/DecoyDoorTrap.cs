using System.Collections.Generic;
using BugOut.Core;
using BugOut.Interaction;
using BugOut.Judge;
using UnityEngine;

namespace BugOut.World
{
    /// <summary>
    /// Level 2 decoy: WrongAnswer on Executive Lift slides open Frankie Russo's door for 5s, then auto-closes.
    /// </summary>
    public class DecoyDoorTrap : MonoBehaviour
    {
        public BugOutGuardAI russo;
        public float slideDistance = 0.9f, slideSeconds = 1f, autoCloseDelay = 5f;

        private readonly List<(Transform t, Vector3 closed, Vector3 open)> _doors = new List<(Transform, Vector3, Vector3)>();
        private bool _isOpen;
        private float _t, _openTimer;

        private void Start()
        {
            foreach (var d in GetComponentsInChildren<Transform>(true))
            {
                if (d.name != "Door_Left" && d.name != "Door_Right") continue;
                var rend = d.GetComponent<Renderer>();
                Vector3 side = (rend != null ? rend.bounds.center : d.position) - transform.position; side.y = 0f;
                side = side.sqrMagnitude < 0.0001f ? transform.right : side.normalized;
                _doors.Add((d, d.position, d.position + side * slideDistance));

                var mf = d.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null && d.GetComponent<Collider>() == null)
                {
                    var bc = d.gameObject.AddComponent<BoxCollider>();
                    bc.center = mf.sharedMesh.bounds.center; bc.size = mf.sharedMesh.bounds.size;
                }
            }
        }

        private void OnEnable() { var jm = BugOutJudgeManager.EnsureInstance(); jm.OnTaskJudged -= HandleJudged; jm.OnTaskJudged += HandleJudged; }
        private void OnDisable() { if (BugOutJudgeManager.Instance != null) BugOutJudgeManager.Instance.OnTaskJudged -= HandleJudged; }

        private void HandleJudged(CodingTerminalInteractable term, BugOutTaskId taskId, JudgeVerdict v)
        {
            if (taskId != BugOutTaskId.Level2_ElevatorPassword || v == null) return;
            if (v.Passed) SetDoorOpen(false);
            else if (v.Kind == VerdictKind.WrongAnswer) { SetDoorOpen(true); _openTimer = autoCloseDelay; }
        }

        private void SetDoorOpen(bool open)
        {
            _isOpen = open;
            foreach (var d in _doors) foreach (var col in d.t.GetComponentsInChildren<Collider>()) col.enabled = !open;
            if (russo != null) russo.decoyArmed = open;
        }

        private void Update()
        {
            if (_isOpen && (russo == null || russo.State == GuardState.Routine) && (_openTimer -= Time.deltaTime) <= 0f) SetDoorOpen(false);
            float target = _isOpen ? 1f : 0f;
            if (Mathf.Approximately(_t, target)) return;
            _t = Mathf.MoveTowards(_t, target, Time.deltaTime / slideSeconds);
            float e = Mathf.SmoothStep(0f, 1f, _t);
            foreach (var d in _doors) d.t.position = Vector3.Lerp(d.closed, d.open, e);
        }
    }
}
