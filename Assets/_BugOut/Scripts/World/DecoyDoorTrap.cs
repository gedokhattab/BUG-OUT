using System.Collections.Generic;
using BugOut.Core;
using BugOut.Interaction;
using BugOut.Judge;
using UnityEngine;

namespace BugOut.World
{
    /// <summary>
    /// Level 2 decoy: a WRONG ANSWER on the Executive Lift terminal slides open Frankie Russo's facilities door
    /// and arms Russo, who busts the player on contact. Door stays solid until then.
    /// </summary>
    public class DecoyDoorTrap : MonoBehaviour
    {
        public BugOutGuardAI russo;
        public float slideDistance = 0.9f;
        public float slideSeconds = 1.2f;

        private readonly List<(Transform t, Vector3 closed, Vector3 open)> _doors = new List<(Transform, Vector3, Vector3)>();
        private bool _open;
        private float _t;

        private void Start()
        {
            foreach (var d in GetComponentsInChildren<Transform>(true))
            {
                if (d.name != "Door_Left" && d.name != "Door_Right") continue;

                var rend = d.GetComponent<Renderer>();
                Vector3 side = (rend != null ? rend.bounds.center : d.position) - transform.position;
                side.y = 0f;
                side = side.sqrMagnitude < 0.0001f ? transform.right : side.normalized;
                _doors.Add((d, d.position, d.position + side * slideDistance));

                // Keep the door solid while closed
                var mf = d.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null && d.GetComponent<Collider>() == null)
                {
                    var bc = d.gameObject.AddComponent<BoxCollider>();
                    bc.center = mf.sharedMesh.bounds.center;
                    bc.size = mf.sharedMesh.bounds.size;
                }
            }
        }

        private void OnEnable()
        {
            var jm = BugOutJudgeManager.EnsureInstance();
            jm.OnTaskJudged -= HandleJudged;
            jm.OnTaskJudged += HandleJudged;
        }

        private void OnDisable()
        {
            if (BugOutJudgeManager.Instance != null) BugOutJudgeManager.Instance.OnTaskJudged -= HandleJudged;
        }

        private void HandleJudged(CodingTerminalInteractable term, BugOutTaskId taskId, JudgeVerdict verdict)
        {
            if (_open || taskId != BugOutTaskId.Level2_ElevatorPassword || verdict == null || verdict.Kind != VerdictKind.WrongAnswer) return;
            _open = true;
            foreach (var d in _doors)
                foreach (var col in d.t.GetComponentsInChildren<Collider>()) col.enabled = false;
            if (russo != null) russo.decoyArmed = true;
        }

        private void Update()
        {
            if (!_open || _t >= 1f) return;
            _t = Mathf.MoveTowards(_t, 1f, Time.deltaTime / slideSeconds);
            float e = Mathf.SmoothStep(0f, 1f, _t);
            foreach (var d in _doors) d.t.position = Vector3.Lerp(d.closed, d.open, e);
        }
    }
}
