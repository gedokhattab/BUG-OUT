using System;
using System.Collections.Generic;
using BugOut.Core;
using BugOut.Interaction;
using BugOut.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using UIH = BugOut.UI.UIHelper;

namespace BugOut.UI
{
    /// <summary>
    /// Reusable Coding Terminal UI: LEFT = Python Editor (Tab/Auto-indent, Cheat Sheet, Drafts, Reset) |
    /// RIGHT = Task Prompt, Exploit Banner, 3-Tier Hints, and Live Judge Verdict.
    /// </summary>
    public class TerminalUI : MonoBehaviour
    {
        public static TerminalUI Instance { get; private set; }
        public event Action<Terminal, TaskId, string, bool> OnCodeSubmitted;
        public bool IsOpen { get; private set; }

        private VisualElement _backdrop, _dualChoiceBar, _exploitBanner, _verdictBox;
        private Label _titleLbl, _subLbl, _tokenLbl, _promptLbl, _exploitLbl, _hintLbl, _verdictHead, _verdictDet, _cheatLbl;
        private Button _tabPurgeBtn, _tabWipeBtn, _submitBtn, _resetBtn, _promptTabBtn, _intelTabBtn;
        private TextField _codeField;
        private ScrollView _cheatSheet, _promptScroll, _hintScroll;

        private Terminal _activeTerminal;
        private TaskSpec _activeSpec;
        private PlayerMovement _walker;
        private bool _usingEasyWipeTab, _showingIntel;
        private int _openedFrame;
        private float _fontSize = 15f;
        private readonly Dictionary<string, string> _drafts = new Dictionary<string, string>();
        private string _prevCodeText = "";

        public static TerminalUI EnsureInstance()
        {
            if (Instance != null) return Instance;
            var ex = FindFirstObjectByType<TerminalUI>();
            Instance = ex != null ? ex : new GameObject("BugOut_TerminalUIController").AddComponent<TerminalUI>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this; DontDestroyOnLoad(gameObject);
            BuildUI();
        }

        public void OpenTerminal(Terminal terminal, PlayerMovement walker, Vector3 camPos, Quaternion camRot)
        {
            UIH.EnsureEventSystem();
            if (_backdrop == null) BuildUI();
            _activeTerminal = terminal; _activeSpec = TaskCatalog.Get(terminal.taskId); _walker = walker;
            _usingEasyWipeTab = false; _openedFrame = Time.frameCount;

            _backdrop.EnableInClassList("theme-damon", _activeSpec.IsDamonVoice || terminal.overrideDamonTheme);
            RefreshTaskView();
            SetCheatSheetVisible(false);
            UIH.SetVisible(_backdrop, true);
            IsOpen = true;

            if (_walker != null) { _walker.SetCameraFocus(camPos, camRot); _walker.SetInputLocked(true, true); }
            UIH.SetCursor(true);
            _codeField.schedule.Execute(() =>
            {
                if (!IsOpen || _codeField == null) return;
                UIH.SetCursor(true);
                _codeField.Focus();
                int len = _codeField.value != null ? _codeField.value.Length : 0;
                _codeField.SelectRange(len, len);
            }).ExecuteLater(20);
        }

        public void CloseTerminal()
        {
            SaveCurrentDraft();
            IsOpen = false;
            UIH.SetVisible(_backdrop, false);
            if (_walker != null) { _walker.ClearCameraFocus(); _walker.SetInputLocked(false); }
            _activeTerminal = null;
        }

        public void SetVerdictOutput(string header, string details, Color accent)
        {
            if (_verdictBox == null) return;
            _verdictHead.text = header; _verdictHead.style.color = Color.Lerp(Color.white, accent, 0.45f);
            _verdictDet.text = details;
            Color dim = new Color(accent.r, accent.g, accent.b, 0.45f);
            _verdictBox.style.borderLeftColor = accent;
            _verdictBox.style.borderTopColor = _verdictBox.style.borderRightColor = _verdictBox.style.borderBottomColor = dim;
            _verdictBox.style.backgroundColor = new Color(accent.r * 0.13f, accent.g * 0.13f, accent.b * 0.13f, 0.95f);
        }

