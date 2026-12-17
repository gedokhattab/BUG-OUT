using System;
using System.Collections.Generic;
using BugOut.Core;
using BugOut.Interaction;
using BugOut.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace BugOut.UI
{
    /// <summary>
    /// Reusable Tron: Ares Coding Terminal UI (Unity 6 UI Toolkit).
    /// LEFT = Python Code Editor + Token Counter + Controls | RIGHT = Task Prompt + Exploit + 3-Tier Hints + Verdict.
    /// </summary>
    public class TerminalUIController : MonoBehaviour
    {
        public static TerminalUIController Instance { get; private set; }

        /// <summary>Milestone 2 Judge hooks here: (terminal, taskId, submittedCode, isEasyWipeTab).</summary>
        public event Action<CodingTerminalInteractable, BugOutTaskId, string, bool> OnCodeSubmitted;

        private VisualElement _backdrop;
        private Label _topTitleLabel, _topSubtitleLabel;
        private VisualElement _dualChoiceBar;
        private Button _tabPurgeBtn, _tabWipeBtn, _submitBtn, _resetBtn;
        private TextField _codeField;
        private Label _tokenCountLabel;
        private ScrollView _cheatSheetOverlay, _promptScroll, _hintScroll;
        private Label _promptLabel, _exploitLabel, _hintDisplayLabel;
        private VisualElement _exploitBanner, _verdictBox;
        private Label _verdictHeaderLabel, _verdictDetailsLabel;

        private CodingTerminalInteractable _activeTerminal;
        private BugOutTaskSpec _activeSpec;
        private BugOutFirstPersonWalker _walker;
        private bool _usingEasyWipeTab, _isOpen;
        private int _openedFrame;

        private readonly Dictionary<string, string> _drafts = new Dictionary<string, string>();
        private string _prevCodeText = "";

        public bool IsOpen => _isOpen;

        public static TerminalUIController EnsureInstance()
        {
            if (Instance != null) return Instance;
            var existing = FindFirstObjectByType<TerminalUIController>();
            Instance = existing != null ? existing : new GameObject("BugOut_TerminalUIController").AddComponent<TerminalUIController>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            BuildUI();
        }

        public void OpenTerminal(CodingTerminalInteractable terminal, BugOutFirstPersonWalker walker, Vector3 camFocusPos, Quaternion camFocusRot)
        {
            BugOutUIToolkitHelper.EnsureEventSystem();
            if (_backdrop == null) BuildUI();

            _activeTerminal = terminal;
            _activeSpec = BugOutTaskCatalog.Get(terminal.taskId);
            _walker = walker;
            _usingEasyWipeTab = false;
            _openedFrame = Time.frameCount;

            _backdrop.EnableInClassList("theme-damon", _activeSpec.IsDamonVoice || terminal.overrideDamonTheme);
            RefreshTaskView();

            SetCheatSheetVisible(false);
            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.pickingMode = PickingMode.Position;
            _isOpen = true;

            if (_walker != null)
            {
                _walker.SetCameraFocus(camFocusPos, camFocusRot);
                _walker.SetInputLocked(true, unlockCursor: true);
            }
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;

            _codeField.schedule.Execute(() =>
            {
                if (!_isOpen || _codeField == null) return;
                UnityEngine.Cursor.lockState = CursorLockMode.None;
                UnityEngine.Cursor.visible = true;
                _codeField.Focus();
                int len = _codeField.value != null ? _codeField.value.Length : 0;
                _codeField.SelectRange(len, len);
            }).ExecuteLater(20);
        }

        public void CloseTerminal()
        {
            SaveCurrentDraft();
            _isOpen = false;
            if (_backdrop != null)
            {
                _backdrop.style.display = DisplayStyle.None;
                _backdrop.pickingMode = PickingMode.Ignore;
            }
            if (_walker != null)
            {
                _walker.ClearCameraFocus();
                _walker.SetInputLocked(false);
            }
            _activeTerminal = null;
        }

        public void SetVerdictOutput(string header, string details, Color accent)
        {
            if (_verdictBox == null) return;
            _verdictHeaderLabel.text = header;
            _verdictHeaderLabel.style.color = Color.Lerp(Color.white, accent, 0.45f);
            _verdictDetailsLabel.text = details;
            Color dimBorder = new Color(accent.r, accent.g, accent.b, 0.45f);
            _verdictBox.style.borderLeftColor = accent;
            _verdictBox.style.borderTopColor = dimBorder;
            _verdictBox.style.borderRightColor = dimBorder;
            _verdictBox.style.borderBottomColor = dimBorder;
            _verdictBox.style.backgroundColor = new Color(accent.r * 0.13f, accent.g * 0.13f, accent.b * 0.13f, 0.95f);
        }

        private void Update()
        {
            if (!_isOpen || Time.frameCount == _openedFrame) return;
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (_cheatSheetOverlay.style.display == DisplayStyle.Flex) SetCheatSheetVisible(false);
                else CloseTerminal();
                return;
            }

            if ((kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed) &&
                (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            {
                HandleSubmitClicked();
            }
        }

        private void OnCodeKeyDown(KeyDownEvent evt)
        {
            if (!_isOpen) return;

            if ((evt.ctrlKey || evt.commandKey) && (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter))
            {
                evt.StopImmediatePropagation();
                _codeField.focusController?.IgnoreEvent(evt);
                HandleSubmitClicked();
                return;
            }

            if (evt.keyCode == KeyCode.Tab || evt.character == '\t')
            {
                evt.StopImmediatePropagation();
                _codeField.focusController?.IgnoreEvent(evt);
                InsertSpacesAtCaret(4);
            }
        }

        private void OnCodeNavigationMove(NavigationMoveEvent evt)
        {
            if (evt.direction == NavigationMoveEvent.Direction.Next ||
                evt.direction == NavigationMoveEvent.Direction.Previous)
            {
                evt.StopImmediatePropagation();
                _codeField.focusController?.IgnoreEvent(evt);
            }
        }

        private void OnCodeValueChanged(ChangeEvent<string> evt)
        {
            string newText = evt.newValue ?? "";

            if (newText.Contains("\t"))
            {
                int tabIdx = newText.IndexOf('\t');
                string replaced = newText.Replace("\t", "    ");
                int newCaret = Mathf.Clamp(tabIdx < _codeField.cursorIndex ? _codeField.cursorIndex + 3 : _codeField.cursorIndex, 0, replaced.Length);
                SetCodeText(replaced, newCaret);
                return;
            }

            // Auto-indent on Enter (+4 spaces if previous line ended with ':')
            if (newText.Length == _prevCodeText.Length + 1 && _codeField.cursorIndex > 0)
            {
                int pos = _codeField.cursorIndex;
                if (pos <= newText.Length && newText[pos - 1] == '\n')
                {
                    int prevEnd = pos - 2;
                    int prevStart = prevEnd >= 0 ? newText.LastIndexOf('\n', prevEnd) + 1 : 0;
                    string prevLine = prevEnd >= prevStart ? newText.Substring(prevStart, prevEnd - prevStart + 1) : "";

                    int indent = 0;
                    while (indent < prevLine.Length && prevLine[indent] == ' ') indent++;
                    if (prevLine.TrimEnd().EndsWith(":")) indent += 4;

                    if (indent > 0)
                    {
                        SetCodeText(newText.Insert(pos, new string(' ', indent)), pos + indent);
                        return;
                    }
                }
            }

            _prevCodeText = newText;
            UpdateTokenCounter(newText);
        }

        private void InsertSpacesAtCaret(int count)
        {
            string cur = _codeField.value ?? "";
            int start = Mathf.Min(Mathf.Clamp(_codeField.cursorIndex, 0, cur.Length), Mathf.Clamp(_codeField.selectIndex, 0, cur.Length));
            int end = Mathf.Max(Mathf.Clamp(_codeField.cursorIndex, 0, cur.Length), Mathf.Clamp(_codeField.selectIndex, 0, cur.Length));
            SetCodeText(cur.Substring(0, start) + new string(' ', count) + cur.Substring(end), start + count, immediateSelect: true);
        }

        private void SetCodeText(string text, int caretPos, bool immediateSelect = false)
        {
            _prevCodeText = text;
            _codeField.SetValueWithoutNotify(text);
            if (immediateSelect) _codeField.SelectRange(caretPos, caretPos);
            else _codeField.schedule.Execute(() => _codeField.SelectRange(caretPos, caretPos));
            UpdateTokenCounter(text);
        }

        private void UpdateTokenCounter(string code)
        {
            int tokens = BugOutTaskCatalog.CountPythonTokens(code);
            string parInfo = _activeSpec != null && !_usingEasyWipeTab ? $"  (Par ≈ {_activeSpec.ParTokens})" : "";
            _tokenCountLabel.text = $"SIZE: {tokens} tokens{parInfo}";
        }

        private void RefreshTaskView()
        {
            if (_activeSpec == null) return;
            var gs = GameStateManager.EnsureInstance();

            _topTitleLabel.text = _activeSpec.Title;
            _topSubtitleLabel.text = _activeSpec.Subtitle;
            _dualChoiceBar.style.display = _activeSpec.HasDualChoiceTabs ? DisplayStyle.Flex : DisplayStyle.None;
            if (_activeSpec.HasDualChoiceTabs)
            {
                _tabPurgeBtn.EnableInClassList("choice-tab--purge-active", !_usingEasyWipeTab);
                _tabWipeBtn.EnableInClassList("choice-tab--wipe-active", _usingEasyWipeTab);
            }

            string body = _usingEasyWipeTab && !string.IsNullOrEmpty(_activeSpec.AlternatePromptBody)
                ? _activeSpec.AlternatePromptBody : _activeSpec.PromptBody;
            _promptLabel.text = $"{body}\n\n--- SAMPLE ---\n{_activeSpec.SampleBlock}\n\n--- CONSTRAINTS ---\n{_activeSpec.ConstraintsText}";
            _promptScroll.scrollOffset = Vector2.zero;

            bool hasExploit = !string.IsNullOrEmpty(_activeSpec.ExploitId);
            _exploitBanner.style.display = hasExploit ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasExploit)
            {
                bool unlocked = gs.IsExploitUnlocked(_activeSpec.ExploitId);
                _exploitBanner.EnableInClassList("exploit-banner--unlocked", unlocked);
                _exploitLabel.text = unlocked
                    ? $"EXPLOIT ACTIVE: {_activeSpec.ExploitDisplayName}  (Zero-Day eligible)"
                    : $"EXPLOIT SLOT: [LOCKED] — Explore room to unlock {_activeSpec.ExploitDisplayName}";
            }

            if (!_drafts.TryGetValue(GetDraftKey(), out string code))
            {
                code = _usingEasyWipeTab && !string.IsNullOrEmpty(_activeSpec.AlternateStarterCode)
                    ? _activeSpec.AlternateStarterCode : _activeSpec.StarterCode;
            }
            bool solved = gs.IsTaskSolved(_activeSpec.Id);
            _codeField.isReadOnly = solved;
            _submitBtn?.SetEnabled(!solved);
            _resetBtn?.SetEnabled(!solved);
            _tabPurgeBtn?.SetEnabled(!solved);
            _tabWipeBtn?.SetEnabled(!solved);

            _prevCodeText = code;
            _codeField.SetValueWithoutNotify(code);
            UpdateTokenCounter(code);

            _hintDisplayLabel.text = "Select a Hint Tier above if you get stuck (exploring the room gives free intel).";
            _hintScroll.scrollOffset = Vector2.zero;
            SetVerdictOutput("TERMINAL READY", "Write your solution on the left and press RUN / SUBMIT (or Ctrl+Enter).",
                _activeSpec.IsDamonVoice ? new Color(1f, 0.05f, 0.32f) : new Color(0f, 0.94f, 1f));
        }

        private void SwitchChoiceTab(bool easyWipe)
        {
            if (_usingEasyWipeTab == easyWipe || (_activeSpec != null && GameStateManager.EnsureInstance().IsTaskSolved(_activeSpec.Id))) return;
            SaveCurrentDraft();
            _usingEasyWipeTab = easyWipe;
            RefreshTaskView();
        }

        public void LockActiveTaskAsSolved()
        {
            if (_codeField != null) _codeField.isReadOnly = true;
            if (_submitBtn != null) _submitBtn.SetEnabled(false);
            if (_resetBtn != null) _resetBtn.SetEnabled(false);
            if (_tabPurgeBtn != null) _tabPurgeBtn.SetEnabled(false);
            if (_tabWipeBtn != null) _tabWipeBtn.SetEnabled(false);
        }

        private void RevealHint(int tier)
        {
            if (_activeSpec == null) return;
            var gs = GameStateManager.EnsureInstance();
            if (gs.difficulty == DifficultyMode.Extreme)
            {
                _hintDisplayLabel.text = "EXTREME MODE: Paid hints are disabled — rely on in-world intel!";
                return;
            }
            if (tier >= 2 && gs.TryChargePaidHint(_activeSpec.Id, tier))
            {
                StealthAlertHUD.EnsureInstance().ReportHeat(0.5f, $"HINT T{tier}", "Terminal hint query raised Tower Heat (+0.5 Heat).");
            }
            _hintDisplayLabel.text = tier == 1 ? _activeSpec.HintTier1 : (tier == 2 ? _activeSpec.HintTier2 : _activeSpec.HintTier3);
            _hintScroll.scrollOffset = Vector2.zero;
        }

        private void HandleResetClicked()
        {
            if (_activeSpec == null || GameStateManager.EnsureInstance().IsTaskSolved(_activeSpec.Id)) return;
            string fresh = _usingEasyWipeTab && !string.IsNullOrEmpty(_activeSpec.AlternateStarterCode)
                ? _activeSpec.AlternateStarterCode : _activeSpec.StarterCode;
            _drafts[GetDraftKey()] = fresh;
            SetCodeText(fresh, fresh.Length);
            _codeField.Focus();
        }

        private void HandleSubmitClicked()
        {
            if (_activeSpec == null || GameStateManager.EnsureInstance().IsTaskSolved(_activeSpec.Id)) return;
            SaveCurrentDraft();
            OnCodeSubmitted?.Invoke(_activeTerminal, _activeSpec.Id, _codeField.value ?? "", _usingEasyWipeTab);
        }

        private void SetCheatSheetVisible(bool visible)
        {
            _cheatSheetOverlay.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (visible) _cheatSheetOverlay.scrollOffset = Vector2.zero;
        }

        private void SaveCurrentDraft()
        {
            if (_activeSpec != null && _codeField != null) _drafts[GetDraftKey()] = _codeField.value ?? "";
        }

        public void ClearAllDrafts() => _drafts.Clear();

        private string GetDraftKey() => $"{_activeSpec.Id}_{(_usingEasyWipeTab ? "wipe" : "main")}";

        // =====================================================================
        // COMPACT UI TOOLKIT TREE (LEFT = CODE EDITOR | RIGHT = TASK PROMPT)
        // =====================================================================
        private void BuildUI()
        {
            var doc = BugOutUIToolkitHelper.AttachRuntimeDocument(gameObject, sortingOrder: 100f);

            _backdrop = AddBox(doc.rootVisualElement, "bugout-backdrop");
            _backdrop.style.display = DisplayStyle.None;
            _backdrop.pickingMode = PickingMode.Ignore;

            var window = AddBox(_backdrop, "terminal-window");

            // Top header
            var header = AddBox(window, "terminal-header");
            var titles = AddBox(header, "header-titles");
            _topTitleLabel = AddLabel(titles, "VANCE SYSTEMS // TERMINAL", bold: true, "terminal-title");
            _topSubtitleLabel = AddLabel(titles, "", bold: false, "terminal-subtitle");
            AddBtn(header, "EXIT [ESC]", CloseTerminal, "btn", "btn-exit");

            var body = AddBox(window, "terminal-body");

            // LEFT PANE (57%): Choice Tabs + Code Editor + Footer
            var leftPane = AddBox(body, "pane-left");
            _dualChoiceBar = AddBox(leftPane, "dual-choice-bar");
            _dualChoiceBar.style.display = DisplayStyle.None;
            _tabPurgeBtn = AddBtn(_dualChoiceBar, "[1] SURGICAL PURGE (Save Iris)", () => SwitchChoiceTab(false), "choice-tab", "choice-tab-left");
            _tabWipeBtn = AddBtn(_dualChoiceBar, "[2] ERASE EVERYTHING (2-Line Wipe)", () => SwitchChoiceTab(true), "choice-tab");

            var editorShell = AddBox(leftPane, "code-editor-shell");
            _codeField = new TextField { multiline = true, isDelayed = false, selectAllOnFocus = false, selectAllOnMouseUp = false, verticalScrollerVisibility = ScrollerVisibility.Auto };
            _codeField.AddToClassList("code-field");
            _codeField.RegisterValueChangedCallback(OnCodeValueChanged);
            _codeField.RegisterCallback<KeyDownEvent>(OnCodeKeyDown, TrickleDown.TrickleDown);
            _codeField.RegisterCallback<NavigationMoveEvent>(OnCodeNavigationMove, TrickleDown.TrickleDown);
            editorShell.Add(_codeField);

            _cheatSheetOverlay = AddScroll(editorShell, "cheatsheet-overlay");
            _cheatSheetOverlay.style.display = DisplayStyle.None;
            AddLabel(_cheatSheetOverlay, BugOutTaskCatalog.LanguageCheatSheet, bold: false, "cheatsheet-text");

            var footer = AddBox(leftPane, "left-footer");
            _tokenCountLabel = AddLabel(footer, "SIZE: 0 tokens", bold: true, "token-counter");
            var footerBtns = AddBox(footer, "footer-buttons");
            AddBtn(footerBtns, "CHEAT SHEET", () => SetCheatSheetVisible(_cheatSheetOverlay.style.display != DisplayStyle.Flex), "btn");
            _resetBtn = AddBtn(footerBtns, "RESET", HandleResetClicked, "btn");
            _submitBtn = AddBtn(footerBtns, "RUN / SUBMIT", HandleSubmitClicked, "btn", "btn-submit");

            // RIGHT PANE (43%): Prompt + Exploit + Hints + Verdict
            var rightPane = AddBox(body, "pane-right");
            _promptScroll = AddScroll(rightPane, "prompt-scroll");
            _promptLabel = AddLabel(_promptScroll, "", bold: false, "prompt-text");

            _exploitBanner = AddBox(rightPane, "exploit-banner");
            _exploitLabel = AddLabel(_exploitBanner, "", bold: true, "exploit-text");

            var hintRow = AddBox(rightPane, "hint-row");
            AddBtn(hintRow, "HINT T1 (Free)", () => RevealHint(1), "hint-btn", "hint-btn-spacer");
            AddBtn(hintRow, "HINT T2 (+0.5)", () => RevealHint(2), "hint-btn", "hint-btn-spacer");
            AddBtn(hintRow, "HINT T3 (+0.5)", () => RevealHint(3), "hint-btn");

            _hintScroll = AddScroll(rightPane, "hint-scroll");
            _hintDisplayLabel = AddLabel(_hintScroll, "", bold: false, "hint-text");

            _verdictBox = AddBox(rightPane, "verdict-box");
            _verdictHeaderLabel = AddLabel(_verdictBox, "TERMINAL READY", bold: true, "verdict-header");
            _verdictDetailsLabel = AddLabel(_verdictBox, "", bold: false, "verdict-details");
        }

        private static VisualElement AddBox(VisualElement parent, params string[] classes)
        {
            var el = new VisualElement();
            foreach (string c in classes) el.AddToClassList(c);
            parent.Add(el);
            return el;
        }

        private static ScrollView AddScroll(VisualElement parent, params string[] classes)
        {
            var sv = new ScrollView(ScrollViewMode.Vertical);
            foreach (string c in classes) sv.AddToClassList(c);
            parent.Add(sv);
            return sv;
        }

        private static Label AddLabel(VisualElement parent, string text, bool bold, params string[] classes)
        {
            var lbl = new Label(text);
            foreach (string c in classes) lbl.AddToClassList(c);
            if (bold) BugOutUIToolkitHelper.ApplyFont(lbl, BugOutUIToolkitHelper.MonoBold);
            parent.Add(lbl);
            return lbl;
        }

        private static Button AddBtn(VisualElement parent, string text, Action onClick, params string[] classes)
        {
            var btn = new Button(onClick) { text = text };
            foreach (string c in classes) btn.AddToClassList(c);
            BugOutUIToolkitHelper.ApplyFont(btn, BugOutUIToolkitHelper.MonoBold);
            parent.Add(btn);
            return btn;
        }
    }
}
