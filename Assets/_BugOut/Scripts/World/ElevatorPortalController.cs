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
    /// Builds and controls an elevator cab with sliding double doors and an interior "GO UP" button
    /// (or a sliding blast door when isDoorOnly = true). Opens when requiredTask is solved.
    /// </summary>
    public class ElevatorPortalController : MonoBehaviour
    {
        public BugOutTaskId requiredTask;
        public string nextSceneName = "";
        public string unlockTitle = "ELEVATOR UNLOCKED";
        public string unlockMessage = "Enter the elevator and click the green UP button to ascend.";
        public bool isDoorOnly;
        public bool buildElevatorStructure = true;
        public bool buildDoorsAndButtonOnly;

        public bool IsUnlocked { get; private set; }
        public bool IsAscending { get; private set; }

        private Light _statusLight;
        private Material _headerStripMat;
        private ElevatorButtonInteractable _upButton;
        private readonly List<(Transform t, Vector3 closedLocal, Vector3 openLocal)> _localSlidingDoors
            = new List<(Transform, Vector3, Vector3)>();
        private readonly List<(Transform t, Vector3 closedWorld, Vector3 openWorld)> _worldSlidingDoors
            = new List<(Transform, Vector3, Vector3)>();
        private readonly List<GameObject> _externalDoorObjects = new List<GameObject>();

        private float _doorOpenT;
        private bool _closingForAscend;

        private void Start()
        {
            if (isDoorOnly)
            {
                EnsureStatusLight();
                return;
            }

            if (transform.Find("Elevator_Cab_Structure") != null)
            {
                BindExistingCabStructure();
            }
            else if (buildElevatorStructure)
            {
                BuildCabAndDoors(includeOuterWalls: !buildDoorsAndButtonOnly);
            }
            else if (buildDoorsAndButtonOnly)
            {
                BuildCabAndDoors(includeOuterWalls: false);
            }
            EnsureStatusLight();
        }

        private void BindExistingCabStructure()
        {
            var cab = transform.Find("Elevator_Cab_Structure");
            if (cab == null) return;

            var doorLeft = cab.Find("Door_Left");
            var doorRight = cab.Find("Door_Right");
            if (doorLeft != null)
                _localSlidingDoors.Add((doorLeft, doorLeft.localPosition, doorLeft.localPosition + new Vector3(-1.08f, 0f, 0f)));
            if (doorRight != null)
                _localSlidingDoors.Add((doorRight, doorRight.localPosition, doorRight.localPosition + new Vector3(1.08f, 0f, 0f)));

            var strip = cab.Find("Frame_Status_Strip");
            if (strip != null)
            {
                var r = strip.GetComponent<Renderer>();
                if (r != null) _headerStripMat = r.material;
            }

            var btn = cab.Find("Button_GoUp");
            if (btn != null)
            {
                _upButton = btn.GetComponent<ElevatorButtonInteractable>();
                if (_upButton != null) _upButton.owner = this;
            }

            var lightTf = transform.Find("Elevator_StatusLight");
            if (lightTf != null) _statusLight = lightTf.GetComponent<Light>();
        }

        private void OnEnable()
        {
            var jm = BugOutJudgeManager.EnsureInstance();
            jm.OnTaskJudged -= HandleTaskJudged;
            jm.OnTaskJudged += HandleTaskJudged;
        }

        private void OnDisable()
        {
            if (BugOutJudgeManager.Instance != null)
                BugOutJudgeManager.Instance.OnTaskJudged -= HandleTaskJudged;
        }

        public void RegisterDoorObject(GameObject doorGo, Vector3 worldSlideOffset)
        {
            if (doorGo == null) return;
            if (!_externalDoorObjects.Contains(doorGo)) _externalDoorObjects.Add(doorGo);
            _worldSlidingDoors.Add((doorGo.transform, doorGo.transform.position, doorGo.transform.position + worldSlideOffset));
        }

        private void HandleTaskJudged(CodingTerminalInteractable terminal, BugOutTaskId taskId, JudgeVerdict verdict)
        {
            if (IsUnlocked || taskId != requiredTask || verdict == null || !verdict.Passed) return;
            Debug.Log($"[BugOut] Elevator unlocked for task {taskId} on {gameObject.name}");
            Unlock();
        }

        public void Unlock()
        {
            if (IsUnlocked) return;
            IsUnlocked = true;

            Color green = new Color(0f, 1f, 0.4f, 1f);
            if (_statusLight != null)
            {
                _statusLight.color = green;
                _statusLight.intensity = 6.5f;
            }
            if (_headerStripMat != null)
            {
                _headerStripMat.color = green;
                _headerStripMat.SetColor("_EmissionColor", green * 2.2f);
            }
            if (_upButton != null) _upButton.SetLitState(true);

            foreach (var door in _externalDoorObjects)
            {
                if (door == null) continue;
                foreach (var col in door.GetComponentsInChildren<Collider>())
                {
                    if (!col.isTrigger) col.enabled = false;
                }
            }

            StealthAlertHUD.EnsureInstance().ShowStatusBanner(unlockTitle, unlockMessage, 4.8f);
        }

        public void TriggerAscend()
        {
            if (!IsUnlocked || IsAscending || string.IsNullOrEmpty(nextSceneName)) return;
            IsAscending = true;
            _closingForAscend = true;
            StartCoroutine(AscendRoutine());
        }

        private IEnumerator AscendRoutine()
        {
            StealthAlertHUD.EnsureInstance().ShowStatusBanner(
                "ASCENDING",
                $"Closing doors — moving to {nextSceneName.Replace("_", " ")}...",
                2.0f);

            // Wait briefly while the double doors slide shut
            yield return new WaitForSeconds(0.85f);

            TerminalUIController.EnsureInstance().CloseTerminal();
            GameStateManager.EnsureInstance().ResetRoomAlert();
            SceneManager.LoadScene(nextSceneName);
        }

        private void Update()
        {
            float target = (_closingForAscend || !IsUnlocked) ? 0f : 1f;
            if (!Mathf.Approximately(_doorOpenT, target))
            {
                _doorOpenT = Mathf.MoveTowards(_doorOpenT, target, Time.deltaTime * 1.35f);
                float ease = Mathf.SmoothStep(0f, 1f, _doorOpenT);

                for (int i = 0; i < _localSlidingDoors.Count; i++)
                {
                    var d = _localSlidingDoors[i];
                    if (d.t != null) d.t.localPosition = Vector3.Lerp(d.closedLocal, d.openLocal, ease);
                }

                for (int i = 0; i < _worldSlidingDoors.Count; i++)
                {
                    var d = _worldSlidingDoors[i];
                    if (d.t != null) d.t.position = Vector3.Lerp(d.closedWorld, d.openWorld, ease);
                }
            }
        }

        public void EnsureStatusLight()
        {
            if (_statusLight != null) return;
            var existing = transform.Find("Elevator_StatusLight");
            if (existing != null)
            {
                _statusLight = existing.GetComponent<Light>();
                if (_statusLight != null) return;
            }
            var lightGo = new GameObject("Elevator_StatusLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 2.55f, -0.6f);
            _statusLight = lightGo.AddComponent<Light>();
            _statusLight.type = LightType.Point;
            _statusLight.range = 6.5f;
            _statusLight.intensity = 3.5f;
            _statusLight.color = new Color(1f, 0.25f, 0.35f, 1f);
        }

        public void BuildCabAndDoors(bool includeOuterWalls)
        {
            if (transform.Find("Elevator_Cab_Structure") != null) return;

            var cabRoot = new GameObject("Elevator_Cab_Structure");
            cabRoot.transform.SetParent(transform, false);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material wallMat = new Material(urpLit) { color = new Color(0.08f, 0.10f, 0.14f) };
            Material metalMat = new Material(urpLit) { color = new Color(0.18f, 0.22f, 0.27f) };
            Material doorMat = new Material(urpLit) { color = new Color(0.13f, 0.16f, 0.21f) };

            Color lockedRed = new Color(1f, 0.2f, 0.32f);
            _headerStripMat = new Material(urpLit) { color = lockedRed };
            _headerStripMat.EnableKeyword("_EMISSION");
            _headerStripMat.SetColor("_EmissionColor", lockedRed * 1.8f);

            Material cyanTrim = new Material(urpLit) { color = new Color(0f, 0.94f, 1f) };
            cyanTrim.EnableKeyword("_EMISSION");
            cyanTrim.SetColor("_EmissionColor", new Color(0f, 0.94f, 1f) * 1.2f);

            if (includeOuterWalls)
            {
                // Cab enclosure: 2.8m wide (X: -1.4..1.4), 3.0m tall (Y: 0..3.0), 2.8m deep (Z: -1.4..1.4), front at Z = -1.4
                CreateBox("Cab_Floor", cabRoot.transform, new Vector3(0f, 0.02f, 0f), new Vector3(2.8f, 0.04f, 2.8f), wallMat, true);
                CreateBox("Cab_Ceiling", cabRoot.transform, new Vector3(0f, 2.95f, 0f), new Vector3(2.8f, 0.12f, 2.8f), wallMat, true);
                CreateBox("Cab_Wall_Back", cabRoot.transform, new Vector3(0f, 1.5f, 1.38f), new Vector3(2.8f, 3.0f, 0.14f), wallMat, true);
                CreateBox("Cab_Wall_Left", cabRoot.transform, new Vector3(-1.38f, 1.5f, 0f), new Vector3(0.14f, 3.0f, 2.8f), wallMat, true);
                CreateBox("Cab_Wall_Right", cabRoot.transform, new Vector3(1.38f, 1.5f, 0f), new Vector3(0.14f, 3.0f, 2.8f), wallMat, true);
                CreateBox("Cab_Back_Trim", cabRoot.transform, new Vector3(0f, 2.15f, 1.29f), new Vector3(2.1f, 0.05f, 0.03f), cyanTrim, false);

                // Front doorway frame (opening is 2.1m wide, 2.55m tall)
                CreateBox("Frame_Pillar_Left", cabRoot.transform, new Vector3(-1.23f, 1.5f, -1.36f), new Vector3(0.36f, 3.0f, 0.22f), metalMat, true);
                CreateBox("Frame_Pillar_Right", cabRoot.transform, new Vector3(1.23f, 1.5f, -1.36f), new Vector3(0.36f, 3.0f, 0.22f), metalMat, true);
                CreateBox("Frame_Header", cabRoot.transform, new Vector3(0f, 2.78f, -1.36f), new Vector3(2.82f, 0.45f, 0.22f), metalMat, true);
            }

            CreateBox("Frame_Status_Strip", cabRoot.transform, new Vector3(0f, 2.62f, -1.48f), new Vector3(1.6f, 0.08f, 0.04f), _headerStripMat, false);

            // Double sliding elevator doors (slide left and right when unlocked)
            var doorLeft = CreateBox("Door_Left", cabRoot.transform, new Vector3(-0.53f, 1.28f, -1.34f), new Vector3(1.06f, 2.52f, 0.08f), doorMat, true);
            var doorRight = CreateBox("Door_Right", cabRoot.transform, new Vector3(0.53f, 1.28f, -1.34f), new Vector3(1.06f, 2.52f, 0.08f), doorMat, true);

            CreateBox("Door_Left_Trim", doorLeft.transform, new Vector3(0.45f, 0f, -0.05f), new Vector3(0.05f, 0.92f, 0.03f), cyanTrim, false);
            CreateBox("Door_Right_Trim", doorRight.transform, new Vector3(-0.45f, 0f, -0.05f), new Vector3(0.05f, 0.92f, 0.03f), cyanTrim, false);

            _localSlidingDoors.Add((doorLeft.transform, doorLeft.transform.localPosition, doorLeft.transform.localPosition + new Vector3(-1.08f, 0f, 0f)));
            _localSlidingDoors.Add((doorRight.transform, doorRight.transform.localPosition, doorRight.transform.localPosition + new Vector3(1.08f, 0f, 0f)));

            // Interior control panel + GO UP button on the right cab wall
            CreateBox("Control_Panel_Plate", cabRoot.transform, new Vector3(1.29f, 1.25f, -0.25f), new Vector3(0.06f, 0.55f, 0.30f), metalMat, false);
            var btnGo = CreateBox("Button_GoUp", cabRoot.transform, new Vector3(1.24f, 1.28f, -0.25f), new Vector3(0.08f, 0.18f, 0.18f), metalMat, true);
            _upButton = btnGo.AddComponent<ElevatorButtonInteractable>();
            _upButton.owner = this;
        }

        private static GameObject CreateBox(string objName, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = objName;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (!keepCollider)
            {
                var col = go.GetComponent<Collider>();
                if (col != null) Destroy(col);
            }
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
            return go;
        }
    }
}
