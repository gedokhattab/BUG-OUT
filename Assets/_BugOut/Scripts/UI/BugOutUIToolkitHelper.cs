using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UIElements;

namespace BugOut.UI
{
    /// <summary>
    /// Shared Unity 6 UI Toolkit setup: creates runtime PanelSettings with BugOutTheme.tss,
    /// loads RobotoMono SDF fonts, and ensures an active InputSystem EventSystem.
    /// </summary>
    public static class BugOutUIToolkitHelper
    {
        private static ThemeStyleSheet _theme;
        private static FontDefinition _monoRegular;
        private static FontDefinition _monoBold;
        private static bool _loaded;

        public static FontDefinition MonoRegular { get { Load(); return _monoRegular; } }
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

        public static void ApplyFont(VisualElement el, FontDefinition fontDef)
        {
            if (el != null && (fontDef.font != null || fontDef.fontAsset != null))
                el.style.unityFontDefinition = fontDef;
        }

        public static void EnsureEventSystem()
        {
            var es = Object.FindFirstObjectByType<EventSystem>();
            InputSystemUIInputModule uiMod;
            if (es == null)
            {
                var go = new GameObject("BugOut_EventSystem");
                es = go.AddComponent<EventSystem>();
                uiMod = go.AddComponent<InputSystemUIInputModule>();
                Object.DontDestroyOnLoad(go);
            }
            else
            {
                if (es.transform.parent == null) Object.DontDestroyOnLoad(es.gameObject);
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

            Font reg = Resources.Load<Font>("UI/Fonts/RobotoMono-Regular")
                       ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Font bold = Resources.Load<Font>("UI/Fonts/RobotoMono-Bold") ?? reg;

            _monoRegular = FontDefinition.FromFont(reg);
            _monoBold = FontDefinition.FromFont(bold);
        }
    }
}
