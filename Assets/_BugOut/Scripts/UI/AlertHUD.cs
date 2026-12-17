using System;
using System.Collections;
using BugOut.Core;
using BugOut.Player;
using BugOut.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using UIH = BugOut.UI.UIHelper;

namespace BugOut.UI
{
    /// <summary>
    /// Persistent stealth HUD: half-pip Heat bar (0..3), banners, 3/3 pursuit dispatch, and BUSTED / Ending modals.
    /// </summary>
    public class AlertHUD : MonoBehaviour
    {
        public static AlertHUD Instance { get; private set; }
        public event Action<bool> OnEndingTriggered;
        public bool IsBustedOpen => _bustedOpen;
        public bool IsEndingOpen => _endingOpen;

        private Label _alertLbl, _banTitle, _banBody, _modTitle, _modGuard, _modReason;
        private Button _modBtn;
        private VisualElement _pipRow, _banner, _modalBackdrop;
        private Coroutine _bannerRoutine;
        private bool _lockdownDispatched, _bustedOpen, _endingOpen, _fullResetOnConfirm;

        public static AlertHUD EnsureInstance()
        {
            if (Instance != null) return Instance;
            var ex = FindFirstObjectByType<AlertHUD>();
            Instance = ex != null ? ex : new GameObject("BugOut_StealthAlertHUD").AddComponent<AlertHUD>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this; DontDestroyOnLoad(gameObject);
            BuildUI();
            var gs = GameManager.EnsureInstance();
            gs.OnAlertChanged -= RefreshPips; gs.OnAlertChanged += RefreshPips;
            SceneManager.sceneLoaded -= OnSceneLoaded; SceneManager.sceneLoaded += OnSceneLoaded;
            RefreshPips(gs.alertPips, gs.maxAlertPips);
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null) GameManager.Instance.OnAlertChanged -= RefreshPips;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _lockdownDispatched = _bustedOpen = _endingOpen = false;
            UIH.SetVisible(_modalBackdrop, false);
            var gs = GameManager.EnsureInstance();
            RefreshPips(gs.alertPips, gs.maxAlertPips);
        }

        public void ReportDetection(string src, string msg, bool forceReset = false) =>
            ReportHeat(forceReset ? GameManager.EnsureInstance().maxAlertPips : 1f, src, msg);

        public void ReportHeat(float delta, string src, string msg)
        {
            if (_bustedOpen) return;
            var gs = GameManager.EnsureInstance();
            gs.AddAlertPip(delta);
            if (gs.IsMaxAlert) DispatchLockdown($"{src} pushed Tower Heat to {gs.alertPips:0.#}/{gs.maxAlertPips:0.#}!");
            else ShowBanner($"{src} // HEAT {gs.alertPips:0.#}/{gs.maxAlertPips:0.#}", msg, 2.5f, true);
        }

        private void DispatchLockdown(string reason)
        {
            if (_lockdownDispatched || _bustedOpen) return;
            _lockdownDispatched = true;
            if (TerminalUI.Instance != null && TerminalUI.Instance.IsOpen) TerminalUI.Instance.CloseTerminal();
            if (GuardAI.DispatchFloorEnforcer(reason)) return;

            string sn = SceneManager.GetActiveScene().name;
            string who = sn.Contains("Level1") ? "HARU SATO" : (sn.Contains("Level2") ? "ARTHUR PENDELTON" : "AGENT FRANKIE RUSSO");
            ShowAlertBanner($"LOCKDOWN // {who} INBOUND", reason, 2.0f);
            StartCoroutine(FallbackBust(0.9f, who, reason));
        }

        private IEnumerator FallbackBust(float delay, string who, string reason)
        { yield return new WaitForSeconds(delay); if (!_bustedOpen) ShowBustedScreen(who, reason); }

