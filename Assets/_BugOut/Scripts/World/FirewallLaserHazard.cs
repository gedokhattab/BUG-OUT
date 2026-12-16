using BugOut.Core;
using BugOut.Interaction;
using BugOut.Judge;
using BugOut.UI;
using UnityEngine;

namespace BugOut.World
{
    /// <summary>
    /// Level 3B Firewall Laser hazard: adds +1.0 Heat on contact and shuts off once FirewallMaze is solved.
    /// </summary>
    public class FirewallLaserHazard : MonoBehaviour
    {
        public float cooldownSeconds = 1.6f;
        private Bounds _bounds;
        private bool _hasBounds, _disabled;
        private float _cd;

        private void Start()
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (!_hasBounds) { _bounds = r.bounds; _hasBounds = true; }
                else _bounds.Encapsulate(r.bounds);
            }
            if (_hasBounds) _bounds.Expand(new Vector3(0.28f, 0.2f, 0.28f));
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
            if (_disabled || taskId != BugOutTaskId.Level3B_FirewallMaze || verdict == null || !verdict.Passed) return;
            _disabled = true;
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t != transform && (t.name.ToLowerInvariant().Contains("beam") || t.name.ToLowerInvariant().Contains("laser")))
                    t.gameObject.SetActive(false);
            foreach (var col in GetComponentsInChildren<Collider>(true)) col.enabled = false;
        }

        private void Update()
        {
            if (_disabled || !_hasBounds) return;
            if (_cd > 0f) { _cd -= Time.deltaTime; return; }
            var player = GameObject.Find("Player_1stPerson");
            if (player == null || !_bounds.Contains(player.transform.position + Vector3.up * 0.9f)) return;

            _cd = cooldownSeconds;
            var cc = player.GetComponent<CharacterController>();
            Vector3 push = player.transform.position - _bounds.center; push.y = 0f;
            if (cc != null && cc.enabled) cc.Move((push.sqrMagnitude < 0.001f ? -player.transform.forward : push.normalized) * 0.65f);
            StealthAlertHUD.EnsureInstance().ReportHeat(1f, "FIREWALL LASER", "Tripped firewall beam (+1.0 Heat). Solve Firewall Maze terminal to drop lasers!");
        }
    }
}