        private void Update()
        {
            if (!IsOpen || Time.frameCount == _openedFrame) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (_cheatSheet.style.display == DisplayStyle.Flex) SetCheatSheetVisible(false);
                else CloseTerminal();
                return;
            }
            if ((kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed) && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                HandleSubmitClicked();
        }

        private void OnCodeKeyDown(KeyDownEvent evt)
        {
            if (!IsOpen) return;
            if ((evt.ctrlKey || evt.commandKey) && (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter))
            {
                evt.StopImmediatePropagation(); _codeField.focusController?.IgnoreEvent(evt); HandleSubmitClicked(); return;
            }
            if (evt.keyCode == KeyCode.Tab || evt.character == '\t')
            {
                evt.StopImmediatePropagation(); _codeField.focusController?.IgnoreEvent(evt);
                string cur = _codeField.value ?? "";
                int a = Mathf.Min(Mathf.Clamp(_codeField.cursorIndex, 0, cur.Length), Mathf.Clamp(_codeField.selectIndex, 0, cur.Length));
                int b = Mathf.Max(Mathf.Clamp(_codeField.cursorIndex, 0, cur.Length), Mathf.Clamp(_codeField.selectIndex, 0, cur.Length));
                SetCodeText(cur.Substring(0, a) + "    " + cur.Substring(b), a + 4, true);
            }
        }

        private void OnCodeNavMove(NavigationMoveEvent evt)
        {
            if (evt.direction == NavigationMoveEvent.Direction.Next || evt.direction == NavigationMoveEvent.Direction.Previous)
            { evt.StopImmediatePropagation(); _codeField.focusController?.IgnoreEvent(evt); }
        }

        private void OnCodeChanged(ChangeEvent<string> evt)
        {
            string s = evt.newValue ?? "";
            if (s.Contains("\t"))
            {
                int ti = s.IndexOf('\t'); string rep = s.Replace("\t", "    ");
                SetCodeText(rep, Mathf.Clamp(ti < _codeField.cursorIndex ? _codeField.cursorIndex + 3 : _codeField.cursorIndex, 0, rep.Length));
                return;
            }
            if (s.Length == _prevCodeText.Length + 1 && _codeField.cursorIndex > 0)
            {
                int pos = _codeField.cursorIndex;
                if (pos <= s.Length && s[pos - 1] == '\n')
                {
                    int pe = pos - 2, ps = pe >= 0 ? s.LastIndexOf('\n', pe) + 1 : 0;
                    string prev = pe >= ps ? s.Substring(ps, pe - ps + 1) : "";
                    int ind = 0; while (ind < prev.Length && prev[ind] == ' ') ind++;
                    if (prev.TrimEnd().EndsWith(":")) ind += 4;
                    if (ind > 0) { SetCodeText(s.Insert(pos, new string(' ', ind)), pos + ind); return; }
                }
            }
            _prevCodeText = s; UpdateTokenCounter(s);
        }

        private void SetCodeText(string text, int caret, bool immediate = false)
        {
            _prevCodeText = text; _codeField.SetValueWithoutNotify(text);
            if (immediate) _codeField.SelectRange(caret, caret);
            else _codeField.schedule.Execute(() => _codeField.SelectRange(caret, caret));
            UpdateTokenCounter(text);
        }

        private void UpdateTokenCounter(string code)
        {
            string par = _activeSpec != null && !_usingEasyWipeTab ? $"  (Par ≈ {_activeSpec.ParTokens})" : "";
            _tokenLbl.text = $"SIZE: {TaskCatalog.CountPythonTokens(code)} tokens{par}";
        }

