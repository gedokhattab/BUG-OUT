using BugOut.Core;
using BugOut.Interaction;
using BugOut.Judge;
using BugOut.UI;
using UnityEngine;

namespace BugOut.World
{
    /// <summary>
    /// Level 3A Victor Vance choreography across the glass:
    /// SitIdle -> PointSeated (3.6s when player reaches duel terminal) -> SitTyping -> LookAround (after The Flip).
    /// </summary>
    public class VictorVanceController : MonoBehaviour
    {
        public Transform duelTerminal;
        public float introTriggerDistance = 4.2f;
        public float introPointDuration = 3.6f;

        private Animator _anim;
        private string _curAnim = "";
        private bool _introStarted, _introDone, _defeated;
        private float _pointTimer;

        private void Start()
        {
            _anim = GetComponentInChildren<Animator>();
            if (_anim != null && _anim.runtimeAnimatorController == null)
            {
                _anim.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("Characters/BugOut_Humanoid");
                _anim.applyRootMotion = false;
            }
            if (duelTerminal == null) duelTerminal = GameObject.Find("Player_Duel_Terminal")?.transform;
            Play("SitIdle");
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
            if (taskId != BugOutTaskId.Level3A_VanceDuel || verdict == null) return;
            if (verdict.Passed) { _defeated = true; Play("LookAround"); }
            else { _introStarted = _introDone = true; _pointTimer = 3.2f; Play("PointSeated"); }
        }

        private void Update()
        {
            if (_defeated) { Play("LookAround"); return; }

            if (!_introStarted)
            {
                var p = GameObject.Find("Player_1stPerson");
                bool near = p != null && duelTerminal != null &&
                            Vector2.Distance(new Vector2(p.transform.position.x, p.transform.position.z),
                                             new Vector2(duelTerminal.position.x, duelTerminal.position.z)) <= introTriggerDistance;
                bool open = TerminalUIController.Instance != null && TerminalUIController.Instance.IsOpen;
                if (near || open)
                {
                    _introStarted = true;
                    _pointTimer = introPointDuration;
                    Play("PointSeated");
                    BugOutAudioManager.EnsureInstance().PlayVictorChallenge();
                }
                else Play("SitIdle");
                return;
            }

            if (_pointTimer > 0f)
            {
                _pointTimer -= Time.deltaTime;
                Play("PointSeated");
                if (_pointTimer <= 0f) _introDone = true;
                return;
            }
            if (_introDone) Play("SitTyping");
        }

        private void Play(string state) { if (_anim != null && _curAnim != state) { _curAnim = state; _anim.CrossFadeInFixedTime(state, 0.22f); } }
    }
}
