using System.Collections.Generic;
using BugOut.Interaction;
using BugOut.Judge;
using BugOut.UI;
using BugOut.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BugOut.Core
{
    public static class BugOutRuntimeBootstrap
    {
        private const string ElevOpenMsg = "Doors opening! Press [ESC] to close terminal, walk inside, and click the green UP button.";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnFirstSceneLoaded()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            WireScene(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => WireScene(scene);

        public static void WireScene(Scene scene)
        {
            GameStateManager.EnsureInstance();
            BugOutUIToolkitHelper.EnsureEventSystem();
            BugOutJudgeManager.EnsureInstance().HookTerminal();
            StealthAlertHUD.EnsureInstance();
            BugOutMenuUI.EnsureInstance();

            var player = GameObject.Find("Player_1stPerson");
            if (player != null)
            {
                var inter = Ensure<PlayerInteractor>(player);
                if (inter.playerCamera == null) inter.playerCamera = player.GetComponentInChildren<Camera>();
            }

            string sn = scene.name;
            if (sn.Contains("Level1")) WireLevel1();
            else if (sn.Contains("Level2")) WireLevel2();
            else if (sn.Contains("Level3")) WireLevel3();

            WireSecurityCameras(sn.Contains("Level3"));
            OptimizePunctualLightShadows();
            if (!BugOutMenuUI.EnsureInstance().TryOpenTitleMenu(sn))
                BugOutAudioManager.EnsureInstance().OnLevelStarted(sn);
        }

        private static void WireLevel1()
        {
            WireTerminal("Vance_Coding_Terminal", BugOutTaskId.Level1_BadgeChecksum, false);
            WireIntel("Intel_StickyNote_ASCII", "IT REMINDER // LOBBY RECEPTION", "\"ASCII digits sit between '0' and '9'.\nStop trying to cast letters to int().\"\n\n— Vance Systems IT Desk");
            WireIntel("Exploit_StickyNote_SliceStep", "LEAKED DEV NOTE // TURNSTILE PARSER", "\"Legacy lobby turnstile parser still accepts Python slice step:\n\n    s[::-1]\n\nDon't let Victor see this.\"", exploitId: "slice_step");
            WireIntel("Haru_Monitor_TerminatedAlert", "LOBBY DESK // HARU SATO", "ALERT ON SCREEN: Former Engineer — STATUS: TERMINATED.\n\nTaped beside the bezel:\n\"NOTE_TO_SELF [H.SATO]: Pick up strawberries after lobby shift. Leave Mei's lunchbox by the door with the little penguin doodle.\"");

            var portal = GameObject.Find("Elevator_Exterior_Portal");
            var cab = GameObject.Find("Elevator_Cab_Interior");
            if (portal != null || cab != null)
            {
                float x = portal != null ? portal.transform.position.x : cab.transform.position.x;
                if (portal != null) portal.SetActive(false);
                if (cab != null) cab.SetActive(false);
                CutWallDoorway("Wall_North_Back", true, 2.40f, 2.75f, x);
                SpawnElevator("Level1_Elevator_Controller", new Vector3(x, 0f, 10.46f), Quaternion.identity,
                    BugOutTaskId.Level1_BadgeChecksum, "Level2_Office", "ELEVATOR UNLOCKED // LEVEL 2", ElevOpenMsg);
            }

            var desk = GameObject.Find("L1_Reception_Desk");
            var chair = GameObject.Find("Haru_Reception_Chair");
            Vector3 pos = chair != null ? new Vector3(chair.transform.position.x, 0f, chair.transform.position.z)
                : (desk != null ? new Vector3(desk.transform.position.x, 0f, desk.transform.position.z + 0.95f) : new Vector3(5.2f, 0f, 5.15f));
            var haru = SpawnGuard("Haru_Sato", "NPC_Haru_Sato", pos, 195f, "HARU SATO", GuardMode.SocialReception);
            if (haru != null)
            {
                haru.deskToIgnore = desk != null ? desk.transform : null;
                haru.hasRestrictedZone = true;
                haru.restrictedZone = new Bounds(new Vector3(pos.x, 1.0f, pos.z + 0.7f), new Vector3(4.6f, 2.5f, 2.8f));
            }
        }

        private static void WireLevel2()
        {
            WireTerminal("Level2_Password_Terminal", BugOutTaskId.Level2_ElevatorPassword, false);
            WireIntel("BadgeCard_Teo", "HR RECORD // MATEO \"TEO\" MORALES", "Role: QA Automation Lead | Status: PHASE 2 FLAGGED\n\nCamera Log Note:\n\"Count each camera ID in a dictionary so you only scan the log once — O(N) beats Arthur's timer.\"");
            WireIntel("BadgeCard_Adam", "HR RECORD // ADAM PARK", "Role: Cloud & DevOps Engineer | Status: PHASE 2 FLAGGED\n\nTie-Break Reminder:\n\"If two cameras have the exact same trigger count, the security bus expects the LARGEST camera ID.\"");
            WireIntel("BadgeCard_Toby", "HR RECORD // TOBIAS \"TOBY\" KELLER", "Role: Lead Backend Engineer | Status: PHASE 2 FLAGGED\n\nLeaked Utility Macro Attached:\nUnlocks Python Counter(arr) on the Executive Lift terminal!", exploitId: "counter");
            WireIntel("BadgeCard_Nadia", "HR RECORD // NADIA MANSOUR", "Role: Senior Systems Architect | Status: PHASE 2 FLAGGED\n\nArchitecture Warning:\n\"The Executive Lift shares a bus with Frankie's 58°F facilities booth. Submit a wrong camera ID and the wrong door opens straight into him.\"");
            WireIntel("BadgeCard_Chloe", "HR RECORD // CHLOE BENNETT", "Role: Data Scientist | Status: PHASE 2 FLAGGED\n\nLog Note:\n\"Camera IDs can reach 10^9 — never use a giant array indexed by ID; use a dict!\"");

            var entryLift = GameObject.Find("Entry_Lift_From_L1");
            var existingElev = Object.FindFirstObjectByType<ElevatorPortalController>();
            var execPortal = existingElev == null ? GameObject.Find("Exec_Lift_To_Level3") : null;

            var holes = new List<float>();
            if (entryLift != null) holes.Add(entryLift.transform.position.z);
            if (execPortal != null) holes.Add(execPortal.transform.position.z);
            if (holes.Count > 0) CutWallDoorway("Wall_West", false, 2.40f, 2.75f, holes.ToArray());

            if (entryLift != null)
            {
                float ez = entryLift.transform.position.z;
                entryLift.SetActive(false);
                SpawnEntranceElevator("Level2_Entry_Elevator", new Vector3(-17.46f, 0f, ez), Quaternion.Euler(0f, -90f, 0f), 90f, new Color(0f, 0.94f, 1f));
            }
            if (existingElev != null)
                ConfigureElevator(existingElev, BugOutTaskId.Level2_ElevatorPassword, "Level3_Core", "EXECUTIVE ELEVATOR UNLOCKED // LEVEL 3", ElevOpenMsg);
            else if (execPortal != null)
            {
                float z = execPortal.transform.position.z;
                execPortal.SetActive(false);
                SpawnElevator("Level2_Elevator_Controller", new Vector3(-17.46f, 0f, z), Quaternion.Euler(0f, -90f, 0f),
                    BugOutTaskId.Level2_ElevatorPassword, "Level3_Core", "EXECUTIVE ELEVATOR UNLOCKED // LEVEL 3", ElevOpenMsg);
            }

            var decoy = GameObject.Find("Decoy_Door_Frankie_Russo");
            if (decoy != null)
            {
                var trap = Ensure<DecoyDoorTrap>(decoy);
                var rAi = SpawnGuard("Frank_Russo", "NPC_Frankie_Russo_Decoy", decoy.transform.position + Vector3.left * 2.4f, 90f, "AGENT FRANKIE RUSSO", GuardMode.DecoyRoom);
                if (rAi != null) { rAi.isPrimaryFloorEnforcer = false; trap.russo = rAi; }
            }

            Vector3[] loop =
            {
                new Vector3(12.8f, 0f, -5.0f), new Vector3(-7.0f, 0f, -5.0f), new Vector3(-7.0f, 0f, 0.0f),
                new Vector3(12.8f, 0f, 0.0f), new Vector3(12.8f, 0f, 7.3f), new Vector3(0.0f, 0f, 7.3f),
                new Vector3(-9.4f, 0f, 7.3f), new Vector3(-9.4f, 0f, 4.4f), new Vector3(12.8f, 0f, 4.4f)
            };
            var arthur = SpawnGuard("Arthur_Pendelton", "NPC_Arthur_Pendelton", loop[3], -90f, "ARTHUR PENDELTON", GuardMode.OfficePatrol);
            if (arthur != null) arthur.patrolWaypoints = loop;
        }

        private static void WireLevel3()
        {
            WireTerminal("Player_Duel_Terminal", BugOutTaskId.Level3A_VanceDuel, true);
            WireIntel("OffAngle_XOR_Whiteboard", "// DRAFT AUDIT NOTES (DO NOT ERASE)", "Bitwise reminder:\n    x ^ x = 0   and   x ^ 0 = x\n\nOrder doesn't matter. Paired IDs cancel to zero.", crimson: true);
            WireTerminal("Server_Terminal_1_FirewallMaze", BugOutTaskId.Level3B_FirewallMaze, true);
            WireTerminal("Server_Terminal_2_SurgicalPurge", BugOutTaskId.Level3B_FinalChoice, true);

            var blastDoor = GameObject.Find("ServerRoom_Blast_Door");
            if (blastDoor != null)
            {
                var d = Ensure<ElevatorPortalController>(blastDoor);
                d.isDoorOnly = true; d.requiredTask = BugOutTaskId.Level3A_VanceDuel;
                d.unlockTitle = "THE FLIP // SERVER ROOM OPEN";
                d.unlockMessage = "Victor Vance quarantined! Step through the blast door into the Server Room.";
                d.RegisterDoorObject(blastDoor, new Vector3(0f, 3.0f, 0f));
            }

            var term2 = GameObject.Find("Server_Terminal_2_SurgicalPurge");
            var wallN = GameObject.Find("Wall_North");
            float northZ = wallN != null ? wallN.transform.position.z : 9.1f;

            var entRoot = GameObject.Find("Enterance_Elevator");
            Vector3 russo3A = new Vector3(14.6f, 0f, -4.5f);
            if (entRoot != null)
            {
                var ep = entRoot.transform.Find("Player_Locked_EntryLift");
                float ez = ep != null ? ep.position.z : -4.5f;
                entRoot.SetActive(false);
                CutWallDoorway("Wall_East", false, 2.40f, 2.75f, ez);
                SpawnEntranceElevator("Level3_Entry_Elevator", new Vector3(17.46f, 0f, ez), Quaternion.Euler(0f, 90f, 0f), -90f, new Color(1f, 0.12f, 0.32f));
                russo3A = new Vector3(14.6f, 0f, ez);
            }

            var exitRoot = GameObject.Find("Exit_Elevator");
            float extX = term2 != null ? term2.transform.position.x : -13.5f, extZ = northZ - 1.48f;
            if (exitRoot != null)
            {
                var ec = exitRoot.transform.Find("Elevator_Cab_Interior");
                if (ec != null) extX = ec.position.x;
                exitRoot.SetActive(false);
                CutWallDoorway("Wall_North", true, 2.40f, 2.75f, extX);
                extZ = northZ + 1.36f;
            }
            SpawnElevator("Level3_Extraction_Elevator", new Vector3(extX, 0f, extZ), Quaternion.identity,
                BugOutTaskId.Level3B_FinalChoice, "Level1_Lobby", "DAMON PURGED // EXTRACTION ELEVATOR OPEN",
                "Mission complete! Walk inside and click the green UP button to extract.");

            for (int i = 1; i <= 5; i++) { var b = GameObject.Find($"LaserBarrier_{i}"); if (b != null) Ensure<FirewallLaserHazard>(b); }

            var vPrefab = Resources.Load<GameObject>("Characters/Victor_Vance");
            if (vPrefab != null)
            {
                var oldV = GameObject.Find("Victor_Vance_NPC"); if (oldV != null) oldV.SetActive(false);
                var desk = GameObject.Find("Vance_Executive_Desk");
                var duelTerm = GameObject.Find("Player_Duel_Terminal");
                Vector3 vPos = desk != null ? new Vector3(desk.transform.position.x, 0f, desk.transform.position.z + 0.72f) : new Vector3(10.4f, 0f, 6.92f);
                Vector3 dir = duelTerm != null ? duelTerm.transform.position - vPos : Vector3.back; dir.y = 0f;
                var vGo = Object.Instantiate(vPrefab, vPos, dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : Quaternion.Euler(0f, 180f, 0f));
                vGo.name = "NPC_Victor_Vance";
                Ensure<VictorVanceController>(vGo).duelTerminal = duelTerm != null ? duelTerm.transform : null;
            }

            var russo = SpawnGuard("Frank_Russo", "NPC_Agent_Frankie_Russo", russo3A, -90f, "AGENT FRANKIE RUSSO", GuardMode.LockdownEnforcer);
            if (russo != null)
            {
                russo.useLevel3RoomEntry = true;
                russo.room3AEntry = russo3A;
                russo.room3BEntry = new Vector3(extX, 0f, northZ - 1.5f);
            }
        }

        private static BugOutGuardAI SpawnGuard(string prefabName, string goName, Vector3 pos, float yaw, string label, GuardMode mode)
        {
            if (GameObject.Find(goName) != null) return null;
            var prefab = Resources.Load<GameObject>("Characters/" + prefabName);
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, pos, Quaternion.Euler(0f, yaw, 0f));
            go.name = goName;
            var ai = Ensure<BugOutGuardAI>(go);
            ai.guardDisplayName = label;
            ai.mode = mode;
            return ai;
        }

        private static GameObject InstantiateCab(string name, Vector3 pos, Quaternion rot)
        {
            var prefab = Resources.Load<GameObject>("Prefabs/BugOut_Elevator");
            var go = prefab != null ? Object.Instantiate(prefab, pos, rot) : new GameObject(name);
            go.name = name;
            var pad = new GameObject(name + "_FloorPad");
            pad.transform.position = new Vector3(pos.x, -0.1f, pos.z);
            pad.AddComponent<BoxCollider>().size = new Vector3(3.6f, 0.2f, 3.6f);
            return go;
        }

        private static void SpawnElevator(string name, Vector3 pos, Quaternion rot, BugOutTaskId task, string nextScene, string title, string msg)
        {
            if (GameObject.Find(name) != null) return;
            ConfigureElevator(Ensure<ElevatorPortalController>(InstantiateCab(name, pos, rot)), task, nextScene, title, msg);
        }

        private static void SpawnEntranceElevator(string name, Vector3 pos, Quaternion rot, float faceYaw, Color tint)
        {
            if (GameObject.Find(name) == null)
            {
                var go = InstantiateCab(name, pos, rot);
                var ctrl = go.GetComponent<ElevatorPortalController>(); if (ctrl != null) Object.Destroy(ctrl);
                var btn = go.GetComponentInChildren<ElevatorButtonInteractable>(true); if (btn != null) btn.gameObject.SetActive(false);
                var cab = go.transform.Find("Elevator_Cab_Structure");
                if (cab != null)
                {
                    var dL = cab.Find("Door_Left"); if (dL != null) dL.gameObject.SetActive(false);
                    var dR = cab.Find("Door_Right"); if (dR != null) dR.gameObject.SetActive(false);
                    var strip = cab.Find("Frame_Status_Strip")?.GetComponent<Renderer>();
                    if (strip != null) { strip.material.color = tint; strip.material.SetColor("_EmissionColor", tint * 2f); }
                }
                var light = go.GetComponentInChildren<Light>(true);
                if (light != null) { light.color = tint; light.intensity = 5.5f; light.range = 7.5f; light.shadows = LightShadows.None; }
            }

            var player = GameObject.Find("Player_1stPerson");
            if (player == null) return;
            var cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.transform.SetPositionAndRotation(new Vector3(pos.x, 0.05f, pos.z), Quaternion.Euler(0f, faceYaw, 0f));
            if (cc != null) cc.enabled = true;
        }

        private static void ConfigureElevator(ElevatorPortalController e, BugOutTaskId task, string nextScene, string title, string msg)
        {
            e.isDoorOnly = false; e.requiredTask = task; e.nextSceneName = nextScene; e.unlockTitle = title; e.unlockMessage = msg;
        }

        private static void CutWallDoorway(string wallName, bool alongX, float holeW, float holeH, params float[] centers)
        {
            var wall = GameObject.Find(wallName);
            if (wall == null || centers == null || centers.Length == 0) return;
            System.Array.Sort(centers);

            Vector3 p = wall.transform.position, s = wall.transform.localScale;
            Material mat = wall.GetComponent<MeshRenderer>()?.sharedMaterial;
            Transform parent = wall.transform.parent;
            float span = alongX ? s.x : s.z, mid = alongX ? p.x : p.z;
            float cursor = mid - span * 0.5f, max = mid + span * 0.5f, top = p.y + s.y * 0.5f;
            wall.SetActive(false);

            void Seg(string suf, float cAxis, float len, float cy, float sy)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = wallName + suf;
                if (parent != null) g.transform.SetParent(parent, true);
                g.transform.position = alongX ? new Vector3(cAxis, cy, p.z) : new Vector3(p.x, cy, cAxis);
                g.transform.localScale = alongX ? new Vector3(len, sy, s.z) : new Vector3(s.x, sy, len);
                if (mat != null) g.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }

            for (int i = 0; i < centers.Length; i++)
            {
                float hMin = centers[i] - holeW * 0.5f, hMax = centers[i] + holeW * 0.5f;
                if (hMin > cursor + 0.05f) Seg($"_Seg{i}", (cursor + hMin) * 0.5f, hMin - cursor, p.y, s.y);
                if (top > holeH + 0.05f) Seg($"_Hdr{i}", centers[i], holeW, (holeH + top) * 0.5f, top - holeH);
                cursor = Mathf.Max(cursor, hMax);
            }
            if (max > cursor + 0.05f) Seg("_End", (cursor + max) * 0.5f, max - cursor, p.y, s.y);
        }

        private static void OptimizePunctualLightShadows()
        {
            int kept = 0;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l != null && l.type != LightType.Directional && l.shadows != LightShadows.None && (l.type == LightType.Point || ++kept > 2))
                    l.shadows = LightShadows.None;
        }

        private static void WireSecurityCameras(bool crimson)
        {
            int idx = 1;
            foreach (var cam in Object.FindObjectsByType<CameraSweepPreview>(FindObjectsSortMode.None))
            {
                cam.cameraLabel = $"CAM-{idx++:00}";
                var det = cam.EnsureDetector();
                if (crimson && det != null) det.idleColor = new Color(1f, 0.22f, 0.35f);
            }
        }

        private static void WireTerminal(string goName, BugOutTaskId taskId, bool damonTheme)
        {
            var go = GameObject.Find(goName); if (go == null) return;
            var t = Ensure<CodingTerminalInteractable>(go); t.taskId = taskId; t.overrideDamonTheme = damonTheme;
            if (go.GetComponent<BoxCollider>() == null) { var bc = go.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(1.1f, 1.6f, 1.1f); bc.center = new Vector3(0f, 0.8f, 0f); }
        }

        private static void WireIntel(string goName, string header, string body, bool crimson = false, string exploitId = "")
        {
            var go = GameObject.Find(goName); if (go == null) return;
            var i = Ensure<IntelPickup>(go); i.cardHeader = header; i.cardBody = body; i.isCrimsonTheme = crimson; i.unlocksExploitId = exploitId;
            if (go.GetComponent<BoxCollider>() == null) { var bc = go.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(1.35f, 1.35f, 0.45f); }
        }

        private static T Ensure<T>(GameObject go) where T : Component => go.GetComponent<T>() is T c && c != null ? c : go.AddComponent<T>();
    }
}
