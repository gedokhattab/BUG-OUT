using System.Collections;
using BugOut.Core;
using BugOut.Player;
using UnityEngine;
using UnityEngine.UIElements;

namespace BugOut.UI
{
    /// <summary>
    /// Persistent stealth HUD showing the 3-pip alert meter, spotted banners, and player checkpoint resets.
    /// </summary>
    public class StealthAlertHUD : MonoBehaviour
    {
        public static StealthAlertHUD Instance { get; private set; }

        private Label _alertLabel;
        private VisualElement _pipContainer;
        private VisualElement _banner;
        private Label _bannerTitle;
        private Label _bannerBody;

        private Vector3 _spawnPosition;
        private Quaternion _spawnRotation = Quaternion.identity;
        private bool _hasSpawn;
        private Coroutine _bannerRoutine;
        private bool _resetting;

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
            gs.OnAlertChanged -= HandleAlertChanged;
            gs.OnAlertChanged += HandleAlertChanged;
            RefreshPips(gs.alertPips, gs.maxAlertPips);
        }

        private void OnDestroy()
        {
            if (GameStateManager.Instance != null)
                GameStateManager.Instance.OnAlertChanged -= HandleAlertChanged;
        }

        public void SetSpawnPoint(Vector3 pos, Quaternion rot)
        {
            _spawnPosition = pos;
            _spawnRotation = rot;
            _hasSpawn = true;
        }

        public void ReportDetection(string sourceName, string message, bool forceReset = false)
        {
            var gs = GameStateManager.EnsureInstance();
            gs.AddAlertPip(1);

            bool shouldReset = forceReset || gs.alertPips >= gs.maxAlertPips;
            string title = shouldReset ? $"{sourceName} // BREACH" : $"{sourceName} // ALERT ({gs.alertPips}/{gs.maxAlertPips})";
            ShowBanner(title, message, shouldReset ? 2.6f : 2.2f, isAlert: true);

            if (shouldReset && !_resetting)
            {
                StartCoroutine(ResetPlayerRoutine(gs));
            }
        }

        public void ShowStatusBanner(string title, string message, float duration = 3.5f)
        {
            ShowBanner(title, message, duration, isAlert: false);
        }

        private IEnumerator ResetPlayerRoutine(GameStateManager gs)
        {
            _resetting = true;
            var player = GameObject.Find("Player_1stPerson");
            var walker = player != null ? player.GetComponent<BugOutFirstPersonWalker>() : null;
            if (walker != null) walker.SetInputLocked(true, unlockCursor: false);

            yield return new WaitForSeconds(1.1f);

            if (player != null && _hasSpawn)
            {
                var cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                player.transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);
                if (cc != null) cc.enabled = true;
            }

