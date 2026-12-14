using System;
using System.Collections.Generic;
using UnityEngine;

namespace BugOut.Core
{
    public enum DifficultyMode { Easy, Medium, Hard, Extreme }

    public class GameStateManager : MonoBehaviour
    {
        public static GameStateManager Instance { get; private set; }

        [Header("Player & Tower State")]
        public DifficultyMode difficulty = DifficultyMode.Medium;
        public bool damonActive;
        public int alertPips;
        public int maxAlertPips = 3;

        private readonly HashSet<string> _unlockedExploits = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _scannedCoworkers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<BugOutTaskId> _paidHintUsed = new HashSet<BugOutTaskId>();

        public event Action<int, int> OnAlertChanged;
        public int ScannedCoworkerCount => _scannedCoworkers.Count;

        public static GameStateManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var existing = FindFirstObjectByType<GameStateManager>();
            Instance = existing != null ? existing : new GameObject("BugOut_GameStateManager").AddComponent<GameStateManager>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            maxAlertPips = difficulty switch
            {
                DifficultyMode.Easy => 5,
                DifficultyMode.Extreme => 2,
                _ => 3
            };
        }

        public bool IsExploitUnlocked(string exploitId) =>
            !string.IsNullOrEmpty(exploitId) && (difficulty == DifficultyMode.Easy || _unlockedExploits.Contains(exploitId));

        public void UnlockExploit(string exploitId)
        {
            if (!string.IsNullOrEmpty(exploitId)) _unlockedExploits.Add(exploitId);
        }

        public void ScanCoworkerDesk(string coworkerName)
        {
            if (!string.IsNullOrEmpty(coworkerName)) _scannedCoworkers.Add(coworkerName);
        }

        public void MarkPaidHintUsed(BugOutTaskId taskId) => _paidHintUsed.Add(taskId);
        public bool UsedPaidHint(BugOutTaskId taskId) => _paidHintUsed.Contains(taskId);

        public void AddAlertPip(int delta = 1)
        {
            alertPips = Mathf.Clamp(alertPips + delta, 0, maxAlertPips);
            OnAlertChanged?.Invoke(alertPips, maxAlertPips);
        }

        public void ResetRoomAlert()
        {
            alertPips = 0;
            OnAlertChanged?.Invoke(alertPips, maxAlertPips);
        }
    }
}
