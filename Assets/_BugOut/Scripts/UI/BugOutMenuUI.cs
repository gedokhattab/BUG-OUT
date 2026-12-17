using BugOut.Core;
using BugOut.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace BugOut.UI
{
    /// <summary>
    /// Minimal Tron-styled Main Menu (on Level 1 launch) & Pause Menu (ESC/P) with START/RESUME, RESTART, EXIT.
    /// Supports both Mouse clicks and Keyboard navigation (Up/Down/W/S + Enter/Space).
    /// </summary>
    public class BugOutMenuUI : MonoBehaviour
    {
        public static BugOutMenuUI Instance { get; private set; }
        public bool IsOpen { get; private set; }

        private UIDocument _doc;
        private VisualElement _backdrop;
        private Label _subtitle;
        private Button[] _buttons;
        private int _selectedIdx;
        private bool _isTitleMode, _titleShownOnce, _skipNextTitle, _otherModalPrevFrame;
        private string _pendingLevelAudio = "";

        public static BugOutMenuUI EnsureInstance()
        {
            if (Instance != null) return Instance;
            var existing = FindFirstObjectByType<BugOutMenuUI>();
            Instance = existing != null ? existing : new GameObject("BugOut_MenuUI").AddComponent<BugOutMenuUI>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            BuildUI();
            SetPanelOrder(-10f);
        }

        public bool TryOpenTitleMenu(string sceneName)
        {
            if (_skipNextTitle) { _skipNextTitle = false; return false; }
            if (_titleShownOnce || !sceneName.Contains("Level1")) return false;

            _titleShownOnce = true;
            _pendingLevelAudio = sceneName;
            Open(isTitle: true);
            return true;
        }

        public void Open(bool isTitle)
        {
            if (_backdrop == null) BuildUI();
            IsOpen = true;
            _isTitleMode = isTitle;
            SetPanelOrder(150f);

            _subtitle.text = isTitle ? "VANCE SYSTEMS // LESS IS MORE" : "SYSTEM PAUSED // VANCE TOWER";
            _buttons[0].text = isTitle ? "START" : "RESUME";
            SelectButton(0);

            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.pickingMode = PickingMode.Position;

            Time.timeScale = 0f;
            AudioListener.pause = true;

            var walker = GameObject.Find("Player_1stPerson")?.GetComponent<BugOutFirstPersonWalker>();
            if (walker != null) walker.SetInputLocked(true, unlockCursor: true);
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
        }

        public void Close()
        {
            if (!IsOpen) return;
            bool wasTitle = _isTitleMode;
            IsOpen = false;
            _isTitleMode = false;
            SetPanelOrder(-10f);

            if (_backdrop != null)
            {
                _backdrop.style.display = DisplayStyle.None;
                _backdrop.pickingMode = PickingMode.Ignore;
            }

            Time.timeScale = 1f;
            AudioListener.pause = false;

            var walker = GameObject.Find("Player_1stPerson")?.GetComponent<BugOutFirstPersonWalker>();
            if (walker != null) walker.SetInputLocked(false, unlockCursor: false);
            UnityEngine.Cursor.lockState = CursorLockMode.Locked;
            UnityEngine.Cursor.visible = false;

            if (!string.IsNullOrEmpty(_pendingLevelAudio))
            {
                string sn = _pendingLevelAudio;
                _pendingLevelAudio = "";
                if (wasTitle && BugOutCutscenePlayer.EnsureInstance().PlayFolder("Intro", () => BugOutAudioManager.EnsureInstance().OnLevelStarted(sn)))
                    return;
                BugOutAudioManager.EnsureInstance().OnLevelStarted(sn);
            }
        }

        private void OnRestartClicked()
        {
            _pendingLevelAudio = "";
            _skipNextTitle = true;
            IsOpen = false;
            _isTitleMode = false;
            SetPanelOrder(-10f);
            if (_backdrop != null) { _backdrop.style.display = DisplayStyle.None; _backdrop.pickingMode = PickingMode.Ignore; }

            Time.timeScale = 1f;
            AudioListener.pause = false;
            GameStateManager.EnsureInstance().ResetEntireRun();
            TerminalUIController.Instance?.ClearAllDrafts();
            UnityEngine.Cursor.lockState = CursorLockMode.Locked;
            UnityEngine.Cursor.visible = false;
            SceneManager.LoadScene("Level1_Lobby");
        }

        public static void QuitGame()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void Update()
        {
            bool otherOpen = BugOutCutscenePlayer.IsAnyPlaying
                || (TerminalUIController.Instance != null && TerminalUIController.Instance.IsOpen)
                || (IntelOverlayUI.Instance != null && IntelOverlayUI.Instance.IsOpen)
                || (StealthAlertHUD.Instance != null && (StealthAlertHUD.Instance.IsBustedOpen || StealthAlertHUD.Instance.IsEndingOpen));

            var kb = Keyboard.current;
            if (IsOpen)
            {
                if (UnityEngine.Cursor.lockState != CursorLockMode.None || !UnityEngine.Cursor.visible)
                {
                    UnityEngine.Cursor.lockState = CursorLockMode.None;
                    UnityEngine.Cursor.visible = true;
                }
                if (kb != null)
                {
                    if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) SelectButton((_selectedIdx + 1) % _buttons.Length);
                    else if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) SelectButton((_selectedIdx + _buttons.Length - 1) % _buttons.Length);
                    else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) ActivateSelected();
                    else if (!_isTitleMode && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame)) Close();
                }
                _otherModalPrevFrame = otherOpen;
                return;
            }

            bool togglePressed = kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame);
            if (togglePressed && !otherOpen && !_otherModalPrevFrame) Open(isTitle: false);
            _otherModalPrevFrame = otherOpen;
        }

        private void SelectButton(int idx)
        {
            _selectedIdx = idx;
            for (int i = 0; i < _buttons.Length; i++)
                _buttons[i].EnableInClassList("menu-btn--selected", i == idx);
        }

        private void ActivateSelected()
        {
            if (_selectedIdx == 0) Close();
            else if (_selectedIdx == 1) OnRestartClicked();
            else QuitGame();
        }

        private void SetPanelOrder(float order)
        {
            if (_doc == null) return;
            _doc.sortingOrder = order;
            if (_doc.panelSettings != null) _doc.panelSettings.sortingOrder = order;
        }

        private void BuildUI()
        {
            _doc = BugOutUIToolkitHelper.AttachRuntimeDocument(gameObject, sortingOrder: -10f);
            var root = _doc.rootVisualElement;

            _backdrop = new VisualElement { pickingMode = PickingMode.Ignore };
            _backdrop.AddToClassList("bugout-backdrop");
            _backdrop.AddToClassList("menu-backdrop");
            root.Add(_backdrop);

            var card = new VisualElement();
            card.AddToClassList("intel-card");
            card.AddToClassList("menu-card");
            _backdrop.Add(card);

            var title = new Label("BUG OUT");
            title.AddToClassList("menu-title");
            BugOutUIToolkitHelper.ApplyFont(title, BugOutUIToolkitHelper.MonoBold);
            card.Add(title);

            _subtitle = new Label("VANCE SYSTEMS // LESS IS MORE");
            _subtitle.AddToClassList("menu-subtitle");
            BugOutUIToolkitHelper.ApplyFont(_subtitle, BugOutUIToolkitHelper.MonoBold);
            card.Add(_subtitle);

            _buttons = new[]
            {
                MakeMenuButton("START", "btn-submit", 0, Close),
                MakeMenuButton("RESTART", "", 1, OnRestartClicked),
                MakeMenuButton("EXIT", "btn-exit", 2, QuitGame)
            };
            foreach (var b in _buttons) card.Add(b);

            var controls = new Label("WASD Move  |  Shift Sprint  |  Ctrl/C Crouch  |  Q/E Lean\nLeft-Click Interact  |  ESC Pause Menu  |  Up/Down + Enter");
            controls.AddToClassList("menu-controls");
            card.Add(controls);
        }

        private Button MakeMenuButton(string text, string extraClass, int idx, System.Action onClick)
        {
            var b = new Button(onClick) { text = text };
            b.AddToClassList("btn");
            b.AddToClassList("menu-btn");
            if (!string.IsNullOrEmpty(extraClass)) b.AddToClassList(extraClass);
            b.RegisterCallback<PointerEnterEvent>(_ => SelectButton(idx));
            BugOutUIToolkitHelper.ApplyFont(b, BugOutUIToolkitHelper.MonoBold);
            return b;
        }
    }
}
