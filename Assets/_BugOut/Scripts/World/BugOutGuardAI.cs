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
    public enum GuardState { Routine, Investigate, Pursuit, Apprehend }

    /// <summary>
    /// Shared 4-state stealth guard AI (Routine -> Investigate -> Pursuit -> Apprehend)
    /// for Haru Sato (L1 social stealth), Arthur Pendelton (L2 patrol + hearing), and Agent Russo (L3 lockdown).
    /// </summary>
    public class BugOutGuardAI : MonoBehaviour
    {
        public static readonly List<BugOutGuardAI> ActiveGuards = new List<BugOutGuardAI>();
        public static bool IsAnyGuardPursuing => ActiveGuards.Exists(g => g != null && g.State == GuardState.Pursuit);

        public string guardDisplayName = "ARTHUR PENDELTON";
        public GuardMode mode = GuardMode.OfficePatrol;
        public bool isPrimaryFloorEnforcer = true;
        public float patrolSpeed = 2.2f, investigateSpeed = 3.0f, pursuitSpeed = 6.8f, catchRadius = 1.65f;
        public Vector3[] patrolWaypoints;

        public Bounds restrictedZone;
        public bool hasRestrictedZone;
        public Transform deskToIgnore;
        public bool decoyArmed;

        public bool useLevel3RoomEntry;
        public Vector3 room3AEntry = new Vector3(14.6f, 0f, -4.5f), room3BEntry = new Vector3(3.3f, 0f, -4.5f);

        public GuardState State { get; private set; } = GuardState.Routine;

        private Animator _anim;
        private NavMeshAgent _nav;
        private VisionConeDetector _cone;
        private string _curAnim = "";
        private int _wpIdx;
        private float _timer, _haruTimer, _socialSus, _warnCd, _pursuitElapsed;
        private bool _haruScanning, _busted;
        private Vector3 _investigatePos;

        private void OnEnable() { if (!ActiveGuards.Contains(this)) ActiveGuards.Add(this); }
        private void OnDisable() => ActiveGuards.Remove(this);

        private void Start()
        {
            _anim = GetComponentInChildren<Animator>();
            SetupNavAgent();



            if (mode == GuardMode.SocialReception || mode == GuardMode.OfficePatrol)
            {
                bool social = mode == GuardMode.SocialReception;
                _cone = GetComponent<VisionConeDetector>();
                if (_cone == null) _cone = gameObject.AddComponent<VisionConeDetector>();
                var eye = transform.Find("Guard_EyeOrigin") ?? new GameObject("Guard_EyeOrigin").transform;
                eye.SetParent(transform, false);
                eye.localPosition = social ? new Vector3(0f, 1.55f, 0.55f) : new Vector3(0f, 1.60f, 0.20f);
                _cone.eyeOrigin = eye;
                _cone.ignoreObstacleRoot = deskToIgnore;
                _cone.ignoreInputLock = social;
                _cone.detectionRange = social ? 14.5f : 13.5f;
                _cone.fieldOfView = social ? 105f : 68f;
                _cone.buildUpSeconds = social ? 99f : 0.7f;
                _cone.crouchRangeMultiplier = social ? 1.0f : 0.7f;
                _cone.idleColor = social ? new Color(0f, 0.94f, 1f) : new Color(1f, 0.55f, 0.12f);
            }

            if (mode == GuardMode.SocialReception)
            {
                _haruScanning = true;
                _haruTimer = 5.0f;
                PlayAnim("SitIdle");
                if (_cone != null) { _cone.isActive = true; _cone.externalSuspicionRatio = 0f; }
            }
            else if (mode == GuardMode.OfficePatrol) PlayAnim("Walk");
            else if (mode == GuardMode.DecoyRoom) PlayAnim("Idle");
            else { PlayAnim("Idle"); SetVisible(false); }
        }

        // NavMeshAgent is only added when a baked NavMesh exists here; otherwise the steering fallback is used.
        private void SetupNavAgent()
        {
            if (!NavMesh.SamplePosition(transform.position, out _, 2f, NavMesh.AllAreas)) return;
            _nav = GetComponent<NavMeshAgent>();
            if (_nav == null) _nav = gameObject.AddComponent<NavMeshAgent>();
            _nav.radius = 0.35f; _nav.height = 1.8f; _nav.angularSpeed = 480f; _nav.acceleration = 14f; _nav.stoppingDistance = 0.35f;
        }

        public static bool DispatchFloorEnforcer(string reason)
        {
            BugOutGuardAI pick = null;
            foreach (var g in ActiveGuards)
            {
                if (g == null) continue;
                if (g.isPrimaryFloorEnforcer) { pick = g; break; }
                pick ??= g;
            }
            if (pick == null) return false;
            pick.StartGuaranteedPursuit(reason);
            return true;
        }

        public void StartGuaranteedPursuit(string reason)
        {
            if (State >= GuardState.Pursuit || _busted) return;
            var player = GameObject.Find("Player_1stPerson");
            if (useLevel3RoomEntry && player != null)
                WarpTo(player.transform.position.x > 3.8f ? room3AEntry : room3BEntry);

            SetVisible(true);
            State = GuardState.Pursuit;
            _pursuitElapsed = 0f;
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
                MoveToward(new Vector3(player.transform.position.x, transform.position.y, player.transform.position.z), pursuitSpeed, true);
                PlayAnim("Run");
                if (FlatDist(transform.position, player.transform.position) <= catchRadius || _pursuitElapsed >= 6.0f)
                    Apprehend(player, walker, $"Apprehended by {guardDisplayName}.");
                return;
            }
            if (mode == GuardMode.LockdownEnforcer) return;

            // Decoy booth: Russo only busts the player once a wrong answer has opened the door
            if (mode == GuardMode.DecoyRoom)
            {
                if (decoyArmed && FlatDist(transform.position, player.transform.position) <= catchRadius + 0.6f)
                    Apprehend(player, walker, "You walked straight into Agent Russo's facilities booth.");
                return;
            }

            if (FlatDist(transform.position, player.transform.position) <= catchRadius)
            {
                Apprehend(player, walker, $"Physically caught by {guardDisplayName}.");
                return;
            }

            if (mode == GuardMode.SocialReception) TickSocialReception(player, walker, cc);
            else TickOfficePatrol(player, walker, cc);
        }

        private void TickSocialReception(GameObject player, BugOutFirstPersonWalker walker, CharacterController cc)
        {
            if (_warnCd > 0f) _warnCd -= Time.deltaTime;
            if ((_haruTimer -= Time.deltaTime) <= 0f)
            {
                _haruScanning = !_haruScanning;
                _haruTimer = _haruScanning ? 5.0f : 3.5f;
                PlayAnim(_haruScanning ? "SitIdle" : "SitTyping");
                if (_cone != null) _cone.isActive = _haruScanning;
            }

            if (hasRestrictedZone && restrictedZone.Contains(player.transform.position))
            {
                StartGuaranteedPursuit("Trespassed behind reception desk!");
                return;
            }
            if (!_haruScanning || _cone == null)
            {
                _socialSus = Mathf.Max(0f, _socialSus - Time.deltaTime * 0.9f);
                if (_cone != null) _cone.externalSuspicionRatio = _socialSus;
                return;
            }

            _cone.Evaluate(out bool seeing);
            var kb = Keyboard.current;
            bool isHacking = TerminalUIController.Instance != null && TerminalUIController.Instance.IsOpen;
            bool isCrouch = (kb != null && (kb.leftCtrlKey.isPressed || kb.cKey.isPressed)) || (cc != null && cc.height < 1.45f);
            float spd = cc != null ? new Vector2(cc.velocity.x, cc.velocity.z).magnitude : 0f;
            bool isSprint = (kb != null && kb.leftShiftKey.isPressed && spd > 2.5f) || (walker != null && spd > walker.walkSpeed + 0.5f);
            bool isAir = cc != null && !cc.isGrounded;

            string reason = isHacking ? "hacking the lobby terminal"
                : isCrouch ? "crouching suspiciously in the lobby"
                : (isSprint || isAir) ? "running in the lobby"
                : FlatDist(transform.position, player.transform.position) <= 3.3f ? "lingering in front of reception (TERMINATED badge!)"
                : null;
            float rate = isHacking ? 1.45f : (isCrouch || isSprint || isAir ? 1.65f : 0.65f);

            if (seeing && reason != null)
            {
                _socialSus = Mathf.Min(1f, _socialSus + Time.deltaTime * rate);
                _cone.externalSuspicionRatio = _socialSus;
                if (_socialSus >= 0.25f && _warnCd <= 0f)
                {
                    _warnCd = 1.8f;
                    StealthAlertHUD.EnsureInstance().ShowAlertBanner("HARU SATO // SUSPICIOUS", $"Haru is watching ({reason}) — act normal or wait until he types!", 1.7f);
                }
                if (_socialSus >= 1f) StartGuaranteedPursuit($"Haru Sato caught you {reason}!");
            }
            else
            {
                _socialSus = Mathf.Max(0f, _socialSus - Time.deltaTime * 0.9f);
                _cone.externalSuspicionRatio = _socialSus;
            }
        }

        private void TickOfficePatrol(GameObject player, BugOutFirstPersonWalker walker, CharacterController cc)
        {
            if (_cone != null && _cone.Evaluate(out _))
            {
                StartGuaranteedPursuit($"{guardDisplayName} spotted you in the office!");
                return;
            }

            // Hearing: sprint (6m), slide/jump (8m) -> Investigate; crouch = silent
            if (cc != null && (walker == null || !walker.InputLocked))
            {
                float spd = new Vector2(cc.velocity.x, cc.velocity.z).magnitude;
                bool loud = cc.height < 0.75f || !cc.isGrounded;
                bool sprint = walker != null && spd > walker.walkSpeed + 0.7f && cc.height > 1.3f;
                float radius = loud ? 8.0f : (sprint ? 6.0f : 0f);
                if (radius > 0f && FlatDist(transform.position, player.transform.position) <= radius)
                {
                    _investigatePos = new Vector3(player.transform.position.x, transform.position.y, player.transform.position.z);
                    if (State != GuardState.Investigate)
                    {
                        State = GuardState.Investigate;
                        _timer = 0f;
                        StealthAlertHUD.EnsureInstance().ShowAlertBanner($"{guardDisplayName} // HEARD FOOTSTEPS", "Investigating noise — crouch to stay silent!", 2.0f);
                    }
                }
            }

            if (State == GuardState.Investigate)
            {
                if (MoveToward(_investigatePos, investigateSpeed))
                {
                    PlayAnim("LookAround");
                    if ((_timer += Time.deltaTime) >= 2.6f) { State = GuardState.Routine; _timer = 0f; }
                }
                else PlayAnim("Walk");
                return;
            }

            if (patrolWaypoints == null || patrolWaypoints.Length < 2) { PlayAnim("Idle"); return; }
            if (_timer > 0f) { _timer -= Time.deltaTime; PlayAnim("LookAround"); return; }
            if (MoveToward(patrolWaypoints[_wpIdx], patrolSpeed))
            {
                _wpIdx = (_wpIdx + 1) % patrolWaypoints.Length;
                _timer = 1.6f;
                PlayAnim("LookAround");
            }
            else PlayAnim("Walk");
        }

        private void Apprehend(GameObject player, BugOutFirstPersonWalker walker, string reason)
        {
            if (_busted) return;
            _busted = true;
            State = GuardState.Apprehend;
            if (_nav != null && _nav.enabled && _nav.isOnNavMesh) _nav.isStopped = true;
            if (_cone != null) _cone.isActive = false;

            Vector3 toG = transform.position - player.transform.position; toG.y = 0f;
            toG = toG.sqrMagnitude < 0.01f ? player.transform.forward : toG.normalized;
            WarpTo(player.transform.position + toG * 1.45f);
            transform.rotation = Quaternion.LookRotation(-toG, Vector3.up);
            PlayAnim("PointStanding");

            if (walker != null)
            {
                Vector3 eye = player.transform.position + Vector3.up * 1.60f;
                walker.SetCameraFocus(eye, Quaternion.LookRotation((transform.position + Vector3.up * 1.56f - eye).normalized, Vector3.up));
            }
            if (mode == GuardMode.DecoyRoom)
                BugOutAudioManager.EnsureInstance().PlayGuardDecoyBust();
            StealthAlertHUD.EnsureInstance().ShowBustedScreen(guardDisplayName, reason);
        }

        private bool MoveToward(Vector3 target, float speed, bool sidestep = false)
        {
            if (_nav != null && _nav.enabled && _nav.isOnNavMesh)
            {
                _nav.isStopped = false; _nav.speed = speed; _nav.SetDestination(target);
                return !_nav.pathPending && _nav.remainingDistance <= 0.45f;
            }
            Vector3 d = target - transform.position; d.y = 0f;
            if (d.magnitude <= 0.35f) return true;
            Vector3 dir = d.normalized;
            if (sidestep && _pursuitElapsed < 3.5f && Physics.Raycast(transform.position + Vector3.up * 0.85f, dir, 0.9f, ~0, QueryTriggerInteraction.Ignore))
                dir = (dir * 0.5f + Vector3.Cross(Vector3.up, dir) * 0.86f).normalized;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), Time.deltaTime * 10f);
            transform.position += dir * (speed * Time.deltaTime);
            return false;
        }

        private void WarpTo(Vector3 p) { if (_nav != null && _nav.enabled && _nav.isOnNavMesh) _nav.Warp(p); else transform.position = p; }
        private void PlayAnim(string s) { if (_anim != null && _curAnim != s) { _curAnim = s; _anim.CrossFadeInFixedTime(s, 0.16f); } }
        private void SetVisible(bool v) { foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = v; }
        private static float FlatDist(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
    }
}
