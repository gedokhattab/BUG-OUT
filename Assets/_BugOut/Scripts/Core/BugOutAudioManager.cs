using System.Collections;
using System.Collections.Generic;
using BugOut.Interaction;
using BugOut.Judge;
using UnityEngine;

namespace BugOut.Core
{
    /// <summary>
    /// Persistent 2-channel VO & guard-bark manager loading clips from Resources/Audio/VO/.
    /// Single prioritized VO queue prevents overlapping dialogue; guard shouts play on a dedicated channel.
    /// </summary>
    public class BugOutAudioManager : MonoBehaviour
    {
        public static BugOutAudioManager Instance { get; private set; }

        private AudioSource _voSource, _barkSource;
        private readonly Dictionary<string, AudioClip> _cache = new Dictionary<string, AudioClip>();
        private readonly Queue<string> _queue = new Queue<string>();
        private Coroutine _seqRoutine;
        private bool _l2DecoyPlayed, _victorChallengePlayed, _finalRackPlayed, _skipNextBustedBark, _keepAcrossNextLoad;
        private int _pursuitBarkIdx;

        public static BugOutAudioManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var existing = FindFirstObjectByType<BugOutAudioManager>();
            Instance = existing != null ? existing : new GameObject("BugOut_AudioManager").AddComponent<BugOutAudioManager>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            _voSource = CreateSource(0.95f);
            _barkSource = CreateSource(1.0f);

            var jm = BugOutJudgeManager.EnsureInstance();
            jm.OnTaskJudged -= HandleTaskJudged;
            jm.OnTaskJudged += HandleTaskJudged;
        }

        private AudioSource CreateSource(float vol)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false; s.spatialBlend = 0f; s.volume = vol;
            return s;
        }

        private void OnDestroy()
        {
            if (BugOutJudgeManager.Instance != null) BugOutJudgeManager.Instance.OnTaskJudged -= HandleTaskJudged;
        }

        public void OnLevelStarted(string sceneName)
        {
            _l2DecoyPlayed = _victorChallengePlayed = _finalRackPlayed = _skipNextBustedBark = false;
            if (_keepAcrossNextLoad) { _keepAcrossNextLoad = false; return; }
            StopAllVO();

            if (sceneName.Contains("Level1")) PlaySequence(0.6f, "VO_Iris_01_L1_Intro");
            else if (sceneName.Contains("Level2")) PlaySequence(0.6f, "VO_Iris_02_L2_Start");
            else if (sceneName.Contains("Level3")) PlaySequence(0.5f, "VO_Damon_01_L3A_Takeover");
        }

        public void PlayDamonElevatorTakeover() { _keepAcrossNextLoad = true; PlaySequence(0.05f, "VO_Damon_01_L3A_Takeover"); }
        public void PlayVictorChallenge() { if (_victorChallengePlayed) return; _victorChallengePlayed = true; PlaySequence(0.15f, "VO_Victor_01_L3A_Challenge"); }
        public void PlayFinalRackIntro() { if (_finalRackPlayed) return; _finalRackPlayed = true; PlaySequence(0.25f, "VO_Iris_05_L3B_Quarantined", "VO_Damon_04_L3B_Cornered"); }
        public void PlayGuardPursuit() { StopAllVO(); PlayBark((_pursuitBarkIdx++ % 2 == 0) ? "VO_Guard_Intruder" : "VO_Guard_Stop"); }
        public void PlayGuardDecoyBust() { StopAllVO(); _skipNextBustedBark = true; PlayBark("VO_Guard_Facilities"); }
        public void PlayGuardBusted() { if (_skipNextBustedBark) { _skipNextBustedBark = false; return; } StopAllVO(); PlayBark("VO_Guard_Busted"); }

        public void StopAllVO()
        {
            _queue.Clear();
            if (_seqRoutine != null) { StopCoroutine(_seqRoutine); _seqRoutine = null; }
            if (_voSource != null) _voSource.Stop();
        }

        private void HandleTaskJudged(CodingTerminalInteractable term, BugOutTaskId taskId, JudgeVerdict v)
        {
            if (v == null) return;
            if (v.Passed)
            {
                switch (taskId)
                {
                    case BugOutTaskId.Level1_BadgeChecksum: PlaySequence(0.1f, "VO_Iris_L1_Pass"); break;
                    case BugOutTaskId.Level2_ElevatorPassword: PlaySequence(0.1f, "VO_Iris_L2_Pass", "VO_Iris_04_L3A_Cutoff"); break;
                    case BugOutTaskId.Level3A_VanceDuel: PlaySequence(0.15f, "VO_Victor_02_L3A_Defeated", "VO_Damon_03_L3A_Hesitation"); break;
                    case BugOutTaskId.Level3B_FirewallMaze: PlaySequence(0.1f, "VO_Damon_L3B1_Pass"); break;
                    case BugOutTaskId.Level3B_FinalChoice:
                        if (v.UsedEasyWipe) PlaySequence(0.1f, "VO_Damon_L3B2_EraseAll");
                        else PlaySequence(0.1f, "VO_Damon_L3B2_SaveIris", "VO_Iris_06_Ending_Saved");
                        break;
                }
                return;
            }

            if (taskId == BugOutTaskId.Level2_ElevatorPassword && v.Kind == VerdictKind.WrongAnswer && !_l2DecoyPlayed)
            {
                _l2DecoyPlayed = true;
                PlaySequence(0.1f, "VO_Iris_03_L2_DecoyTrap");
                return;
            }

            string prefix = taskId switch
            {
                BugOutTaskId.Level1_BadgeChecksum => "VO_Iris_L1_",
                BugOutTaskId.Level2_ElevatorPassword => "VO_Iris_L2_",
                BugOutTaskId.Level3A_VanceDuel => "VO_Damon_L3A_",
                BugOutTaskId.Level3B_FirewallMaze => "VO_Damon_L3B1_",
                _ => "VO_Damon_L3B2_"
            };
            string suffix = v.Kind switch
            {
                VerdictKind.DuelLost => "OneMetric",
                VerdictKind.WrongAnswer => "WA",
                VerdictKind.TimeLimitExceeded => "TLE",
                _ => "RE"
            };
            PlaySequence(0.1f, prefix + suffix);
        }

        private void PlaySequence(float initialDelay, params string[] clips)
        {
            StopAllVO();
            foreach (var c in clips)
                if (!string.IsNullOrEmpty(c)) _queue.Enqueue(c);
            if (_queue.Count > 0) _seqRoutine = StartCoroutine(RunQueue(initialDelay));
        }

        private IEnumerator RunQueue(float initialDelay)
        {
            if (initialDelay > 0f) yield return new WaitForSeconds(initialDelay);
            while (_queue.Count > 0)
            {
                var clip = LoadClip(_queue.Dequeue());
                if (clip == null) continue;
                _voSource.clip = clip;
                _voSource.Play();
                yield return new WaitForSeconds(clip.length + 0.25f);
            }
            _seqRoutine = null;
        }

        private void PlayBark(string clipName)
        {
            var clip = LoadClip(clipName);
            if (clip == null || _barkSource == null) return;
            _barkSource.Stop();
            _barkSource.PlayOneShot(clip, 1.0f);
        }

        private AudioClip LoadClip(string clipName)
        {
            if (_cache.TryGetValue(clipName, out var cached)) return cached;
            var loaded = Resources.Load<AudioClip>("Audio/VO/" + clipName);
            _cache[clipName] = loaded;
            return loaded;
        }
    }
}