        private void RefreshTaskView()
        {
            if (_activeSpec == null) return;
            var gs = GameManager.EnsureInstance();
            _titleLbl.text = _activeSpec.Title; _subLbl.text = _activeSpec.Subtitle;
            _dualChoiceBar.style.display = _activeSpec.HasDualChoiceTabs ? DisplayStyle.Flex : DisplayStyle.None;
            if (_activeSpec.HasDualChoiceTabs)
            {
                _tabPurgeBtn.EnableInClassList("choice-tab--purge-active", !_usingEasyWipeTab);
                _tabWipeBtn.EnableInClassList("choice-tab--wipe-active", _usingEasyWipeTab);
            }

            _showingIntel = false;
            RefreshRightPanel();

            bool hasExp = !string.IsNullOrEmpty(_activeSpec.ExploitId);
            _exploitBanner.style.display = hasExp ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasExp)
            {
                bool unl = gs.IsExploitUnlocked(_activeSpec.ExploitId);
                _exploitBanner.EnableInClassList("exploit-banner--unlocked", unl);
                _exploitLbl.text = unl ? $"EXPLOIT ACTIVE: {_activeSpec.ExploitDisplayName}  (Zero-Day eligible)"
                    : $"EXPLOIT SLOT: [LOCKED] — Explore room to unlock {_activeSpec.ExploitDisplayName}";
            }

            if (!_drafts.TryGetValue(DraftKey(), out string code))
                code = _usingEasyWipeTab && !string.IsNullOrEmpty(_activeSpec.AlternateStarterCode) ? _activeSpec.AlternateStarterCode : _activeSpec.StarterCode;
            SetLockedState(gs.IsTaskSolved(_activeSpec.Id));
            _prevCodeText = code; _codeField.SetValueWithoutNotify(code); UpdateTokenCounter(code);

            _hintLbl.text = "Select a Hint Tier above if you get stuck (exploring the room gives free intel).";
            _hintScroll.scrollOffset = Vector2.zero;
            SetVerdictOutput("TERMINAL READY", "Write your solution on the left and press RUN / SUBMIT (or Ctrl+Enter).",
                _activeSpec.IsDamonVoice ? new Color(1f, 0.05f, 0.32f) : new Color(0f, 0.94f, 1f));
        }

        public void LockActiveTaskAsSolved() => SetLockedState(true);

        private void SetLockedState(bool solved)
        {
            if (_codeField != null) _codeField.isReadOnly = solved;
            _submitBtn?.SetEnabled(!solved); _resetBtn?.SetEnabled(!solved);
            _tabPurgeBtn?.SetEnabled(!solved); _tabWipeBtn?.SetEnabled(!solved);
        }

        private void SwitchChoiceTab(bool easyWipe)
        {
            if (_usingEasyWipeTab == easyWipe || (_activeSpec != null && GameManager.EnsureInstance().IsTaskSolved(_activeSpec.Id))) return;
            SaveCurrentDraft(); _usingEasyWipeTab = easyWipe; RefreshTaskView();
        }

        private void RevealHint(int tier)
        {
            if (_activeSpec == null) return;
            if (tier >= 2 && GameManager.EnsureInstance().TryChargePaidHint(_activeSpec.Id, tier))
                AlertHUD.EnsureInstance().ReportHeat(0.5f, $"HINT T{tier}", "Terminal hint query raised Tower Heat (+0.5 Heat).");
            _hintLbl.text = tier == 1 ? _activeSpec.HintTier1 : _activeSpec.HintTier2;
            _hintScroll.scrollOffset = Vector2.zero;
        }

        private void HandleResetClicked()
        {
            if (_activeSpec == null || GameManager.EnsureInstance().IsTaskSolved(_activeSpec.Id)) return;
            string fresh = _usingEasyWipeTab && !string.IsNullOrEmpty(_activeSpec.AlternateStarterCode) ? _activeSpec.AlternateStarterCode : _activeSpec.StarterCode;
            _drafts[DraftKey()] = fresh; SetCodeText(fresh, fresh.Length); _codeField.Focus();
        }

        private void HandleSubmitClicked()
        {
            if (_activeSpec == null || GameManager.EnsureInstance().IsTaskSolved(_activeSpec.Id)) return;
            SaveCurrentDraft();
            OnCodeSubmitted?.Invoke(_activeTerminal, _activeSpec.Id, _codeField.value ?? "", _usingEasyWipeTab);
        }

