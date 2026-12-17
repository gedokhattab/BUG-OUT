using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UIElements;

namespace BugOut.UI
{
    /// <summary>
    /// Shared Unity 6 UI Toolkit setup: PanelSettings with BugOutTheme.tss, RobotoMono fonts,
    /// persistent InputSystem EventSystem, and concise element factory helpers.
    /// </summary>
    public static class BugOutUIToolkitHelper
    {
        private static ThemeStyleSheet _theme;
        private static FontDefinition _monoRegular, _monoBold;
        private static bool _loaded;

        public static FontDefinition MonoBold { get { Load(); return _monoBold; } }

        public static UIDocument AttachRuntimeDocument(GameObject host, float sortingOrder)
        {
            Load();
            EnsureEventSystem();

            var ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.name = $"{host.name}_PanelSettings";
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1920, 1080);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 0.5f;
            ps.sortingOrder = sortingOrder;
            ps.clearColor = false;
            ps.clearDepthStencil = true;
            ps.themeStyleSheet = _theme != null ? _theme : ScriptableObject.CreateInstance<ThemeStyleSheet>();

            var doc = host.GetComponent<UIDocument>();
            if (doc == null) doc = host.AddComponent<UIDocument>();
            doc.sortingOrder = sortingOrder;
            doc.panelSettings = ps;
            if (doc.rootVisualElement != null)
            {
                doc.rootVisualElement.pickingMode = PickingMode.Ignore;
                ApplyFont(doc.rootVisualElement, _monoRegular);
            }
            return doc;
        }

        public static void SetOrder(UIDocument doc, float order)
        {
            if (doc == null) return;
            doc.sortingOrder = order;
            if (doc.panelSettings != null) doc.panelSettings.sortingOrder = order;
        }

        public static void SetVisible(VisualElement el, bool visible)
        {
            if (el == null) return;
            el.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            el.pickingMode = visible ? PickingMode.Position : PickingMode.Ignore;
        }

        public static void SetCursor(bool unlocked)
        {
            UnityEngine.Cursor.lockState = unlocked ? CursorLockMode.None : CursorLockMode.Locked;
            UnityEngine.Cursor.visible = unlocked;
        }

        public static void EnsureCursorUnlocked()
        {
            if (UnityEngine.Cursor.lockState != CursorLockMode.None || !UnityEngine.Cursor.visible) SetCursor(true);
        }

        public static VisualElement Box(VisualElement p, params string[] cls) => Add(p, new VisualElement(), false, cls);
        public static ScrollView Scroll(VisualElement p, params string[] cls) => Add(p, new ScrollView(ScrollViewMode.Vertical), false, cls);
        public static Label Lbl(VisualElement p, string text, bool bold, params string[] cls) => Add(p, new Label(text), bold, cls);
        public static Button Btn(VisualElement p, string text, Action onClick, params string[] cls) => Add(p, new Button(onClick) { text = text }, true, cls);

        private static T Add<T>(VisualElement parent, T el, bool bold, string[] classes) where T : VisualElement
        {
            foreach (string c in classes) if (!string.IsNullOrEmpty(c)) el.AddToClassList(c);
            if (bold) ApplyFont(el, MonoBold);
            parent.Add(el);
            return el;
        }

        public static void ApplyFont(VisualElement el, FontDefinition fontDef)
        {
            if (el != null && (fontDef.font != null || fontDef.fontAsset != null))
                el.style.unityFontDefinition = fontDef;
        }

        public static void EnsureEventSystem()
        {
            var es = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
            InputSystemUIInputModule uiMod;
            if (es == null)
            {
                var go = new GameObject("BugOut_EventSystem");
                es = go.AddComponent<EventSystem>();
                uiMod = go.AddComponent<InputSystemUIInputModule>();
                UnityEngine.Object.DontDestroyOnLoad(go);
            }
            else
            {
                if (es.transform.parent == null) UnityEngine.Object.DontDestroyOnLoad(es.gameObject);
                uiMod = es.GetComponent<InputSystemUIInputModule>();
                if (uiMod == null) uiMod = es.gameObject.AddComponent<InputSystemUIInputModule>();
            }
            if (uiMod != null && uiMod.actionsAsset == null) uiMod.AssignDefaultActions();
        }

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            _theme = Resources.Load<ThemeStyleSheet>("UI/BugOutTheme");
            Font reg = Resources.Load<Font>("UI/Fonts/RobotoMono-Regular") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Font bold = Resources.Load<Font>("UI/Fonts/RobotoMono-Bold") ?? reg;
            _monoRegular = FontDefinition.FromFont(reg);
            _monoBold = FontDefinition.FromFont(bold);
        }
    }
}
