using BugOut.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BugOut.UI
{
    /// <summary>
    /// Crisp UI Toolkit modal card for inspecting in-world notes, coworker badges, and whiteboards.
    /// </summary>
    public class IntelOverlayUI : MonoBehaviour
    {
        public static IntelOverlayUI Instance { get; private set; }

        private VisualElement _backdrop;
        private Label _headerLabel;
        private ScrollView _bodyScroll;
        private Label _bodyLabel;
        private BugOutFirstPersonWalker _walker;
        private bool _isOpen;
        private int _openedFrame;

        public bool IsOpen => _isOpen;

        public static IntelOverlayUI EnsureInstance()
        {
            if (Instance != null) return Instance;
            var existing = FindFirstObjectByType<IntelOverlayUI>();
            Instance = existing != null ? existing : new GameObject("BugOut_IntelOverlayUI").AddComponent<IntelOverlayUI>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            BuildUI();
        }

        public void ShowCard(string header, string body, bool crimsonTheme, BugOutFirstPersonWalker walker)
        {
            BugOutUIToolkitHelper.EnsureEventSystem();
            if (_backdrop == null) BuildUI();

            _walker = walker;
            _openedFrame = Time.frameCount;

            _backdrop.EnableInClassList("theme-damon", crimsonTheme);
            _headerLabel.text = header;
            _bodyLabel.text = body;
            _bodyScroll.scrollOffset = Vector2.zero;

            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.pickingMode = PickingMode.Position;
            _isOpen = true;

            if (_walker != null) _walker.SetInputLocked(true, unlockCursor: true);
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
        }

        public void Close()
        {
            _isOpen = false;
            if (_backdrop != null)
            {
                _backdrop.style.display = DisplayStyle.None;
                _backdrop.pickingMode = PickingMode.Ignore;
            }
            if (_walker != null) _walker.SetInputLocked(false);
        }

        private void Update()
        {
            if (_isOpen && Time.frameCount != _openedFrame &&
                Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Close();
            }
        }

        private void BuildUI()
        {
            var doc = BugOutUIToolkitHelper.AttachRuntimeDocument(gameObject, sortingOrder: 110f);

            _backdrop = new VisualElement();
            _backdrop.AddToClassList("bugout-backdrop");
            _backdrop.style.display = DisplayStyle.None;
            _backdrop.pickingMode = PickingMode.Ignore;
            doc.rootVisualElement.Add(_backdrop);

            var card = new VisualElement();
            card.AddToClassList("intel-card");
            _backdrop.Add(card);

            _headerLabel = new Label("VANCE SYSTEMS // INTEL");
            _headerLabel.AddToClassList("intel-header");
            BugOutUIToolkitHelper.ApplyFont(_headerLabel, BugOutUIToolkitHelper.MonoBold);
            card.Add(_headerLabel);

            _bodyScroll = new ScrollView(ScrollViewMode.Vertical);
            _bodyScroll.AddToClassList("intel-body-scroll");
            card.Add(_bodyScroll);

            _bodyLabel = new Label();
            _bodyLabel.AddToClassList("intel-body");
            _bodyScroll.Add(_bodyLabel);

            var footerRow = new VisualElement();
            footerRow.AddToClassList("intel-footer-row");
            card.Add(footerRow);

            var escHint = new Label("[ESC] or click CLOSE");
            escHint.AddToClassList("intel-footer-tag");
            footerRow.Add(escHint);

            var closeBtn = new Button(Close) { text = "CLOSE [ESC]" };
            closeBtn.AddToClassList("btn");
            closeBtn.AddToClassList("btn-exit");
            BugOutUIToolkitHelper.ApplyFont(closeBtn, BugOutUIToolkitHelper.MonoBold);
            footerRow.Add(closeBtn);
        }
    }
}
