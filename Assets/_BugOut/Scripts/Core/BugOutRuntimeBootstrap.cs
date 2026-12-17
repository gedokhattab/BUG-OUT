using BugOut.Interaction;
using BugOut.Judge;
using BugOut.UI;
using BugOut.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BugOut.Core
{
    /// <summary>
    /// Auto-wires player interaction, terminals, intel notes, elevators, cameras, lasers, and rigged characters on Play Mode.
    /// </summary>
    public static class BugOutRuntimeBootstrap
    {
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
                var interactor = Ensure<PlayerInteractor>(player);
                if (interactor.playerCamera == null) interactor.playerCamera = player.GetComponentInChildren<Camera>();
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
                CutWallDoorway("Wall_North_Back", alongX: true, 2.40f, 2.75f, x);
                SpawnElevator("Level1_Elevator_Controller", new Vector3(x, 0f, 10.46f), Quaternion.identity,
                    BugOutTaskId.Level1_BadgeChecksum, "Level2_Office", "ELEVATOR UNLOCKED // LEVEL 2",
                    "Doors opening! Press [ESC] to close terminal, walk inside, and click the green UP button.");
            }

            // Haru Sato seated at Reception (Social Stealth)
            if (GameObject.Find("NPC_Haru_Sato") == null)
            {
                var prefab = Resources.Load<GameObject>("Characters/Haru_Sato");
                if (prefab != null)
                {
                    var desk = GameObject.Find("L1_Reception_Desk");
                    var chair = GameObject.Find("Haru_Reception_Chair");
                    Vector3 pos = chair != null ? new Vector3(chair.transform.position.x, 0f, chair.transform.position.z)
                        : (desk != null ? new Vector3(desk.transform.position.x, 0f, desk.transform.position.z + 0.95f) : new Vector3(5.2f, 0f, 5.15f));
                    var go = Object.Instantiate(prefab, pos, Quaternion.Euler(0f, 195f, 0f));
                    go.name = "NPC_Haru_Sato";
                    var ai = Ensure<BugOutGuardAI>(go);
                    ai.guardDisplayName = "HARU SATO";
                    ai.mode = GuardMode.SocialReception;
                    ai.deskToIgnore = desk != null ? desk.transform : null;
                    ai.hasRestrictedZone = true;
                    ai.restrictedZone = new Bounds(new Vector3(pos.x, 1.0f, pos.z + 0.7f), new Vector3(4.6f, 2.5f, 2.8f));
                }
            }
        }

        private static void WireLevel2()
        {
            WireTerminal("Level2_Password_Terminal", BugOutTaskId.Level2_ElevatorPassword, false);
            WireIntel("BadgeCard_Teo", "HR RECORD // MATEO \"TEO\" MORALES", "Role: QA Automation Lead | Status: PHASE 2 FLAGGED\n\nCamera Log Note:\n\"Count each camera ID in a dictionary so you only scan the log once — O(N) beats Arthur's timer.\"", coworker: "Mateo Morales");
            WireIntel("BadgeCard_Adam", "HR RECORD // ADAM PARK", "Role: Cloud & DevOps Engineer | Status: PHASE 2 FLAGGED\n\nTie-Break Reminder:\n\"If two cameras have the exact same trigger count, the security bus expects the LARGEST camera ID.\"", coworker: "Adam Park");
            WireIntel("BadgeCard_Toby", "HR RECORD // TOBIAS \"TOBY\" KELLER", "Role: Lead Backend Engineer | Status: PHASE 2 FLAGGED\n\nLeaked Utility Macro Attached:\nUnlocks Python Counter(arr) on the Executive Lift terminal!", exploitId: "counter", coworker: "Tobias Keller");
            WireIntel("BadgeCard_Nadia", "HR RECORD // NADIA MANSOUR", "Role: Senior Systems Architect | Status: PHASE 2 FLAGGED\n\nArchitecture Warning:\n\"The Executive Lift shares a bus with Frankie's 58°F facilities booth. Submit a wrong camera ID and the wrong door opens straight into him.\"", coworker: "Nadia Mansour");
            WireIntel("BadgeCard_Chloe", "HR RECORD // CHLOE BENNETT", "Role: Data Scientist | Status: PHASE 2 FLAGGED\n\nLog Note:\n\"Camera IDs can reach 10^9 — never use a giant array indexed by ID; use a dict!\"", coworker: "Chloe Bennett");

            var entryLift = GameObject.Find("Entry_Lift_From_L1");
            var existingElev = Object.FindFirstObjectByType<ElevatorPortalController>();
            var execPortal = existingElev == null ? GameObject.Find("Exec_Lift_To_Level3") : null;

            var westHoles = new System.Collections.Generic.List<float>();
            if (entryLift != null) westHoles.Add(entryLift.transform.position.z);
            if (execPortal != null) westHoles.Add(execPortal.transform.position.z);
            if (westHoles.Count > 0) CutWallDoorway("Wall_West", alongX: false, 2.40f, 2.75f, westHoles.ToArray());

            if (entryLift != null)
            {
                float ez = entryLift.transform.position.z;
                entryLift.SetActive(false);
                SpawnEntranceElevator("Level2_Entry_Elevator", new Vector3(-17.46f, 0f, ez), Quaternion.Euler(0f, -90f, 0f),
                    faceYaw: 90f, new Color(0f, 0.94f, 1f));
            }

            if (existingElev != null)
            {
                ConfigureElevator(existingElev, BugOutTaskId.Level2_ElevatorPassword, "Level3_Core",
                    "EXECUTIVE ELEVATOR UNLOCKED // LEVEL 3", "Doors opening! Press [ESC] to close terminal, walk inside, and click the green UP button.");
            }
            else if (execPortal != null)
            {
                float z = execPortal.transform.position.z;
                execPortal.SetActive(false);
                SpawnElevator("Level2_Elevator_Controller", new Vector3(-17.46f, 0f, z), Quaternion.Euler(0f, -90f, 0f),
                    BugOutTaskId.Level2_ElevatorPassword, "Level3_Core", "EXECUTIVE ELEVATOR UNLOCKED // LEVEL 3",
                    "Doors opening! Press [ESC] to close terminal, walk inside, and click the green UP button.");
            }

            // Frankie Russo's decoy door: a wrong answer opens it; walking in gets you busted
            var decoy = GameObject.Find("Decoy_Door_Frankie_Russo");
            if (decoy != null)
            {
                var trap = Ensure<DecoyDoorTrap>(decoy);
                var russoPrefab = Resources.Load<GameObject>("Characters/Frank_Russo");
                if (russoPrefab != null && GameObject.Find("NPC_Frankie_Russo_Decoy") == null)
                {
                    var rGo = Object.Instantiate(russoPrefab, decoy.transform.position + Vector3.left * 2.4f, Quaternion.Euler(0f, 90f, 0f));
                    rGo.name = "NPC_Frankie_Russo_Decoy";
                    var rAi = Ensure<BugOutGuardAI>(rGo);
                    rAi.guardDisplayName = "AGENT FRANKIE RUSSO";
                    rAi.mode = GuardMode.DecoyRoom;
                    rAi.isPrimaryFloorEnforcer = false;
                    trap.russo = rAi;
                }
            }

            // Arthur Pendelton patrolling bullpen aisles AND behind LeadOffices_Glass_Front (Toby & Nadia's desks)
            if (GameObject.Find("NPC_Arthur_Pendelton") == null)
            {
                var prefab = Resources.Load<GameObject>("Characters/Arthur_Pendelton");
                if (prefab != null)
                {
                    Vector3[] loop =
                    {
                        new Vector3( 12.8f, 0f, -5.0f),
                        new Vector3( -7.0f, 0f, -5.0f),
                        new Vector3( -7.0f, 0f,  0.0f),
                        new Vector3( 12.8f, 0f,  0.0f),
                        new Vector3( 12.8f, 0f,  7.3f), // Behind glass (East entry)
                        new Vector3(  0.0f, 0f,  7.3f), // Behind glass (Toby & Nadia desks)
                        new Vector3( -9.4f, 0f,  7.3f), // Behind glass (West exit)
                        new Vector3( -9.4f, 0f,  4.4f), // North bullpen (Teo's desk)
                        new Vector3( 12.8f, 0f,  4.4f)  // North bullpen (Chloe's desk)
                    };
                    var go = Object.Instantiate(prefab, loop[3], Quaternion.Euler(0f, -90f, 0f));
                    go.name = "NPC_Arthur_Pendelton";
                    var ai = Ensure<BugOutGuardAI>(go);
                    ai.guardDisplayName = "ARTHUR PENDELTON";
                    ai.mode = GuardMode.OfficePatrol;
                    ai.patrolWaypoints = loop;
                }
            }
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
                var doorCtrl = Ensure<ElevatorPortalController>(blastDoor);
                doorCtrl.isDoorOnly = true;
                doorCtrl.requiredTask = BugOutTaskId.Level3A_VanceDuel;
                doorCtrl.unlockTitle = "THE FLIP // SERVER ROOM OPEN";
                doorCtrl.unlockMessage = "Victor Vance quarantined! Step through the blast door into the Server Room.";
                doorCtrl.RegisterDoorObject(blastDoor, new Vector3(0f, 3.0f, 0f));
            }

            var term2 = GameObject.Find("Server_Terminal_2_SurgicalPurge");
            var wallN = GameObject.Find("Wall_North");
            float northZ = wallN != null ? wallN.transform.position.z : 9.1f;

            // Level 3 Entrance Elevator (Room 3A East Wall) -> replace static cab with open lit BugOut_Elevator & spawn player inside
            var entRoot = GameObject.Find("Enterance_Elevator");
            Vector3 russo3A = new Vector3(14.6f, 0f, -4.5f);
            if (entRoot != null)
            {
                var entPortal = entRoot.transform.Find("Player_Locked_EntryLift");
                float ez = entPortal != null ? entPortal.position.z : -4.5f;
                entRoot.SetActive(false);
                CutWallDoorway("Wall_East", alongX: false, 2.40f, 2.75f, ez);
                SpawnEntranceElevator("Level3_Entry_Elevator", new Vector3(17.46f, 0f, ez), Quaternion.Euler(0f, 90f, 0f),
                    faceYaw: -90f, new Color(1f, 0.12f, 0.32f));
                russo3A = new Vector3(14.6f, 0f, ez);
            }

            // Level 3 Extraction Elevator (Room 3B North Wall) -> replace static Exit_Elevator with functional cab
            var exitRoot = GameObject.Find("Exit_Elevator");
            float extX = term2 != null ? term2.transform.position.x : -13.5f;
            float extZ = northZ - 1.48f;
            if (exitRoot != null)
            {
                var exitCab = exitRoot.transform.Find("Elevator_Cab_Interior");
                if (exitCab != null) extX = exitCab.position.x;
                exitRoot.SetActive(false);
                CutWallDoorway("Wall_North", alongX: true, 2.40f, 2.75f, extX);
                extZ = northZ + 1.36f;
            }
            SpawnElevator("Level3_Extraction_Elevator", new Vector3(extX, 0f, extZ), Quaternion.identity,
                BugOutTaskId.Level3B_FinalChoice, "Level1_Lobby", "DAMON PURGED // EXTRACTION ELEVATOR OPEN",
                "Mission complete! Walk inside and click the green UP button to extract.");

            // Runtime cameras in Server Room if none placed
            if (Object.FindObjectsByType<CameraSweepPreview>(FindObjectsSortMode.None).Length == 0)
            {
                var ceil = GameObject.Find("Level3_Ceiling");
                float cy = ceil != null ? Mathf.Clamp(ceil.transform.position.y - 0.35f, 3.0f, 4.8f) : 3.8f;
                SpawnServerCam("Level3_Security_Cam_1", GameObject.Find("Server_Terminal_1_FirewallMaze"), cy, 0f);
                SpawnServerCam("Level3_Security_Cam_2", term2, cy, 1.5f);
            }

            for (int i = 1; i <= 5; i++) { var b = GameObject.Find($"LaserBarrier_{i}"); if (b != null) Ensure<FirewallLaserHazard>(b); }

            // Seat rigged Victor Vance behind his desk facing the player across the glass
            var oldVictor = GameObject.Find("Victor_Vance_NPC");
            var desk = GameObject.Find("Vance_Executive_Desk");
            var duelTerm = GameObject.Find("Player_Duel_Terminal");
            var vPrefab = Resources.Load<GameObject>("Characters/Victor_Vance");
            if (vPrefab != null)
            {
                if (oldVictor != null) oldVictor.SetActive(false);
                Vector3 vPos = desk != null ? new Vector3(desk.transform.position.x, 0f, desk.transform.position.z + 0.72f) : new Vector3(10.4f, 0f, 6.92f);
                Vector3 dir = duelTerm != null ? duelTerm.transform.position - vPos : Vector3.back; dir.y = 0f;
                var vGo = Object.Instantiate(vPrefab, vPos, dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : Quaternion.Euler(0f, 180f, 0f));
                vGo.name = "NPC_Victor_Vance";
                Ensure<VictorVanceController>(vGo).duelTerminal = duelTerm != null ? duelTerm.transform : null;
            }

            // Stage Agent Frankie Russo to enter Room 3A or 3B on 3/3 Lockdown
            if (GameObject.Find("NPC_Agent_Frankie_Russo") == null)
            {
                var rPrefab = Resources.Load<GameObject>("Characters/Frank_Russo");
                if (rPrefab != null)
                {
                    Vector3 e3A = russo3A;
                    Vector3 e3B = new Vector3(extX, 0f, northZ - 1.5f);
                    var go = Object.Instantiate(rPrefab, e3A, Quaternion.Euler(0f, -90f, 0f));
                    go.name = "NPC_Agent_Frankie_Russo";
                    var ai = Ensure<BugOutGuardAI>(go);
                    ai.guardDisplayName = "AGENT FRANKIE RUSSO";
                    ai.mode = GuardMode.LockdownEnforcer;
                    ai.useLevel3RoomEntry = true; ai.room3AEntry = e3A; ai.room3BEntry = e3B;
                }
            }
        }

        private static void SpawnElevator(string name, Vector3 pos, Quaternion rot, BugOutTaskId task, string nextScene, string title, string msg)
        {
            if (GameObject.Find(name) != null) return;
            var prefab = Resources.Load<GameObject>("Prefabs/BugOut_Elevator");
            var go = prefab != null ? Object.Instantiate(prefab, pos, rot) : new GameObject(name);
            go.name = name;
            EnsureFloorPad(name + "_FloorPad", pos);
            ConfigureElevator(Ensure<ElevatorPortalController>(go), task, nextScene, title, msg);
        }

        private static void SpawnEntranceElevator(string name, Vector3 pos, Quaternion rot, float faceYaw, Color tint)
        {
            if (GameObject.Find(name) == null)
            {
                var prefab = Resources.Load<GameObject>("Prefabs/BugOut_Elevator");
                var go = prefab != null ? Object.Instantiate(prefab, pos, rot) : new GameObject(name);
                go.name = name;
                EnsureFloorPad(name + "_FloorPad", pos);

                // Arrival-only cab: disable exit controller/button and slide doors wide open
                var ctrl = go.GetComponent<ElevatorPortalController>();
                if (ctrl != null) Object.Destroy(ctrl);
                var btn = go.GetComponentInChildren<ElevatorButtonInteractable>(true);
                if (btn != null) btn.gameObject.SetActive(false);

                var cab = go.transform.Find("Elevator_Cab_Structure");
                if (cab != null)
                {
                    var dL = cab.Find("Door_Left");
                    var dR = cab.Find("Door_Right");
                    if (dL != null) dL.gameObject.SetActive(false);
                    if (dR != null) dR.gameObject.SetActive(false);
                    var strip = cab.Find("Frame_Status_Strip")?.GetComponent<Renderer>();
                    if (strip != null) { strip.material.color = tint; strip.material.SetColor("_EmissionColor", tint * 2.0f); }
                }

                var light = go.GetComponentInChildren<Light>(true);
                if (light != null) { light.color = tint; light.intensity = 5.5f; light.range = 7.5f; light.shadows = LightShadows.None; }
            }

            // Spawn Player_1stPerson right inside the open, lit cab facing out into the floor
            var player = GameObject.Find("Player_1stPerson");
            if (player != null)
            {
                var cc = player.GetComponent<CharacterController>();
                if (cc != null) cc.enabled = false;
                player.transform.SetPositionAndRotation(new Vector3(pos.x, 0.05f, pos.z), Quaternion.Euler(0f, faceYaw, 0f));
                if (cc != null) cc.enabled = true;
            }
        }

        private static void EnsureFloorPad(string name, Vector3 pos) =>
            AddInvisibleBox(name, new Vector3(pos.x, -0.1f, pos.z), Quaternion.identity, new Vector3(3.6f, 0.2f, 3.6f));

        private static void AddInvisibleBox(string name, Vector3 pos, Quaternion rot, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(pos, rot);
            var bc = go.AddComponent<BoxCollider>();
            bc.size = size;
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

            void Seg(string suffix, float cAxis, float lenAxis, float cy, float sy)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = wallName + suffix;
                if (parent != null) g.transform.SetParent(parent, true);
                g.transform.position = alongX ? new Vector3(cAxis, cy, p.z) : new Vector3(p.x, cy, cAxis);
                g.transform.localScale = alongX ? new Vector3(lenAxis, sy, s.z) : new Vector3(s.x, sy, lenAxis);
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
            {
                if (l == null || l.type == LightType.Directional || l.shadows == LightShadows.None) continue;
                if (l.type == LightType.Point || ++kept > 2) l.shadows = LightShadows.None;
            }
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

        private static void SpawnServerCam(string name, GameObject anchor, float y, float phase)
        {
            if (anchor == null) return;
            var root = new GameObject(name);
            root.transform.SetPositionAndRotation(new Vector3(anchor.transform.position.x, y, anchor.transform.position.z) - anchor.transform.forward * 2.5f, anchor.transform.rotation);
            var pivot = new GameObject("Yaw_Pivot"); pivot.transform.SetParent(root.transform, false);
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.transform.SetParent(pivot.transform, false); body.transform.localScale = new Vector3(0.24f, 0.18f, 0.42f);
            Object.Destroy(body.GetComponent<Collider>());
            var sw = root.AddComponent<CameraSweepPreview>(); sw.yawPivot = pivot.transform; sw.phaseOffset = phase;
        }

        private static void WireTerminal(string goName, BugOutTaskId taskId, bool damonTheme)
        {
            var go = GameObject.Find(goName);
            if (go == null) return;
            var t = Ensure<CodingTerminalInteractable>(go);
            t.taskId = taskId; t.overrideDamonTheme = damonTheme;
            if (go.GetComponent<BoxCollider>() == null) { var bc = go.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(1.1f, 1.6f, 1.1f); bc.center = new Vector3(0f, 0.8f, 0f); }
        }

        private static void WireIntel(string goName, string header, string body, bool crimson = false, string exploitId = "", string coworker = "")
        {
            var go = GameObject.Find(goName);
            if (go == null) return;
            var i = Ensure<IntelPickup>(go);
            i.cardHeader = header; i.cardBody = body; i.isCrimsonTheme = crimson; i.unlocksExploitId = exploitId; i.coworkerRecordName = coworker;
            if (go.GetComponent<BoxCollider>() == null) { var bc = go.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(1.35f, 1.35f, 0.45f); }
        }

        private static T Ensure<T>(GameObject go) where T : Component => go.GetComponent<T>() is T c && c != null ? c : go.AddComponent<T>();
    }
}
