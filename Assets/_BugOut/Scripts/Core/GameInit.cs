using BugOut.Judge;
using BugOut.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BugOut.Core
{
    public static class GameInit
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnFirstSceneLoaded()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            InitScene(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => InitScene(scene);

        private static void InitScene(Scene scene)
        {
            GameManager.EnsureInstance();
            UIHelper.EnsureEventSystem();
            CodeJudge.EnsureInstance().HookTerminal();
            AlertHUD.EnsureInstance();
            var menu = MenuUI.EnsureInstance();

            int kept = 0;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l != null && l.type != LightType.Directional && l.shadows != LightShadows.None && (l.type == LightType.Point || ++kept > 2))
                    l.shadows = LightShadows.None;

            if (!menu.TryOpenTitleMenu(scene.name))
                AudioManager.EnsureInstance().OnLevelStarted(scene.name);
        }
    }
}
