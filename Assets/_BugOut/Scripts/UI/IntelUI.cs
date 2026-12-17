using BugOut.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using UIH = BugOut.UI.UIHelper;

namespace BugOut.UI
{
    /// <summary>
    /// UI Toolkit modal card for inspecting in-world notes, coworker badges, and whiteboards.
    /// </summary>
    public class IntelUI : MonoBehaviour
    {
        public static IntelUI Instance { get; private set; }
        public bool IsOpen { get; private set; }

        private VisualElement _backdrop;
        private Label _headerLabel, _bodyLabel;
        private ScrollView _bodyScroll;
        private PlayerMovement _walker;
        private int _openedFrame;

        public static IntelUI EnsureInstance()
        {
            if (Instance != null) return Instance;
            var ex = FindFirstObjectByType<IntelUI>();
            Instance = ex != null ? ex : new GameObject("BugOut_IntelOverlayUI").AddComponent<IntelUI>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this; DontDestroyOnLoad(gameObject);
            BuildUI();
        }

        public void ShowCard(string header, string body, bool crimsonTheme, PlayerMovement walker)
        {
            UIH.EnsureEventSystem();
            if (_backdrop == null) BuildUI();
            _walker = walker; _openedFrame = Time.frameCount;

            _backdrop.EnableInClassList("theme-damon", crimsonTheme);
            _headerLabel.text = header; _bodyLabel.text = body; _bodyScroll.scrollOffset = Vector2.zero;
            UIH.SetVisible(_backdrop, true);
            IsOpen = true;

            if (_walker != null) _walker.SetInputLocked(true, true);
            UIH.SetCursor(true);
        }

        public void Close()
        {
            IsOpen = false;
            UIH.SetVisible(_backdrop, false);
            if (_walker != null) _walker.SetInputLocked(false);
        }

        private void Update()
        {
            if (IsOpen && Time.frameCount != _openedFrame && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                Close();
        }

        private void BuildUI()
        {
            var root = UIH.AttachRuntimeDocument(gameObject, 110f).rootVisualElement;
            _backdrop = UIH.Box(root, "bugout-backdrop"); UIH.SetVisible(_backdrop, false);
            var card = UIH.Box(_backdrop, "intel-card");
            _headerLabel = UIH.Lbl(card, "VANCE SYSTEMS // INTEL", true, "intel-header");
            _bodyScroll = UIH.Scroll(card, "intel-body-scroll");
            _bodyLabel = UIH.Lbl(_bodyScroll, "", false, "intel-body");
            var footer = UIH.Box(card, "intel-footer-row");
            UIH.Lbl(footer, "[ESC] or click CLOSE", false, "intel-footer-tag");
            UIH.Btn(footer, "CLOSE [ESC]", Close, "btn", "btn-exit");
        }
    }
}