        public void ShowBustedScreen(string guardName, string reason)
        {
            if (_bustedOpen || _endingOpen) return;
            if (_modalBackdrop == null) BuildUI();
            _bustedOpen = true;
            if (TerminalUI.Instance != null && TerminalUI.Instance.IsOpen) TerminalUI.Instance.CloseTerminal();

            var gs = GameManager.EnsureInstance();
            if (!gs.IsMaxAlert) gs.AddAlertPip(gs.maxAlertPips);
            _fullResetOnConfirm = gs.RegisterBust();
            int left = Mathf.Max(0, GameManager.MaxBusts - gs.bustsCount);

            _modalBackdrop.EnableInClassList("theme-damon", true);
            _modTitle.text = _fullResetOnConfirm
                ? $"BUSTED // {gs.bustsCount}/{GameManager.MaxBusts} STRIKES — LOCKOUT"
                : $"BUSTED // STRIKE {gs.bustsCount}/{GameManager.MaxBusts}";
            _modTitle.style.color = new Color(1f, 0.14f, 0.36f);
            _modGuard.text = $"APPREHENDED BY {guardName.ToUpperInvariant()}";
            _modReason.text = _fullResetOnConfirm
                ? $"{reason}\n\n3 busts reached — badge revoked! Restarting heist from Level 1."
                : $"{reason}\n\nCheckpoint active: retry this level ({left} strike{(left == 1 ? "" : "s")} left before returning to Level 1).";
            _modBtn.text = _fullResetOnConfirm ? "RESTART HEIST — LEVEL 1 [ENTER / R]" : "RETRY LEVEL CHECKPOINT [ENTER / R]";
            AudioManager.EnsureInstance().PlayGuardBusted();
            OpenModal();
        }

        public void ShowEndingScreen(bool savedIris)
        {
            if (_endingOpen) return;
            if (_modalBackdrop == null) BuildUI();
            _endingOpen = true;
            OnEndingTriggered?.Invoke(savedIris);
            if (!CutscenePlayer.EnsureInstance().PlayFolder("Ending", () => PresentEndingModal(savedIris)))
                PresentEndingModal(savedIris);
        }

        private void PresentEndingModal(bool savedIris)
        {
            _fullResetOnConfirm = true;
            _modalBackdrop.EnableInClassList("theme-damon", !savedIris);
            _modTitle.text = savedIris ? "MISSION COMPLETE // IRIS SAVED" : "MISSION COMPLETE // TOTAL WIPE";
            _modTitle.style.color = savedIris ? new Color(0f, 0.94f, 1f) : new Color(1f, 0.45f, 0.2f);
            _modGuard.text = savedIris ? "DAMON PURGED — SURGICAL DETACHMENT VERIFIED" : "ALL AI PROCESSES ZEROED — SIGNAL LOST";
            _modReason.text = savedIris
                ? "You beat Victor Vance, bypassed the firewall, and detached Iris cleanly onto an external drive."
                : "Damon is gone, and Vance Systems' core is dark — but Iris's signal flatlined beside him.";
            _modBtn.text = "PLAY AGAIN — LEVEL 1 [ENTER / R]";
            OpenModal();
        }

        private void OpenModal()
        {
            if (MenuUI.Instance != null && MenuUI.Instance.IsOpen) MenuUI.Instance.Close();
            UIH.SetVisible(_modalBackdrop, true);
            var walker = GameObject.Find("Player_1stPerson")?.GetComponent<PlayerMovement>();
            if (walker != null) walker.SetInputLocked(true, true);
            UIH.SetCursor(true);
        }

        private void RestartHeist()
        {
            _bustedOpen = _endingOpen = _lockdownDispatched = false;
            UIH.SetVisible(_modalBackdrop, false);
            Time.timeScale = 1f; AudioListener.pause = false;
            var gs = GameManager.EnsureInstance();
            UIH.SetCursor(false);

            if (_fullResetOnConfirm)
            {
                gs.ResetEntireRun();
                TerminalUI.Instance?.ClearAllDrafts();
                SceneManager.LoadScene("Level1_Lobby");
            }
            else
            {
                string cur = SceneManager.GetActiveScene().name;
                gs.ResetLevelCheckpoint(cur);
                SceneManager.LoadScene(cur);
            }
        }

