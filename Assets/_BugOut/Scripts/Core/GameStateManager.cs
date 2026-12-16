using System;
using System.Collections.Generic;
using UnityEngine;

namespace BugOut.Core
{
    public enum DifficultyMode { Easy, Medium, Hard, Extreme }

    public class GameStateManager : MonoBehaviour
    {
        public static GameStateManager Instance { get; private set; }
        public DifficultyMode difficulty = DifficultyMode.Medium;
        public bool damonActive;
        public float alertPips, maxAlertPips = 3f;

        private readonly HashSet<string> _exploits = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _coworkers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<BugOutTaskId> _hints = new HashSet<BugOutTaskId>();

        public event Action<float, float> OnAlertChanged;
        public int ScannedCoworkerCount => _coworkers.Count;
        public bool IsMaxAlert => alertPips >= maxAlertPips - 0.001f;

        public static GameStateManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var ex = FindFirstObjectByType<GameStateManager>();
            Instance = ex != null ? ex : new GameObject("BugOut_GameStateManager").AddComponent<GameStateManager>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            ApplyMaxPips();
        }

        private void ApplyMaxPips() => maxAlertPips = difficulty == DifficultyMode.Easy ? 5f : (difficulty == DifficultyMode.Extreme ? 2f : 3f);

        public bool IsExploitUnlocked(string id) => !string.IsNullOrEmpty(id) && (difficulty == DifficultyMode.Easy || _exploits.Contains(id));
        public void UnlockExploit(string id) { if (!string.IsNullOrEmpty(id)) _exploits.Add(id); }
        public void ScanCoworkerDesk(string name) { if (!string.IsNullOrEmpty(name)) _coworkers.Add(name); }
        public void MarkPaidHintUsed(BugOutTaskId id) => _hints.Add(id);

        public void AddAlertPip(float delta = 1f)
        {
            alertPips = Mathf.Clamp(Mathf.Round((alertPips + delta) * 2f) * 0.5f, 0f, maxAlertPips);
            OnAlertChanged?.Invoke(alertPips, maxAlertPips);
        }

        public void CoolDownOnLevelClear(float amount = 1f) => AddAlertPip(-Mathf.Abs(amount));

        public void ResetEntireRun()
        {
            damonActive = false;
            _exploits.Clear(); _coworkers.Clear(); _hints.Clear();
            ApplyMaxPips();
            alertPips = 0f;
            OnAlertChanged?.Invoke(alertPips, maxAlertPips);
        }
    }
}