        private void SwitchRightTab(bool showIntel) { _showingIntel = showIntel; RefreshRightPanel(); }

        private void RefreshRightPanel()
        {
            if (_activeSpec == null) return;
            var intel = GameManager.EnsureInstance().CollectedIntel;
            _promptTabBtn?.EnableInClassList("choice-tab--purge-active", !_showingIntel);
            if (_intelTabBtn != null)
            {
                _intelTabBtn.text = $"INTEL / BADGES ({intel.Count})";
                _intelTabBtn.EnableInClassList("choice-tab--purge-active", _showingIntel);
            }

            if (_showingIntel)
            {
                if (intel.Count == 0) _promptLbl.text = "NO INTEL COLLECTED YET.\n\nExplore the floor and click coworker badges, sticky notes, or whiteboards to save them here.";
                else
                {
                    var sb = new System.Text.StringBuilder();
                    foreach (var item in intel) sb.Append("=== ").Append(item.header).Append(" ===\n").Append(item.body).Append("\n\n");
                    _promptLbl.text = sb.ToString().TrimEnd();
                }
            }
            else
            {
                string body = _usingEasyWipeTab && !string.IsNullOrEmpty(_activeSpec.AlternatePromptBody) ? _activeSpec.AlternatePromptBody : _activeSpec.PromptBody;
                _promptLbl.text = $"{body}\n\n--- SAMPLE ---\n{_activeSpec.SampleBlock}\n\n--- CONSTRAINTS ---\n{_activeSpec.ConstraintsText}";
            }
            _promptScroll.scrollOffset = Vector2.zero;
        }

        private void AdjustFontSize(float delta)
        {
            _fontSize = Mathf.Clamp(_fontSize + delta, 12f, 24f);
            PlayerPrefs.SetFloat("BugOut_FontSize", _fontSize);
            ApplyFontSize();
        }

        private void ApplyFontSize()
        {
            if (_codeField != null) _codeField.style.fontSize = _fontSize;
            var inp = _codeField?.Q("unity-text-input"); if (inp != null) inp.style.fontSize = _fontSize;
            if (_promptLbl != null) _promptLbl.style.fontSize = _fontSize - 1f;
            if (_hintLbl != null) _hintLbl.style.fontSize = _fontSize - 1f;
            if (_verdictDet != null) _verdictDet.style.fontSize = _fontSize - 1f;
            if (_cheatLbl != null) _cheatLbl.style.fontSize = _fontSize - 1f;
        }

        private void SetCheatSheetVisible(bool v) { _cheatSheet.style.display = v ? DisplayStyle.Flex : DisplayStyle.None; if (v) _cheatSheet.scrollOffset = Vector2.zero; }
        private void SaveCurrentDraft() { if (_activeSpec != null && _codeField != null) _drafts[DraftKey()] = _codeField.value ?? ""; }
        public void ClearAllDrafts() => _drafts.Clear();
        private string DraftKey() => $"{_activeSpec.Id}_{(_usingEasyWipeTab ? "wipe" : "main")}";

