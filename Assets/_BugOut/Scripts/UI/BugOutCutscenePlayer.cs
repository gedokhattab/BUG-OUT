using System;
using System.Collections;
using System.IO;
using BugOut.Core;
using BugOut.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace BugOut.UI
{
    /// <summary>
    /// Fullscreen URP-safe VideoPlayer overlay for Intro and Ending cutscenes.
    /// Plays all sorted .mp4 clips from StreamingAssets/Videos/<subfolder>/ with native audio while gameplay is paused.
    /// </summary>
    public class BugOutCutscenePlayer : MonoBehaviour
    {
        public static BugOutCutscenePlayer Instance { get; private set; }
        public static bool IsAnyPlaying => Instance != null && Instance.IsPlaying;
        public bool IsPlaying { get; private set; }

        private UIDocument _doc;
        private VisualElement _backdrop, _videoView;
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
            var existing = FindFirstObjectByType<BugOutCutscenePlayer>();
            Instance = existing != null ? existing : new GameObject("BugOut_CutscenePlayer").AddComponent<BugOutCutscenePlayer>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SetupComponents();
        }

        private void OnDestroy()
        {
            if (_rt != null) { _rt.Release(); Destroy(_rt); }
        }

        public bool PlayFolder(string subfolder, Action onComplete = null)
        {
            string dir = Path.Combine(Application.streamingAssetsPath, "Videos", subfolder);
            if (!Directory.Exists(dir))
            {
                onComplete?.Invoke();
                return false;
            }

            string[] clips = Directory.GetFiles(dir, "*.mp4");
            if (clips.Length == 0)
            {
                onComplete?.Invoke();
                return false;
            }
            Array.Sort(clips, StringComparer.OrdinalIgnoreCase);

            if (_playRoutine != null) StopCoroutine(_playRoutine);
            _onComplete = onComplete;
            IsPlaying = true;
            _startedRealtime = Time.unscaledTime;

            BugOutAudioManager.EnsureInstance().StopAllVO();
            Time.timeScale = 0f;
            AudioListener.pause = true;

            var walker = GameObject.Find("Player_1stPerson")?.GetComponent<BugOutFirstPersonWalker>();
            if (walker != null) walker.SetInputLocked(true, unlockCursor: false);
            UnityEngine.Cursor.lockState = CursorLockMode.Locked;
            UnityEngine.Cursor.visible = false;

            SetPanelOrder(200f);
            _backdrop.style.display = DisplayStyle.Flex;
            _backdrop.pickingMode = PickingMode.Position;
            ClearRenderTexture();

            _playRoutine = StartCoroutine(PlayPlaylistRoutine(clips));
            return true;
        }

        private IEnumerator PlayPlaylistRoutine(string[] clips)
        {
            foreach (string path in clips)
            {
                _clipEnded = _clipError = false;
                _vp.Stop();
                _vp.url = new Uri(path).AbsoluteUri;
                _vp.Prepare();

                float waitT = 0f;
                while (!_vp.isPrepared && !_clipError && waitT < 6f)
                {
                    waitT += Time.unscaledDeltaTime;
                    yield return null;
                }
                if (_clipError || !_vp.isPrepared) continue;

                _vp.Play();
                while (!_clipEnded && !_clipError)
                    yield return null;
            }

            Finish();
        }

        public void Skip()
        {
            if (!IsPlaying) return;
            Finish();
        }

        private void Finish()
        {
            if (_playRoutine != null) { StopCoroutine(_playRoutine); _playRoutine = null; }
            if (_vp != null) _vp.Stop();
            if (_audio != null) _audio.Stop();

            IsPlaying = false;
            SetPanelOrder(-20f);
            if (_backdrop != null)
            {
                _backdrop.style.display = DisplayStyle.None;
                _backdrop.pickingMode = PickingMode.Ignore;
            }

            Time.timeScale = 1f;
            AudioListener.pause = false;

            var walker = GameObject.Find("Player_1stPerson")?.GetComponent<BugOutFirstPersonWalker>();
            if (walker != null) walker.SetInputLocked(false, unlockCursor: false);
            UnityEngine.Cursor.lockState = CursorLockMode.Locked;
            UnityEngine.Cursor.visible = false;

            var cb = _onComplete;
            _onComplete = null;
            cb?.Invoke();
        }

        private void Update()
        {
            if (!IsPlaying) return;
            if (Time.unscaledTime - _startedRealtime < 0.35f) return;

            var kb = Keyboard.current;
            if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
                Skip();
        }

        private void SetupComponents()
        {
            _rt = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32) { name = "BugOut_CutsceneRT" };
            _rt.Create();

            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0f;
            _audio.volume = 1f;
            _audio.ignoreListenerPause = true;

            _vp = gameObject.AddComponent<VideoPlayer>();
            _vp.playOnAwake = false;
            _vp.isLooping = false;
            _vp.skipOnDrop = true;
            _vp.source = VideoSource.Url;
            _vp.renderMode = VideoRenderMode.RenderTexture;
            _vp.targetTexture = _rt;
            _vp.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            _vp.audioOutputMode = VideoAudioOutputMode.AudioSource;
            _vp.EnableAudioTrack(0, true);
            _vp.SetTargetAudioSource(0, _audio);
            _vp.loopPointReached += _ => _clipEnded = true;
            _vp.errorReceived += (_, _) => _clipError = true;

            _doc = BugOutUIToolkitHelper.AttachRuntimeDocument(gameObject, sortingOrder: -20f);
            var root = _doc.rootVisualElement;

            _backdrop = new VisualElement { pickingMode = PickingMode.Ignore };
            _backdrop.style.position = Position.Absolute;
            _backdrop.style.left = 0; _backdrop.style.right = 0; _backdrop.style.top = 0; _backdrop.style.bottom = 0;
            _backdrop.style.backgroundColor = Color.black;
            _backdrop.style.display = DisplayStyle.None;
            root.Add(_backdrop);

            _videoView = new VisualElement { pickingMode = PickingMode.Ignore };
            _videoView.style.position = Position.Absolute;
            _videoView.style.left = 0; _videoView.style.right = 0; _videoView.style.top = 0; _videoView.style.bottom = 0;
            _videoView.style.backgroundImage = Background.FromRenderTexture(_rt);
            _videoView.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            _videoView.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
            _videoView.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
            _backdrop.Add(_videoView);

            var skipHint = new Label("SPACE / ESC — SKIP CUTSCENE");
            skipHint.style.position = Position.Absolute;
            skipHint.style.right = 28;
            skipHint.style.bottom = 22;
            skipHint.style.fontSize = 14;
            skipHint.style.color = new Color(0.75f, 0.92f, 1f, 0.72f);
            skipHint.style.backgroundColor = new Color(0f, 0f, 0f, 0.45f);
            skipHint.style.paddingLeft = 12; skipHint.style.paddingRight = 12;
            skipHint.style.paddingTop = 6; skipHint.style.paddingBottom = 6;
            BugOutUIToolkitHelper.ApplyFont(skipHint, BugOutUIToolkitHelper.MonoBold);
            _backdrop.Add(skipHint);
        }

        private void SetPanelOrder(float order)
        {
            if (_doc == null) return;
            _doc.sortingOrder = order;
            if (_doc.panelSettings != null) _doc.panelSettings.sortingOrder = order;
        }

        private void ClearRenderTexture()
        {
            if (_rt == null) return;
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            GL.Clear(true, true, Color.black);
            RenderTexture.active = prev;
        }
    }
}
