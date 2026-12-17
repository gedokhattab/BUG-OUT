using System;
using System.Collections;
using BugOut.Core;
using BugOut.Player;
using BugOut.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace BugOut.UI
{
    /// <summary>
    /// Persistent stealth HUD: half-pip Heat bar (0.0..3.0), status/alert banners,
    /// 3/3 Guard Pursuit dispatch, and full-run BUSTED screen restarting from Level 1.
    /// </summary>
    public class StealthAlertHUD : MonoBehaviour
    {
        public static StealthAlertHUD Instance { get; private set; }

        /// <summary>Future video cutscene hook: true = Saved Iris ending, false = Total Wipe ending.</summary>
        public event Action<bool> OnEndingTriggered;

        private Label _alertLabel, _bannerTitle, _bannerBody, _bustedTitle, _bustedGuard, _bustedReason;
        private Button _bustedBtn;
        private VisualElement _pipRow, _banner, _bustedBackdrop;
        private Coroutine _bannerRoutine;
        private bool _lockdownDispatched, _bustedOpen, _endingOpen;

        public bool IsBustedOpen => _bustedOpen;
        public bool IsEndingOpen => _endingOpen;

        public static StealthAlertHUD EnsureInstance()
        {
            if (Instance != null) return Instance;
            var existing = FindFirstObjectByType<StealthAlertHUD>();
            Instance = existing != null ? existing : new GameObject("BugOut_StealthAlertHUD").AddComponent<StealthAlertHUD>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            BuildUI();

            var gs = GameStateManager.EnsureInstance();
            gs.OnAlertChanged -= RefreshPips;
            gs.OnAlertChanged += RefreshPips;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            RefreshPips(gs.alertPips, gs.maxAlertPips);
        }

        private void OnDestroy()
        {
            if (GameStateManager.Instance != null) GameStateManager.Instance.OnAlertChanged -= RefreshPips;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _lockdownDispatched = _bustedOpen = _endingOpen = false;
            if (_bustedBackdrop != null) { _bustedBackdrop.style.display = DisplayStyle.None; _bustedBackdrop.pickingMode = PickingMode.Ignore; }
            var gs = GameStateManager.EnsureInstance();
            RefreshPips(gs.alertPips, gs.maxAlertPips);
        }

        public void ReportDetection(string sourceName, string message, bool forceReset = false) =>
            ReportHeat(forceReset ? GameStateManager.EnsureInstance().maxAlertPips : 1f, sourceName, message);

        public void ReportHeat(float delta, string sourceName, string message)
        {
            if (_bustedOpen) return;
            var gs = GameStateManager.EnsureInstance();
            gs.AddAlertPip(delta);

            if (gs.IsMaxAlert) DispatchLockdownPursuit($"{sourceName} pushed Tower Heat to {gs.alertPips:0.#}/{gs.maxAlertPips:0.#}!");
            else ShowBanner($"{sourceName} // HEAT {gs.alertPips:0.#}/{gs.maxAlertPips:0.#}", message, 2.5f, true);
        }

        private void DispatchLockdownPursuit(string reason)
        {
            if (_lockdownDispatched || _bustedOpen) return;
            _lockdownDispatched = true;

            if (TerminalUIController.Instance != null && TerminalUIController.Instance.IsOpen) TerminalUIController.Instance.CloseTerminal();
            if (IntelOverlayUI.Instance != null && IntelOverlayUI.Instance.IsOpen) IntelOverlayUI.Instance.Close();
            if (BugOutGuardAI.DispatchFloorEnforcer(reason)) return;

            string sn = SceneManager.GetActiveScene().name;
            string who = sn.Contains("Level1") ? "HARU SATO" : (sn.Contains("Level2") ? "ARTHUR PENDELTON" : "AGENT FRANKIE RUSSO");
            ShowAlertBanner($"LOCKDOWN // {who} INBOUND", reason, 2.0f);
            StartCoroutine(FallbackBust(0.9f, who, reason));
        }

        private IEnumerator FallbackBust(float delay, string who, string reason)
        {
            yield return new WaitForSeconds(delay);
            if (!_bustedOpen) ShowBustedScreen(who, reason);
        }

        public void ShowBustedScreen(string guardName, string reason)
        {
            if (_bustedOpen || _endingOpen) return;
            if (_bustedBackdrop == null) BuildUI();
            _bustedOpen = true;

            if (TerminalUIController.Instance != null && TerminalUIController.Instance.IsOpen) TerminalUIController.Instance.CloseTerminal();
            if (IntelOverlayUI.Instance != null && IntelOverlayUI.Instance.IsOpen) IntelOverlayUI.Instance.Close();

            var gs = GameStateManager.EnsureInstance();
            if (!gs.IsMaxAlert) gs.AddAlertPip(gs.maxAlertPips);

            _bustedBackdrop.EnableInClassList("theme-damon", true);
            _bustedTitle.text = "BUSTED // SECURITY TERMINATION";
            _bustedTitle.style.color = new Color(1f, 0.14f, 0.36f);
            _bustedGuard.text = $"APPREHENDED BY {guardName.ToUpperInvariant()}";
            _bustedReason.text = $"{reason}\n\nYour badge has been confiscated and security escorted you out of Vance Tower.";
            _bustedBtn.text = "RESTART HEIST — LEVEL 1 [ENTER / R]";
            BugOutAudioManager.EnsureInstance().PlayGuardBusted();
            OpenModal();
        }

        public void ShowEndingScreen(bool savedIris)
        {
            if (_endingOpen) return;
            if (_bustedBackdrop == null) BuildUI();
            _endingOpen = true;
            OnEndingTriggered?.Invoke(savedIris);

            if (BugOutCutscenePlayer.EnsureInstance().PlayFolder("Ending", () => PresentEndingModal(savedIris)))
                return;
            PresentEndingModal(savedIris);
        }

        private void PresentEndingModal(bool savedIris)
        {
            _bustedBackdrop.EnableInClassList("theme-damon", !savedIris);
            _bustedTitle.text = savedIris ? "MISSION COMPLETE // IRIS SAVED" : "MISSION COMPLETE // TOTAL WIPE";
            _bustedTitle.style.color = savedIris ? new Color(0f, 0.94f, 1f) : new Color(1f, 0.45f, 0.2f);
            _bustedGuard.text = savedIris ? "DAMON PURGED — SURGICAL DETACHMENT VERIFIED" : "ALL AI PROCESSES ZEROED — SIGNAL LOST";
            _bustedReason.text = savedIris
                ? "You beat Victor Vance, bypassed the firewall, and detached Iris cleanly onto an external drive."
                : "Damon is gone, and Vance Systems' core is dark — but Iris's signal flatlined beside him.";
            _bustedBtn.text = "PLAY AGAIN — LEVEL 1 [ENTER / R]";
            OpenModal();
        }

        private void OpenModal()
        {
            if (BugOutMenuUI.Instance != null && BugOutMenuUI.Instance.IsOpen) BugOutMenuUI.Instance.Close();
            _bustedBackdrop.style.display = DisplayStyle.Flex;
            _bustedBackdrop.pickingMode = PickingMode.Position;
            var walker = GameObject.Find("Player_1stPerson")?.GetComponent<BugOutFirstPersonWalker>();
            if (walker != null) walker.SetInputLocked(true, unlockCursor: true);
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
        }

        private void RestartHeist()
        {
            _bustedOpen = _endingOpen = _lockdownDispatched = false;
            if (_bustedBackdrop != null) { _bustedBackdrop.style.display = DisplayStyle.None; _bustedBackdrop.pickingMode = PickingMode.Ignore; }
            Time.timeScale = 1f;
            AudioListener.pause = false;
            GameStateManager.EnsureInstance().ResetEntireRun();
            TerminalUIController.Instance?.ClearAllDrafts();
            UnityEngine.Cursor.lockState = CursorLockMode.Locked;
            UnityEngine.Cursor.visible = false;
            SceneManager.LoadScene("Level1_Lobby");
        }

        private void Update()
        {
            if ((!_bustedOpen && !_endingOpen) || BugOutCutscenePlayer.IsAnyPlaying) return;
            if (UnityEngine.Cursor.lockState != CursorLockMode.None || !UnityEngine.Cursor.visible)
            {
                UnityEngine.Cursor.lockState = CursorLockMode.None;
                UnityEngine.Cursor.visible = true;
            }
            var kb = Keyboard.current;
            if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.rKey.wasPressedThisFrame))
                RestartHeist();
        }

        public void ShowStatusBanner(string title, string msg, float dur = 3.5f) => ShowBanner(title, msg, dur, false);
        public void ShowAlertBanner(string title, string msg, float dur = 3.0f) => ShowBanner(title, msg, dur, true);

        private void RefreshPips(float pips, float maxPips)
        {
            if (_alertLabel == null || _pipRow == null) return;
            _alertLabel.text = $"HEAT {pips:0.#}/{maxPips:0.#}";
            Color c = pips <= 0.01f ? new Color(0f, 0.94f, 1f) : (pips < maxPips - 0.01f ? new Color(1f, 0.6f, 0f) : new Color(1f, 0f, 0.3f));
            _alertLabel.style.color = c;

            _pipRow.Clear();
            int slots = Mathf.RoundToInt(maxPips);
            for (int i = 0; i < slots; i++)
            {
                var slot = new VisualElement();
                slot.AddToClassList("hud-pip-slot");
                float fill = Mathf.Clamp01(pips - i);
                if (fill > 0.01f)
                {
                    var bar = new VisualElement();
                    bar.style.width = Length.Percent(fill * 100f);
                    bar.style.height = Length.Percent(100f);
                    bar.style.backgroundColor = c;
                    slot.Add(bar);
                }
                _pipRow.Add(slot);
            }
        }

        private void ShowBanner(string title, string body, float duration, bool isAlert)
        {
            if (_banner == null) BuildUI();
            _banner.style.backgroundColor = isAlert ? new Color(0.14f, 0.02f, 0.05f, 0.94f) : new Color(0.02f, 0.10f, 0.09f, 0.94f);
            _banner.style.borderLeftColor = isAlert ? new Color(1f, 0f, 0.3f) : new Color(0f, 1f, 0.4f);
            _bannerTitle.style.color = isAlert ? new Color(1f, 0.25f, 0.42f) : new Color(0f, 1f, 0.45f);
            _bannerTitle.text = title;
            _bannerBody.text = body;
            _banner.style.display = DisplayStyle.Flex;

            if (_bannerRoutine != null) StopCoroutine(_bannerRoutine);
            _bannerRoutine = StartCoroutine(HideBannerAfter(duration));
        }

        private IEnumerator HideBannerAfter(float s) { yield return new WaitForSeconds(s); if (_banner != null) _banner.style.display = DisplayStyle.None; }

        private void BuildUI()
        {
            var root = BugOutUIToolkitHelper.AttachRuntimeDocument(gameObject, sortingOrder: 130f).rootVisualElement;

            var hudBox = new VisualElement { pickingMode = PickingMode.Ignore };
            hudBox.AddToClassList("hud-heat-box");
            root.Add(hudBox);

            _alertLabel = new Label("HEAT 0/3");
            _alertLabel.AddToClassList("hud-heat-label");
            BugOutUIToolkitHelper.ApplyFont(_alertLabel, BugOutUIToolkitHelper.MonoBold);
            hudBox.Add(_alertLabel);

            _pipRow = new VisualElement();
            _pipRow.AddToClassList("hud-pip-row");
            hudBox.Add(_pipRow);

            _banner = new VisualElement { pickingMode = PickingMode.Ignore };
            _banner.AddToClassList("hud-banner");
            root.Add(_banner);

            _bannerTitle = new Label();
            _bannerTitle.AddToClassList("hud-banner-title");
            BugOutUIToolkitHelper.ApplyFont(_bannerTitle, BugOutUIToolkitHelper.MonoBold);
            _banner.Add(_bannerTitle);

            _bannerBody = new Label();
            _bannerBody.AddToClassList("hud-banner-body");
            _banner.Add(_bannerBody);

            _bustedBackdrop = new VisualElement { pickingMode = PickingMode.Ignore };
            _bustedBackdrop.AddToClassList("bugout-backdrop");
            _bustedBackdrop.AddToClassList("theme-damon");
            _bustedBackdrop.AddToClassList("busted-backdrop");
            root.Add(_bustedBackdrop);

            var card = new VisualElement();
            card.AddToClassList("intel-card");
            card.AddToClassList("busted-card");
            _bustedBackdrop.Add(card);

            _bustedTitle = new Label("BUSTED // SECURITY TERMINATION");
            _bustedTitle.AddToClassList("busted-title");
            BugOutUIToolkitHelper.ApplyFont(_bustedTitle, BugOutUIToolkitHelper.MonoBold);
            card.Add(_bustedTitle);

            _bustedGuard = new Label();
            _bustedGuard.AddToClassList("busted-guard");
            BugOutUIToolkitHelper.ApplyFont(_bustedGuard, BugOutUIToolkitHelper.MonoBold);
            card.Add(_bustedGuard);

            _bustedReason = new Label();
            _bustedReason.AddToClassList("busted-reason");
            card.Add(_bustedReason);

            var btnRow = new VisualElement();
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.justifyContent = Justify.Center;
            card.Add(btnRow);

            _bustedBtn = new Button(RestartHeist) { text = "RESTART HEIST — LEVEL 1 [ENTER / R]" };
            _bustedBtn.AddToClassList("btn"); _bustedBtn.AddToClassList("btn-submit"); _bustedBtn.AddToClassList("busted-btn");
            BugOutUIToolkitHelper.ApplyFont(_bustedBtn, BugOutUIToolkitHelper.MonoBold);
            btnRow.Add(_bustedBtn);

            var exitBtn = new Button(BugOutMenuUI.QuitGame) { text = "EXIT" };
            exitBtn.AddToClassList("btn"); exitBtn.AddToClassList("btn-exit"); exitBtn.AddToClassList("busted-btn");
            exitBtn.style.marginLeft = 12f;
            BugOutUIToolkitHelper.ApplyFont(exitBtn, BugOutUIToolkitHelper.MonoBold);
            btnRow.Add(exitBtn);
        }
    }
}