        private void BuildUI()
        {
            var root = UIH.AttachRuntimeDocument(gameObject, 100f).rootVisualElement;
            _backdrop = UIH.Box(root, "bugout-backdrop"); UIH.SetVisible(_backdrop, false);
            var win = UIH.Box(_backdrop, "terminal-window");

            var hdr = UIH.Box(win, "terminal-header");
            var titles = UIH.Box(hdr, "header-titles");
            _titleLbl = UIH.Lbl(titles, "VANCE SYSTEMS // TERMINAL", true, "terminal-title");
            _subLbl = UIH.Lbl(titles, "", false, "terminal-subtitle");
            var hdrBtns = UIH.Box(hdr); hdrBtns.style.flexDirection = FlexDirection.Row;
            UIH.Btn(hdrBtns, "A-", () => AdjustFontSize(-2f), "btn").style.marginRight = 6f;
            UIH.Btn(hdrBtns, "A+", () => AdjustFontSize(2f), "btn").style.marginRight = 10f;
            UIH.Btn(hdrBtns, "EXIT [ESC]", CloseTerminal, "btn", "btn-exit");

            var body = UIH.Box(win, "terminal-body");
            var left = UIH.Box(body, "pane-left");
            _dualChoiceBar = UIH.Box(left, "dual-choice-bar"); _dualChoiceBar.style.display = DisplayStyle.None;
            _tabPurgeBtn = UIH.Btn(_dualChoiceBar, "[1] SURGICAL PURGE (Save Iris)", () => SwitchChoiceTab(false), "choice-tab", "choice-tab-left");
            _tabWipeBtn = UIH.Btn(_dualChoiceBar, "[2] ERASE EVERYTHING (2-Line Wipe)", () => SwitchChoiceTab(true), "choice-tab");

            var shell = UIH.Box(left, "code-editor-shell");
            _codeField = new TextField { multiline = true, isDelayed = false, selectAllOnFocus = false, selectAllOnMouseUp = false, verticalScrollerVisibility = ScrollerVisibility.Auto };
            _codeField.AddToClassList("code-field");
            _codeField.RegisterValueChangedCallback(OnCodeChanged);
            _codeField.RegisterCallback<KeyDownEvent>(OnCodeKeyDown, TrickleDown.TrickleDown);
            _codeField.RegisterCallback<NavigationMoveEvent>(OnCodeNavMove, TrickleDown.TrickleDown);
            shell.Add(_codeField);

            _cheatSheet = UIH.Scroll(shell, "cheatsheet-overlay"); _cheatSheet.style.display = DisplayStyle.None;
            _cheatLbl = UIH.Lbl(_cheatSheet, TaskCatalog.LanguageCheatSheet, false, "cheatsheet-text");

            var footer = UIH.Box(left, "left-footer");
            _tokenLbl = UIH.Lbl(footer, "SIZE: 0 tokens", true, "token-counter");
            var fBtns = UIH.Box(footer, "footer-buttons");
            UIH.Btn(fBtns, "CHEAT SHEET", () => SetCheatSheetVisible(_cheatSheet.style.display != DisplayStyle.Flex), "btn");
            _resetBtn = UIH.Btn(fBtns, "RESET", HandleResetClicked, "btn");
            _submitBtn = UIH.Btn(fBtns, "RUN / SUBMIT", HandleSubmitClicked, "btn", "btn-submit");

            var right = UIH.Box(body, "pane-right");
            var rightTabs = UIH.Box(right, "dual-choice-bar");
            _promptTabBtn = UIH.Btn(rightTabs, "TASK PROMPT", () => SwitchRightTab(false), "choice-tab", "choice-tab-left");
            _intelTabBtn = UIH.Btn(rightTabs, "INTEL / BADGES (0)", () => SwitchRightTab(true), "choice-tab");

            _promptScroll = UIH.Scroll(right, "prompt-scroll"); _promptLbl = UIH.Lbl(_promptScroll, "", false, "prompt-text");
            _exploitBanner = UIH.Box(right, "exploit-banner"); _exploitLbl = UIH.Lbl(_exploitBanner, "", true, "exploit-text");

            var hintRow = UIH.Box(right, "hint-row");
            UIH.Btn(hintRow, "HINT T1 (Free)", () => RevealHint(1), "hint-btn", "hint-btn-spacer");
            UIH.Btn(hintRow, "HINT T2 (+0.5)", () => RevealHint(2), "hint-btn");
            _hintScroll = UIH.Scroll(right, "hint-scroll"); _hintLbl = UIH.Lbl(_hintScroll, "", false, "hint-text");

            _verdictBox = UIH.Box(right, "verdict-box");
            _verdictHead = UIH.Lbl(_verdictBox, "TERMINAL READY", true, "verdict-header");
            _verdictDet = UIH.Lbl(_verdictBox, "", false, "verdict-details");

            _fontSize = PlayerPrefs.GetFloat("BugOut_FontSize", 15f);
            ApplyFontSize();
        }
    }
}
