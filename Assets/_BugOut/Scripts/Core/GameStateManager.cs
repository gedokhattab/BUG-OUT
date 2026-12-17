using System;
using System.Collections.Generic;
using UnityEngine;

namespace BugOut.Core
{
    public enum FinalEndingChoice { None, SavedIris, WipedAll }

    public class GameStateManager : MonoBehaviour
    {
        public static GameStateManager Instance { get; private set; }
        public float alertPips, maxAlertPips = 3f;
        public FinalEndingChoice finalChoice = FinalEndingChoice.None;

        private readonly HashSet<string> _exploits = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _chargedHints = new HashSet<string>();
        private readonly HashSet<BugOutTaskId> _solvedTasks = new HashSet<BugOutTaskId>();

        public event Action<float, float> OnAlertChanged;
        public bool IsMaxAlert => alertPips >= maxAlertPips - 0.001f;

        public static GameStateManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var ex = FindFirstObjectByType<GameStateManager>();
            return Instance = ex != null ? ex : new GameObject("BugOut_GameStateManager").AddComponent<GameStateManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public bool IsTaskSolved(BugOutTaskId id) => _solvedTasks.Contains(id);
        public void MarkTaskSolved(BugOutTaskId id, bool usedEasyWipe = false)
        {
            _solvedTasks.Add(id);
            if (id == BugOutTaskId.Level3B_FinalChoice)
                finalChoice = usedEasyWipe ? FinalEndingChoice.WipedAll : FinalEndingChoice.SavedIris;
        }

        public bool IsExploitUnlocked(string id) => !string.IsNullOrEmpty(id) && _exploits.Contains(id);
        public void UnlockExploit(string id) { if (!string.IsNullOrEmpty(id)) _exploits.Add(id); }
        public bool TryChargePaidHint(BugOutTaskId id, int tier) => _chargedHints.Add($"{id}_T{tier}");
        public void CoolDownOnLevelClear(float amount = 1f) => AddAlertPip(-Mathf.Abs(amount));

        public void AddAlertPip(float delta = 1f)
        {
            alertPips = Mathf.Clamp(Mathf.Round((alertPips + delta) * 2f) * 0.5f, 0f, maxAlertPips);
            OnAlertChanged?.Invoke(alertPips, maxAlertPips);
        }

        public void ResetEntireRun()
        {
            finalChoice = FinalEndingChoice.None;
            _exploits.Clear(); _chargedHints.Clear(); _solvedTasks.Clear();
            alertPips = 0f;
            OnAlertChanged?.Invoke(alertPips, maxAlertPips);
        }
    }
}
