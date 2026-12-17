using System.Collections.Generic;
using BugOut.Core;
using BugOut.Player;
using BugOut.UI;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace BugOut.World
{
    public enum GuardMode { SocialReception, OfficePatrol, LockdownEnforcer, DecoyRoom }
    public enum GuardState { Routine, Pursuit, Apprehend }

    /// <summary>
    /// Shared 3-state stealth guard AI (Routine -> Pursuit -> Apprehend) using Unity NavMeshAgent
    /// for Haru Sato (L1 social stealth), Arthur Pendelton (L2 patrol), and Agent Russo (L2 decoy & L3 lockdown).
    /// </summary>
    public class BugOutGuardAI : MonoBehaviour
    {
        public static readonly List<BugOutGuardAI> ActiveGuards = new List<BugOutGuardAI>();
        public static bool IsAnyGuardPursuing => ActiveGuards.Exists(g => g != null && g.State == GuardState.Pursuit);

        public string guardDisplayName = "ARTHUR PENDELTON";
        public GuardMode mode = GuardMode.OfficePatrol;
        public bool isPrimaryFloorEnforcer = true;
        public float patrolSpeed = 2.2f, pursuitSpeed = 6.8f, catchRadius = 1.65f;
        public Vector3[] patrolWaypoints;

        public Bounds restrictedZone;
        public bool hasRestrictedZone, decoyArmed, useLevel3RoomEntry;
        public Transform deskToIgnore;
        public Vector3 room3AEntry = new Vector3(14.6f, 0f, -4.5f), room3BEntry = new Vector3(3.3f, 0f, -4.5f);
        public GuardState State { get; private set; } = GuardState.Routine;

        private Animator _anim;
        private NavMeshAgent _nav;
        private VisionConeDetector _cone;
        private string _curAnim = "";
        private int _wpIdx;
        private float _timer, _haruTimer, _socialSus, _warnCd, _pursuitElapsed;
        private bool _haruScanning, _busted;

        private void OnEnable() { if (!ActiveGuards.Contains(this)) ActiveGuards.Add(this); }
        private void OnDisable() => ActiveGuards.Remove(this);

        private void Start()
        {
            _anim = GetComponentInChildren<Animator>();
            if (NavMesh.SamplePosition(transform.position, out _, 2f, NavMesh.AllAreas))
            {
                _nav = GetComponent<NavMeshAgent>();
                if (_nav == null) _nav = gameObject.AddComponent<NavMeshAgent>();
                _nav.radius = 0.35f; _nav.height = 1.8f; _nav.angularSpeed = 480f; _nav.acceleration = 14f; _nav.stoppingDistance = 0.35f;
            }

            if (mode == GuardMode.SocialReception || mode == GuardMode.OfficePatrol || mode == GuardMode.DecoyRoom)
            {
                bool social = mode == GuardMode.SocialReception, decoy = mode == GuardMode.DecoyRoom;
                _cone = GetComponent<VisionConeDetector>();
                if (_cone == null) _cone = gameObject.AddComponent<VisionConeDetector>();
                Transform eye = transform.Find("Guard_EyeOrigin");
                if (eye == null) eye = new GameObject("Guard_EyeOrigin").transform;
                eye.SetParent(transform, false);
                eye.localPosition = social ? new Vector3(0f, 1.55f, 0.55f) : new Vector3(0f, 1.60f, 0.20f);
                _cone.eyeOrigin = eye; _cone.ignoreObstacleRoot = deskToIgnore;
                _cone.detectionRange = social ? 14.5f : 13.5f;
                _cone.fieldOfView = social ? 105f : (decoy ? 75f : 68f);
                _cone.buildUpSeconds = social ? 99f : (decoy ? 0.25f : 0.7f);
                _cone.crouchRangeMultiplier = social ? 1.0f : (decoy ? 0.85f : 0.7f);
                _cone.idleColor = social ? new Color(0f, 0.94f, 1f) : (decoy ? new Color(1f, 0.12f, 0.32f) : new Color(1f, 0.55f, 0.12f));
                _cone.isActive = !decoy;
                if (decoy) _cone.Evaluate(out _);
            }

            if (mode == GuardMode.SocialReception) { _haruScanning = true; _haruTimer = 5f; PlayAnim("SitIdle"); if (_cone != null) { _cone.isActive = true; _cone.externalSuspicionRatio = 0f; } }
            else if (mode == GuardMode.OfficePatrol) PlayAnim("Walk");
            else if (mode == GuardMode.DecoyRoom) PlayAnim("Idle");
            else { PlayAnim("Idle"); SetVisible(false); }
        }

        public static bool DispatchFloorEnforcer(string reason)
        {
            BugOutGuardAI pick = null;
            foreach (var g in ActiveGuards) { if (g == null) continue; if (g.isPrimaryFloorEnforcer) { pick = g; break; } if (pick == null) pick = g; }
            if (pick == null) return false;
            pick.StartGuaranteedPursuit(reason);
            return true;
        }

        public void StartGuaranteedPursuit(string reason)
        {
            if (State >= GuardState.Pursuit || _busted) return;
            var player = GameObject.Find("Player_1stPerson");
            if (useLevel3RoomEntry && player != null) WarpTo(player.transform.position.x > 3.8f ? room3AEntry : room3BEntry);

            SetVisible(true); State = GuardState.Pursuit; _pursuitElapsed = 0f;
            if (_cone != null) _cone.isActive = false;
            if (TerminalUIController.Instance != null && TerminalUIController.Instance.IsOpen) TerminalUIController.Instance.CloseTerminal();
            if (IntelOverlayUI.Instance != null && IntelOverlayUI.Instance.IsOpen) IntelOverlayUI.Instance.Close();

            PlayAnim("Run");
            BugOutAudioManager.EnsureInstance().PlayGuardPursuit();
            StealthAlertHUD.EnsureInstance().ShowAlertBanner($"PURSUIT // {guardDisplayName} LOCKED ON", reason, 3.2f);
        }

        private void Update()
        {
            if (_busted || StealthAlertHUD.EnsureInstance().IsBustedOpen) return;
            var player = GameObject.Find("Player_1stPerson");
            if (player == null) return;
            var walker = player.GetComponent<BugOutFirstPersonWalker>();
            var cc = player.GetComponent<CharacterController>();

            if (State == GuardState.Pursuit)
            {
                _pursuitElapsed += Time.deltaTime;
                MoveToward(new Vector3(player.transform.position.x, transform.position.y, player.transform.position.z), pursuitSpeed);
                PlayAnim("Run");
                if (FlatDist(transform.position, player.transform.position) <= catchRadius || _pursuitElapsed >= 6f)
                    Apprehend(player, walker, $"Apprehended by {guardDisplayName}.");
                return;
            }
            if (mode == GuardMode.LockdownEnforcer) return;
            if (mode == GuardMode.DecoyRoom)
            {
                if (_cone != null)
                {
                    _cone.isActive = decoyArmed;
                    if (_cone.Evaluate(out _) && decoyArmed)
                        StartGuaranteedPursuit("Agent Frankie Russo spotted you from the facilities booth!");
                }
                if (decoyArmed && FlatDist(transform.position, player.transform.position) <= catchRadius)
                    Apprehend(player, walker, "Caught by Agent Frankie Russo at the facilities booth.");
                return;
            }
            if (FlatDist(transform.position, player.transform.position) <= catchRadius) { Apprehend(player, walker, $"Physically caught by {guardDisplayName}."); return; }

            if (mode == GuardMode.SocialReception) TickSocialReception(player, walker, cc);
            else TickOfficePatrol();
        }

        private void TickSocialReception(GameObject player, BugOutFirstPersonWalker walker, CharacterController cc)
        {
            if (_warnCd > 0f) _warnCd -= Time.deltaTime;
            if ((_haruTimer -= Time.deltaTime) <= 0f)
            {
                _haruScanning = !_haruScanning; _haruTimer = _haruScanning ? 5f : 3.5f;
                PlayAnim(_haruScanning ? "SitIdle" : "SitTyping");
                if (_cone != null) _cone.isActive = _haruScanning;
            }
            if (hasRestrictedZone && restrictedZone.Contains(player.transform.position)) { StartGuaranteedPursuit("Trespassed behind reception desk!"); return; }
            if (!_haruScanning || _cone == null) { _socialSus = Mathf.Max(0f, _socialSus - Time.deltaTime * 0.9f); if (_cone != null) _cone.externalSuspicionRatio = _socialSus; return; }

            _cone.Evaluate(out bool seeing);
            var kb = Keyboard.current;
            bool hack = TerminalUIController.Instance != null && TerminalUIController.Instance.IsOpen;
            bool crouch = (kb != null && (kb.leftCtrlKey.isPressed || kb.cKey.isPressed)) || (cc != null && cc.height < 1.45f);
            float spd = cc != null ? new Vector2(cc.velocity.x, cc.velocity.z).magnitude : 0f;
            bool run = (kb != null && kb.leftShiftKey.isPressed && spd > 2.5f) || (walker != null && spd > walker.walkSpeed + 0.5f) || (cc != null && !cc.isGrounded);

            string reason = hack ? "hacking the lobby terminal" : crouch ? "crouching suspiciously" : run ? "running in the lobby"
                : FlatDist(transform.position, player.transform.position) <= 3.3f ? "lingering at reception (TERMINATED badge!)" : null;
            float rate = hack ? 1.45f : (crouch || run ? 1.65f : 0.65f);

            if (seeing && reason != null)
            {
                _socialSus = Mathf.Min(1f, _socialSus + Time.deltaTime * rate);
                _cone.externalSuspicionRatio = _socialSus;
                if (_socialSus >= 0.25f && _warnCd <= 0f) { _warnCd = 1.8f; StealthAlertHUD.EnsureInstance().ShowAlertBanner("HARU SATO // SUSPICIOUS", $"Haru is watching ({reason}) — act normal or wait until he types!", 1.7f); }
                if (_socialSus >= 1f) StartGuaranteedPursuit($"Haru Sato caught you {reason}!");
            }
            else { _socialSus = Mathf.Max(0f, _socialSus - Time.deltaTime * 0.9f); _cone.externalSuspicionRatio = _socialSus; }
        }

        private void TickOfficePatrol()
        {
            if (_cone != null && _cone.Evaluate(out _)) { StartGuaranteedPursuit($"{guardDisplayName} spotted you in the office!"); return; }
            if (patrolWaypoints == null || patrolWaypoints.Length < 2) { PlayAnim("Idle"); return; }
            if (_timer > 0f) { _timer -= Time.deltaTime; PlayAnim("LookAround"); return; }
            if (MoveToward(patrolWaypoints[_wpIdx], patrolSpeed)) { _wpIdx = (_wpIdx + 1) % patrolWaypoints.Length; _timer = 1.6f; PlayAnim("LookAround"); }
            else PlayAnim("Walk");
        }

        private void Apprehend(GameObject player, BugOutFirstPersonWalker walker, string reason)
        {
            if (_busted) return;
            _busted = true; State = GuardState.Apprehend;
            if (_nav != null && _nav.enabled && _nav.isOnNavMesh) _nav.isStopped = true;
            if (_cone != null) _cone.isActive = false;

            Vector3 toG = transform.position - player.transform.position; toG.y = 0f;
            toG = toG.sqrMagnitude < 0.01f ? player.transform.forward : toG.normalized;
            WarpTo(player.transform.position + toG * 1.45f);
            transform.rotation = Quaternion.LookRotation(-toG, Vector3.up);
            PlayAnim("PointStanding");

            if (walker != null)
            {
                Vector3 eye = player.transform.position + Vector3.up * 1.6f;
                walker.SetCameraFocus(eye, Quaternion.LookRotation((transform.position + Vector3.up * 1.56f - eye).normalized, Vector3.up));
            }
            if (mode == GuardMode.DecoyRoom) BugOutAudioManager.EnsureInstance().PlayGuardDecoyBust();
            StealthAlertHUD.EnsureInstance().ShowBustedScreen(guardDisplayName, reason);
        }

        private bool MoveToward(Vector3 target, float speed)
        {
            if (_nav != null && _nav.enabled && _nav.isOnNavMesh)
            {
                _nav.isStopped = false; _nav.speed = speed; _nav.SetDestination(target);
                return !_nav.pathPending && _nav.remainingDistance <= 0.45f;
            }
            Vector3 d = target - transform.position; d.y = 0f;
            if (d.magnitude <= 0.35f) return true;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d.normalized, Vector3.up), Time.deltaTime * 10f);
            transform.position += d.normalized * (speed * Time.deltaTime);
            return false;
        }

        private void WarpTo(Vector3 p) { if (_nav != null && _nav.enabled && _nav.isOnNavMesh) _nav.Warp(p); else transform.position = p; }
        private void PlayAnim(string s) { if (_anim != null && _curAnim != s) { _curAnim = s; _anim.CrossFadeInFixedTime(s, 0.16f); } }
        private void SetVisible(bool v) { foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = v; }
        private static float FlatDist(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
    }
}
