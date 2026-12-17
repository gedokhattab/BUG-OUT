using System.Collections;
using System.Collections.Generic;
using BugOut.Core;
using BugOut.Interaction;
using BugOut.Judge;
using BugOut.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BugOut.World
{
    /// <summary>
    /// Controls an elevator prefab (BugOut_Elevator.prefab) or a sliding blast door (isDoorOnly = true).
    /// Unlocks on requiredTask pass and cools Tower Heat by -1.0 when ascending to the next floor.
    /// </summary>
    public class ElevatorPortalController : MonoBehaviour
    {
        public BugOutTaskId requiredTask;
        public string nextSceneName = "";
        public string unlockTitle = "ELEVATOR UNLOCKED";
        public string unlockMessage = "Enter the elevator and click the green UP button to ascend.";
        public bool isDoorOnly;

        public static bool IsAnyAscending { get; private set; }
        public bool IsUnlocked { get; private set; }
        public bool IsAscending { get; private set; }

        private Light _statusLight;
        private Material _headerStripMat;
        private ElevatorButtonInteractable _upButton;
        private readonly List<(Transform t, Vector3 closed, Vector3 open)> _localDoors = new List<(Transform, Vector3, Vector3)>();
        private readonly List<(Transform t, Vector3 closed, Vector3 open)> _worldDoors = new List<(Transform, Vector3, Vector3)>();
        private readonly List<GameObject> _externalDoors = new List<GameObject>();
        private float _doorOpenT;
        private bool _closing;

        private void Start()
        {
            if (!isDoorOnly) BindExistingCab();
            EnsureStatusLight();
        }

        private void OnEnable()
        {
            var jm = BugOutJudgeManager.EnsureInstance();
            jm.OnTaskJudged -= HandleJudged;
            jm.OnTaskJudged += HandleJudged;
        }

        private void OnDisable()
        {
            if (BugOutJudgeManager.Instance != null) BugOutJudgeManager.Instance.OnTaskJudged -= HandleJudged;
        }

        private void BindExistingCab()
        {
            var cab = transform.Find("Elevator_Cab_Structure");
            if (cab == null) return;

            var dL = cab.Find("Door_Left");
            var dR = cab.Find("Door_Right");
            if (dL != null)
            {
                dL.localPosition = new Vector3(dL.localPosition.x, dL.localPosition.y, -1.30f);
                _localDoors.Add((dL, dL.localPosition, dL.localPosition + new Vector3(-1.02f, 0f, 0f)));
            }
            if (dR != null)
            {
                dR.localPosition = new Vector3(dR.localPosition.x, dR.localPosition.y, -1.30f);
                _localDoors.Add((dR, dR.localPosition, dR.localPosition + new Vector3(1.02f, 0f, 0f)));
            }

            var strip = cab.Find("Frame_Status_Strip")?.GetComponent<Renderer>();
            if (strip != null) _headerStripMat = strip.material;

            _upButton = cab.Find("Button_GoUp")?.GetComponent<ElevatorButtonInteractable>();
            if (_upButton != null) _upButton.owner = this;

            _statusLight = transform.Find("Elevator_StatusLight")?.GetComponent<Light>();
        }

        public void RegisterDoorObject(GameObject doorGo, Vector3 worldSlideOffset)
        {
            if (doorGo == null) return;
            if (!_externalDoors.Contains(doorGo)) _externalDoors.Add(doorGo);
            _worldDoors.Add((doorGo.transform, doorGo.transform.position, doorGo.transform.position + worldSlideOffset));
        }

        private void HandleJudged(CodingTerminalInteractable term, BugOutTaskId taskId, JudgeVerdict verdict)
        {
            if (!IsUnlocked && taskId == requiredTask && verdict != null && verdict.Passed) Unlock();
        }

        public void Unlock()
        {
            if (IsUnlocked) return;
            IsUnlocked = true;

            Color green = new Color(0f, 1f, 0.4f);
            if (_statusLight != null) { _statusLight.color = green; _statusLight.intensity = 6.5f; }
            if (_headerStripMat != null) { _headerStripMat.color = green; _headerStripMat.SetColor("_EmissionColor", green * 2.2f); }
            if (_upButton != null) _upButton.SetLitState(true);

            foreach (var door in _externalDoors)
                if (door != null)
                    foreach (var col in door.GetComponentsInChildren<Collider>())
                        if (!col.isTrigger) col.enabled = false;

            StealthAlertHUD.EnsureInstance().ShowStatusBanner(unlockTitle, unlockMessage, 4.8f);
        }

        public void TriggerAscend()
        {
            if (!IsUnlocked || IsAscending || string.IsNullOrEmpty(nextSceneName)) return;
            IsAscending = _closing = IsAnyAscending = true;
            if (requiredTask == BugOutTaskId.Level2_ElevatorPassword)
                BugOutAudioManager.EnsureInstance().PlayDamonElevatorTakeover();
            StartCoroutine(AscendRoutine());
        }

        private IEnumerator AscendRoutine()
        {
            bool isFinale = requiredTask == BugOutTaskId.Level3B_FinalChoice;
            StealthAlertHUD.EnsureInstance().ShowStatusBanner(
                isFinale ? "EXTRACTING" : "ASCENDING",
                isFinale ? "Sealing elevator doors — exiting Vance Tower..." : $"Closing doors — moving to {nextSceneName.Replace("_", " ")}...",
                2.0f);
            yield return new WaitForSeconds(0.85f);

            TerminalUIController.EnsureInstance().CloseTerminal();
            IsAnyAscending = false;
            var gs = GameStateManager.EnsureInstance();

            if (isFinale)
            {
                StealthAlertHUD.EnsureInstance().ShowEndingScreen(gs.finalChoice != FinalEndingChoice.WipedAll);
                yield break;
            }

            gs.CoolDownOnLevelClear(1f);
            SceneManager.LoadScene(nextSceneName);
        }

        private void Update()
        {
            float target = (_closing || !IsUnlocked) ? 0f : 1f;
            if (Mathf.Approximately(_doorOpenT, target)) return;

            _doorOpenT = Mathf.MoveTowards(_doorOpenT, target, Time.deltaTime * 1.35f);
            float ease = Mathf.SmoothStep(0f, 1f, _doorOpenT);
            bool hideOpen = _doorOpenT >= 0.96f;
            foreach (var d in _localDoors)
            {
                d.t.localPosition = Vector3.Lerp(d.closed, d.open, ease);
                if (d.t.gameObject.activeSelf == hideOpen) d.t.gameObject.SetActive(!hideOpen);
            }
            foreach (var d in _worldDoors) d.t.position = Vector3.Lerp(d.closed, d.open, ease);
        }

        private void EnsureStatusLight()
        {
            if (_statusLight != null) return;
            _statusLight = transform.Find("Elevator_StatusLight")?.GetComponent<Light>();
            if (_statusLight != null) return;
            var go = new GameObject("Elevator_StatusLight");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 2.55f, -0.6f);
            _statusLight = go.AddComponent<Light>();
            _statusLight.type = LightType.Point;
            _statusLight.range = 6.5f;
            _statusLight.intensity = 3.5f;
            _statusLight.color = new Color(1f, 0.25f, 0.35f);
        }
    }
}