            gs.ResetRoomAlert();
            if (walker != null) walker.SetInputLocked(false);
            _resetting = false;
        }

        private void HandleAlertChanged(int pips, int maxPips) => RefreshPips(pips, maxPips);

        private void RefreshPips(int pips, int maxPips)
        {
            if (_alertLabel == null || _pipContainer == null) return;

            _alertLabel.text = $"ALERT {pips}/{maxPips}";
            Color accent = pips <= 0
                ? new Color(0f, 0.94f, 1f, 1f)
                : (pips < maxPips ? new Color(1f, 0.6f, 0f, 1f) : new Color(1f, 0f, 0.3f, 1f));
            _alertLabel.style.color = accent;

            _pipContainer.Clear();
            for (int i = 0; i < maxPips; i++)
            {
                var pip = new VisualElement();
                pip.style.width = 22;
                pip.style.height = 8;
                pip.style.marginRight = 5;
                pip.style.borderTopLeftRadius = 2;
                pip.style.borderTopRightRadius = 2;
                pip.style.borderBottomLeftRadius = 2;
                pip.style.borderBottomRightRadius = 2;
                pip.style.backgroundColor = i < pips
                    ? new StyleColor(accent)
                    : new StyleColor(new Color(0.15f, 0.22f, 0.28f, 0.7f));
                _pipContainer.Add(pip);
            }
        }

        private void ShowBanner(string title, string body, float duration, bool isAlert = true)
        {
            if (_banner == null) BuildUI();
            _banner.style.backgroundColor = isAlert
                ? new Color(0.14f, 0.02f, 0.05f, 0.92f)
                : new Color(0.02f, 0.10f, 0.09f, 0.92f);
            _banner.style.borderLeftColor = isAlert
                ? new Color(1f, 0f, 0.3f, 1f)
                : new Color(0f, 1f, 0.4f, 1f);
            _bannerTitle.style.color = isAlert
                ? new Color(1f, 0.25f, 0.42f, 1f)
                : new Color(0f, 1f, 0.45f, 1f);
            _bannerTitle.text = title;
            _bannerBody.text = body;
            _banner.style.display = DisplayStyle.Flex;

            if (_bannerRoutine != null) StopCoroutine(_bannerRoutine);
            _bannerRoutine = StartCoroutine(HideBannerAfter(duration));
        }

        private IEnumerator HideBannerAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (_banner != null) _banner.style.display = DisplayStyle.None;
        }

        private void BuildUI()
        {
            var doc = BugOutUIToolkitHelper.AttachRuntimeDocument(gameObject, sortingOrder: 120f);
            var root = doc.rootVisualElement;

            var hudBox = new VisualElement();
            hudBox.pickingMode = PickingMode.Ignore;
            hudBox.style.position = Position.Absolute;
            hudBox.style.top = 20;
            hudBox.style.left = 24;
            hudBox.style.paddingLeft = 14;
            hudBox.style.paddingRight = 14;
            hudBox.style.paddingTop = 10;
            hudBox.style.paddingBottom = 10;
            hudBox.style.backgroundColor = new Color(0.03f, 0.05f, 0.08f, 0.78f);
            hudBox.style.borderLeftWidth = 3;
            hudBox.style.borderLeftColor = new Color(0f, 0.94f, 1f, 0.9f);
            root.Add(hudBox);

            _alertLabel = new Label("ALERT 0/3");
            _alertLabel.style.fontSize = 14;
            _alertLabel.style.marginBottom = 6;
            BugOutUIToolkitHelper.ApplyFont(_alertLabel, BugOutUIToolkitHelper.MonoBold);
            hudBox.Add(_alertLabel);

            _pipContainer = new VisualElement();
            _pipContainer.style.flexDirection = FlexDirection.Row;
            hudBox.Add(_pipContainer);

            _banner = new VisualElement();
            _banner.pickingMode = PickingMode.Ignore;
            _banner.style.display = DisplayStyle.None;
            _banner.style.position = Position.Absolute;
            _banner.style.top = 24;
            _banner.style.alignSelf = Align.Center;
            _banner.style.minWidth = 420;
            _banner.style.maxWidth = 680;
            _banner.style.paddingLeft = 18;
            _banner.style.paddingRight = 18;
            _banner.style.paddingTop = 12;
            _banner.style.paddingBottom = 12;
            _banner.style.backgroundColor = new Color(0.14f, 0.02f, 0.05f, 0.92f);
            _banner.style.borderLeftWidth = 4;
            _banner.style.borderLeftColor = new Color(1f, 0f, 0.3f, 1f);
            root.Add(_banner);

            _bannerTitle = new Label();
            _bannerTitle.style.fontSize = 15;
            _bannerTitle.style.color = new Color(1f, 0.25f, 0.42f, 1f);
            _bannerTitle.style.marginBottom = 4;
            BugOutUIToolkitHelper.ApplyFont(_bannerTitle, BugOutUIToolkitHelper.MonoBold);
            _banner.Add(_bannerTitle);

            _bannerBody = new Label();
            _bannerBody.style.fontSize = 13;
            _bannerBody.style.color = new Color(0.92f, 0.96f, 1f, 1f);
            _bannerBody.style.whiteSpace = WhiteSpace.Normal;
            _banner.Add(_bannerBody);
        }
    }
}
