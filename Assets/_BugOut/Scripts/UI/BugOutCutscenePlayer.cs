using System;
using System.Collections;
using System.IO;
using BugOut.Core;
using BugOut.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using UnityEngine.Video;
using UIH = BugOut.UI.BugOutUIToolkitHelper;

namespace BugOut.UI
{
    /// <summary>
    /// Fullscreen URP-safe VideoPlayer overlay for Intro and Ending cutscenes (StreamingAssets/Videos/<subfolder>/).
    /// </summary>
    public class BugOutCutscenePlayer : MonoBehaviour
    {
        public static BugOutCutscenePlayer Instance { get; private set; }
        public static bool IsAnyPlaying => Instance != null && Instance.IsPlaying;
        public bool IsPlaying { get; private set; }

        private UIDocument _doc;
        private VisualElement _backdrop;
        private VideoPlayer _vp;
        private AudioSource _audio;
        private RenderTexture _rt;
        private Coroutine _playRoutine;
        private Action _onComplete;
        private float _startedRealtime;
        private bool _clipEnded, _clipError;

        public static BugOutCutscenePlayer EnsureInstance()
        {
            if (Instance != null) return Instance;
            var ex = FindFirstObjectByType<BugOutCutscenePlayer>();
            Instance = ex != null ? ex : new GameObject("BugOut_CutscenePlayer").AddComponent<BugOutCutscenePlayer>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this; DontDestroyOnLoad(gameObject);
            SetupComponents();
        }

        private void OnDestroy() { if (_rt != null) { _rt.Release(); Destroy(_rt); } }

        public bool PlayFolder(string subfolder, Action onComplete = null)
        {
            string dir = Path.Combine(Application.streamingAssetsPath, "Videos", subfolder);
            string[] clips = Directory.Exists(dir) ? Directory.GetFiles(dir, "*.mp4") : Array.Empty<string>();
            if (clips.Length == 0) { onComplete?.Invoke(); return false; }
            Array.Sort(clips, StringComparer.OrdinalIgnoreCase);

            if (_playRoutine != null) StopCoroutine(_playRoutine);
            _onComplete = onComplete; IsPlaying = true; _startedRealtime = Time.unscaledTime;

            BugOutAudioManager.EnsureInstance().StopAllVO();
            Time.timeScale = 0f; AudioListener.pause = true;
            var walker = GameObject.Find("Player_1stPerson")?.GetComponent<BugOutFirstPersonWalker>();
            if (walker != null) walker.SetInputLocked(true, false);
            UIH.SetCursor(false);

            UIH.SetOrder(_doc, 200f);
            UIH.SetVisible(_backdrop, true);
            var prev = RenderTexture.active; RenderTexture.active = _rt; GL.Clear(true, true, Color.black); RenderTexture.active = prev;

            _playRoutine = StartCoroutine(PlayPlaylistRoutine(clips));
            return true;
        }

        private IEnumerator PlayPlaylistRoutine(string[] clips)
        {
            foreach (string path in clips)
            {
                _clipEnded = _clipError = false;
                _vp.Stop(); _vp.url = new Uri(path).AbsoluteUri; _vp.Prepare();
                float wait = 0f;
                while (!_vp.isPrepared && !_clipError && wait < 6f) { wait += Time.unscaledDeltaTime; yield return null; }
                if (_clipError || !_vp.isPrepared) continue;
                _vp.Play();
                while (!_clipEnded && !_clipError) yield return null;
            }
            Finish();
        }

        public void Skip() { if (IsPlaying) Finish(); }

        private void Finish()
        {
            if (_playRoutine != null) { StopCoroutine(_playRoutine); _playRoutine = null; }
            if (_vp != null) _vp.Stop();
            if (_audio != null) _audio.Stop();
            IsPlaying = false;
            UIH.SetOrder(_doc, -20f); UIH.SetVisible(_backdrop, false);

            Time.timeScale = 1f; AudioListener.pause = false;
            var walker = GameObject.Find("Player_1stPerson")?.GetComponent<BugOutFirstPersonWalker>();
            if (walker != null) walker.SetInputLocked(false, false);
            UIH.SetCursor(false);

            var cb = _onComplete; _onComplete = null;
            cb?.Invoke();
        }

        private void Update()
        {
            if (!IsPlaying || Time.unscaledTime - _startedRealtime < 0.35f) return;
            var kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)) Skip();
        }

        private void SetupComponents()
        {
            _rt = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32) { name = "BugOut_CutsceneRT" };
            _rt.Create();

            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false; _audio.spatialBlend = 0f; _audio.volume = 1f; _audio.ignoreListenerPause = true;

            _vp = gameObject.AddComponent<VideoPlayer>();
            _vp.playOnAwake = false; _vp.isLooping = false; _vp.skipOnDrop = true;
            _vp.source = VideoSource.Url; _vp.renderMode = VideoRenderMode.RenderTexture; _vp.targetTexture = _rt;
            _vp.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            _vp.audioOutputMode = VideoAudioOutputMode.AudioSource;
            _vp.EnableAudioTrack(0, true); _vp.SetTargetAudioSource(0, _audio);
            _vp.loopPointReached += _ => _clipEnded = true;
            _vp.errorReceived += (_, _) => _clipError = true;

            _doc = UIH.AttachRuntimeDocument(gameObject, -20f);
            _backdrop = UIH.Box(_doc.rootVisualElement, "cutscene-backdrop");
            UIH.SetVisible(_backdrop, false);
            var view = UIH.Box(_backdrop, "cutscene-video"); view.pickingMode = PickingMode.Ignore;
            view.style.backgroundImage = Background.FromRenderTexture(_rt);
            UIH.Lbl(_backdrop, "SPACE / ESC — SKIP CUTSCENE", true, "cutscene-skip");
        }
    }
}