        private void Update()
        {
            if ((!_bustedOpen && !_endingOpen) || CutscenePlayer.IsAnyPlaying) return;
            UIH.EnsureCursorUnlocked();
            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.rKey.wasPressedThisFrame))
                RestartHeist();
        }

        public void ShowStatusBanner(string title, string msg, float dur = 3.5f) => ShowBanner(title, msg, dur, false);
        public void ShowAlertBanner(string title, string msg, float dur = 3.0f) => ShowBanner(title, msg, dur, true);

        private void RefreshPips(float pips, float maxPips)
        {
            if (_alertLbl == null || _pipRow == null) return;
            _alertLbl.text = $"HEAT {pips:0.#}/{maxPips:0.#}";
            Color c = pips <= 0.01f ? new Color(0f, 0.94f, 1f) : (pips < maxPips - 0.01f ? new Color(1f, 0.6f, 0f) : new Color(1f, 0f, 0.3f));
            _alertLbl.style.color = c;
            _pipRow.Clear();
            for (int i = 0; i < Mathf.RoundToInt(maxPips); i++)
            {
                var slot = UIH.Box(_pipRow, "hud-pip-slot");
                float fill = Mathf.Clamp01(pips - i);
                if (fill > 0.01f)
                {
                    var bar = UIH.Box(slot);
                    bar.style.width = Length.Percent(fill * 100f); bar.style.height = Length.Percent(100f); bar.style.backgroundColor = c;
                }
            }
        }

        private void ShowBanner(string title, string body, float duration, bool isAlert)
        {
            if (_banner == null) BuildUI();
            _banner.style.backgroundColor = isAlert ? new Color(0.14f, 0.02f, 0.05f, 0.94f) : new Color(0.02f, 0.10f, 0.09f, 0.94f);
            _banner.style.borderLeftColor = isAlert ? new Color(1f, 0f, 0.3f) : new Color(0f, 1f, 0.4f);
            _banTitle.style.color = isAlert ? new Color(1f, 0.25f, 0.42f) : new Color(0f, 1f, 0.45f);
            _banTitle.text = title; _banBody.text = body; _banner.style.display = DisplayStyle.Flex;
            if (_bannerRoutine != null) StopCoroutine(_bannerRoutine);
            _bannerRoutine = StartCoroutine(HideBannerAfter(duration));
        }

        private IEnumerator HideBannerAfter(float s) { yield return new WaitForSeconds(s); if (_banner != null) _banner.style.display = DisplayStyle.None; }

        private void BuildUI()
        {
            var root = UIH.AttachRuntimeDocument(gameObject, 130f).rootVisualElement;
            var hudBox = UIH.Box(root, "hud-heat-box"); hudBox.pickingMode = PickingMode.Ignore;
            _alertLbl = UIH.Lbl(hudBox, "HEAT 0/3", true, "hud-heat-label");
            _pipRow = UIH.Box(hudBox, "hud-pip-row");

            _banner = UIH.Box(root, "hud-banner"); _banner.pickingMode = PickingMode.Ignore;
            _banTitle = UIH.Lbl(_banner, "", true, "hud-banner-title");
            _banBody = UIH.Lbl(_banner, "", false, "hud-banner-body");

            _modalBackdrop = UIH.Box(root, "bugout-backdrop", "theme-damon", "busted-backdrop");
            UIH.SetVisible(_modalBackdrop, false);
            var card = UIH.Box(_modalBackdrop, "intel-card", "busted-card");
            _modTitle = UIH.Lbl(card, "BUSTED // SECURITY TERMINATION", true, "busted-title");
            _modGuard = UIH.Lbl(card, "", true, "busted-guard");
            _modReason = UIH.Lbl(card, "", false, "busted-reason");

            var row = UIH.Box(card); row.style.flexDirection = FlexDirection.Row; row.style.justifyContent = Justify.Center;
            _modBtn = UIH.Btn(row, "RESTART HEIST — LEVEL 1 [ENTER / R]", RestartHeist, "btn", "btn-submit", "busted-btn");
            var exitBtn = UIH.Btn(row, "EXIT", MenuUI.QuitGame, "btn", "btn-exit", "busted-btn");
            exitBtn.style.marginLeft = 12f;
        }
    }
}
