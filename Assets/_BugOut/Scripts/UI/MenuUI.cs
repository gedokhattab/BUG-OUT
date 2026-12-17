using BugOut.Core;
using BugOut.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using UIH = BugOut.UI.UIHelper;

namespace BugOut.UI
{
    /// <summary>
    /// Minimal Main Menu (on Level 1 launch) & Pause Menu (ESC/P) with START/RESUME, RESTART, EXIT.
    /// </summary>
    public class MenuUI : MonoBehaviour
    {
        public static MenuUI Instance { get; private set; }
        public bool IsOpen { get; private set; }

        private UIDocument _doc;
        private VisualElement _backdrop;
        private Label _subtitle;
        private Button _startBtn;
        private bool _isTitleMode, _titleShownOnce, _skipNextTitle, _otherModalPrevFrame;
        private string _pendingLevelAudio = "";

        public static MenuUI EnsureInstance()
        {
            if (Instance != null) return Instance;
            var ex = FindFirstObjectByType<MenuUI>();
            Instance = ex != null ? ex : new GameObject("BugOut_MenuUI").AddComponent<MenuUI>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this; DontDestroyOnLoad(gameObject);
            AudioListener.volume = PlayerPrefs.GetFloat("BugOut_Volume", 1f);
            BuildUI();
            UIH.SetOrder(_doc, -10f);
        }

        public bool TryOpenTitleMenu(string sceneName)
        {
            if (_skipNextTitle) { _skipNextTitle = false; return false; }
            if (_titleShownOnce || !sceneName.Contains("Level1")) return false;
            _titleShownOnce = true; _pendingLevelAudio = sceneName;
            Open(true);
            return true;
        }

        public void Open(bool isTitle)
        {
            if (_backdrop == null) BuildUI();
            IsOpen = true; _isTitleMode = isTitle;
            UIH.SetOrder(_doc, 150f);
            _subtitle.text = isTitle ? "VANCE SYSTEMS // LESS IS MORE" : "SYSTEM PAUSED // VANCE TOWER";
            _startBtn.text = isTitle ? "START" : "RESUME";
            UIH.SetVisible(_backdrop, true);

            Time.timeScale = 0f; AudioListener.pause = true;
            var walker = GameObject.Find("Player_1stPerson")?.GetComponent<PlayerMovement>();
            if (walker != null) walker.SetInputLocked(true, true);
            UIH.SetCursor(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            bool wasTitle = _isTitleMode;
            IsOpen = _isTitleMode = false;
            UIH.SetOrder(_doc, -10f);
            UIH.SetVisible(_backdrop, false);

            Time.timeScale = 1f; AudioListener.pause = false;
            var walker = GameObject.Find("Player_1stPerson")?.GetComponent<PlayerMovement>();
            if (walker != null) walker.SetInputLocked(false, false);
            UIH.SetCursor(false);

            if (!string.IsNullOrEmpty(_pendingLevelAudio))
            {
                string sn = _pendingLevelAudio; _pendingLevelAudio = "";
                if (wasTitle && CutscenePlayer.EnsureInstance().PlayFolder("Intro", () => AudioManager.EnsureInstance().OnLevelStarted(sn)))
                    return;
                AudioManager.EnsureInstance().OnLevelStarted(sn);
            }
        }

        private void OnRestartClicked()
        {
            _pendingLevelAudio = ""; _skipNextTitle = true; IsOpen = _isTitleMode = false;
            UIH.SetOrder(_doc, -10f); UIH.SetVisible(_backdrop, false);
            Time.timeScale = 1f; AudioListener.pause = false;
            GameManager.EnsureInstance().ResetEntireRun();
            TerminalUI.Instance?.ClearAllDrafts();
            UIH.SetCursor(false);
            SceneManager.LoadScene("Level1_Lobby");
        }

        public static void QuitGame()
        {
            Time.timeScale = 1f; AudioListener.pause = false;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void Update()
        {
            bool otherOpen = CutscenePlayer.IsAnyPlaying
                || (TerminalUI.Instance != null && TerminalUI.Instance.IsOpen)
                || (AlertHUD.Instance != null && (AlertHUD.Instance.IsBustedOpen || AlertHUD.Instance.IsEndingOpen));

            var kb = Keyboard.current;
            bool toggle = kb != null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame);
            if (IsOpen)
            {
                UIH.EnsureCursorUnlocked();
                if (!_isTitleMode && toggle) Close();
            }
            else if (toggle && !otherOpen && !_otherModalPrevFrame) Open(false);
            _otherModalPrevFrame = otherOpen;
        }

        private void BuildUI()
        {
            _doc = UIH.AttachRuntimeDocument(gameObject, -10f);
            _backdrop = UIH.Box(_doc.rootVisualElement, "bugout-backdrop", "menu-backdrop");
            UIH.SetVisible(_backdrop, false);
            var card = UIH.Box(_backdrop, "intel-card", "menu-card");
            UIH.Lbl(card, "BUG OUT", true, "menu-title");
            _subtitle = UIH.Lbl(card, "VANCE SYSTEMS // LESS IS MORE", true, "menu-subtitle");
            _startBtn = UIH.Btn(card, "START", Close, "btn", "menu-btn", "btn-submit");
            UIH.Btn(card, "RESTART", OnRestartClicked, "btn", "menu-btn");
            UIH.Btn(card, "EXIT", QuitGame, "btn", "menu-btn", "btn-exit");

            var volRow = UIH.Box(card);
            volRow.style.flexDirection = FlexDirection.Row; volRow.style.alignItems = Align.Center; volRow.style.marginTop = 10f;
            var volLbl = UIH.Lbl(volRow, $"VOLUME {Mathf.RoundToInt(AudioListener.volume * 100f)}%", true);
            volLbl.style.width = 130f; volLbl.style.fontSize = 13f; volLbl.style.color = new Color(0f, 0.94f, 1f);
            var volSlider = new Slider(0f, 1f) { value = AudioListener.volume };
            volSlider.style.flexGrow = 1f;
            volSlider.RegisterValueChangedCallback(e =>
            {
                AudioListener.volume = e.newValue;
                PlayerPrefs.SetFloat("BugOut_Volume", e.newValue);
                volLbl.text = $"VOLUME {Mathf.RoundToInt(e.newValue * 100f)}%";
            });
            volRow.Add(volSlider);

            UIH.Lbl(card, "WASD Move  |  Shift Sprint  |  Ctrl/C Crouch  |  Q/E Lean\nLeft-Click Interact  |  ESC Pause Menu", false, "menu-controls");
        }
    }
}
