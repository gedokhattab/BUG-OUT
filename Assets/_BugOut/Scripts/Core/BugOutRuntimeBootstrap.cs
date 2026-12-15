using BugOut.Interaction;
using BugOut.Judge;
using BugOut.UI;
using BugOut.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BugOut.Core
{
    /// <summary>
    /// Auto-wires PlayerInteractor, CodingTerminalInteractable, and IntelPickup on Play Mode
    /// without modifying any saved scene transforms.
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
            BugOutJudgeManager.EnsureInstance().HookTerminal();

            var hud = StealthAlertHUD.EnsureInstance();
            var player = GameObject.Find("Player_1stPerson");
            if (player != null)
            {
                hud.SetSpawnPoint(player.transform.position, player.transform.rotation);
                var interactor = Ensure<PlayerInteractor>(player);
                if (interactor.playerCamera == null)
                    interactor.playerCamera = player.GetComponentInChildren<Camera>();
            }

            string sn = scene.name;
            if (sn.Contains("Level1"))
            {
                WireTerminal("Vance_Coding_Terminal", BugOutTaskId.Level1_BadgeChecksum, false);

                WireIntel("Intel_StickyNote_ASCII",
                    "IT REMINDER // LOBBY RECEPTION",
                    "\"ASCII digits sit between '0' and '9'.\nStop trying to cast letters to int().\"\n\n— Vance Systems IT Desk");

                WireIntel("Exploit_StickyNote_SliceStep",
                    "LEAKED DEV NOTE // TURNSTILE PARSER",
                    "\"Legacy lobby turnstile parser still accepts Python slice step:\n\n    s[::-1]\n\nDon't let Victor see this.\"",
                    exploitId: "slice_step");

                WireIntel("Haru_Monitor_TerminatedAlert",
                    "LOBBY DESK // HARU SATO",
                    "ALERT ON SCREEN: Former Engineer — STATUS: TERMINATED.\n\nTaped beside the bezel:\n\"NOTE_TO_SELF [H.SATO]: Pick up strawberries after lobby shift. Leave Mei's lunchbox by the door with the little penguin doodle.\"");

                WireLevel1Elevator();
            }
            else if (sn.Contains("Level2"))
            {
                WireTerminal("Level2_Password_Terminal", BugOutTaskId.Level2_ElevatorPassword, false);

                WireIntel("BadgeCard_Teo",
                    "HR RECORD // MATEO \"TEO\" MORALES",
                    "Role: QA Automation Lead | Status: PHASE 2 FLAGGED\n\nCamera Log Note:\n\"Count each camera ID in a dictionary so you only scan the log once — O(N) beats Arthur's timer.\"",
                    coworkerName: "Mateo Morales");

                WireIntel("BadgeCard_Adam",
                    "HR RECORD // ADAM PARK",
                    "Role: Cloud & DevOps Engineer | Status: PHASE 2 FLAGGED\n\nTie-Break Reminder:\n\"If two cameras have the exact same trigger count, the security bus expects the LARGEST camera ID.\"",
                    coworkerName: "Adam Park");

                WireIntel("BadgeCard_Toby",
                    "HR RECORD // TOBIAS \"TOBY\" KELLER",
                    "Role: Lead Backend Engineer | Status: PHASE 2 FLAGGED\n\nLeaked Utility Macro Attached:\nUnlocks Python Counter(arr) on the Executive Lift terminal!",
                    exploitId: "counter", coworkerName: "Tobias Keller");

                WireIntel("BadgeCard_Nadia",
                    "HR RECORD // NADIA MANSOUR",
                    "Role: Senior Systems Architect | Status: PHASE 2 FLAGGED\n\nArchitecture Warning:\n\"The Executive Lift shares a bus with Frankie's 58°F facilities booth. Submit a wrong camera ID and the wrong door opens straight into him.\"",
                    coworkerName: "Nadia Mansour");

                WireIntel("BadgeCard_Chloe",
                    "HR RECORD // CHLOE BENNETT",
                    "Role: Data Scientist | Status: PHASE 2 FLAGGED\n\nLog Note:\n\"Camera IDs can reach 10^9 — never use a giant array indexed by ID; use a dict!\"",
                    coworkerName: "Chloe Bennett");

                WireLevel2Elevator();
            }
            else if (sn.Contains("Level3"))
            {
                WireTerminal("Player_Duel_Terminal", BugOutTaskId.Level3A_VanceDuel, true);

                // ONLY the XOR whiteboard on Level 3A
                WireIntel("OffAngle_XOR_Whiteboard",
                    "// DRAFT AUDIT NOTES (DO NOT ERASE)",
                    "Bitwise reminder:\n    x ^ x = 0   and   x ^ 0 = x\n\nOrder doesn't matter. Paired IDs cancel to zero.",
                    crimson: true);

                WireTerminal("Server_Terminal_1_FirewallMaze", BugOutTaskId.Level3B_FirewallMaze, true);
                WireTerminal("Server_Terminal_2_SurgicalPurge", BugOutTaskId.Level3B_FinalChoice, true);

                WireLevel3BlastDoor();
                WireLevel3ExtractionElevator();
                SpawnLevel3Cameras();
            }

            WireSecurityCameras(sn.Contains("Level3"));
        }

        private static void WireSecurityCameras(bool crimsonIdle = false)
        {
            var cameras = Object.FindObjectsByType<CameraSweepPreview>(FindObjectsSortMode.None);
            int idx = 1;
            foreach (var cam in cameras)
            {
                if (cam == null) continue;
                var det = Ensure<SecurityCameraDetector>(cam.gameObject);
                det.cameraLabel = $"CAM-{idx:00}";
                if (crimsonIdle)
                {
                    var cone = cam.GetComponent<VisionConeDetector>();
                    if (cone != null) cone.idleColor = new Color(1f, 0.22f, 0.35f, 1f);
                }
                idx++;
            }
        }

        private static void SpawnLevel3Cameras()
        {
            if (Object.FindObjectsByType<CameraSweepPreview>(FindObjectsSortMode.None).Length > 0) return;

            var ceiling = GameObject.Find("Level3_Ceiling");
            float ceilY = ceiling != null ? Mathf.Clamp(ceiling.transform.position.y - 0.35f, 3.0f, 4.8f) : 3.8f;

            var term1 = GameObject.Find("Server_Terminal_1_FirewallMaze");
            if (term1 != null)
            {
                Vector3 pos = new Vector3(term1.transform.position.x, ceilY, term1.transform.position.z) - term1.transform.forward * 2.5f;
                CreateRuntimeCamera("Level3_Security_Cam_1", pos, term1.transform.rotation, 0f);
            }

            var term2 = GameObject.Find("Server_Terminal_2_SurgicalPurge");
            if (term2 != null)
            {
                Vector3 pos = new Vector3(term2.transform.position.x, ceilY, term2.transform.position.z) - term2.transform.forward * 2.5f;
                CreateRuntimeCamera("Level3_Security_Cam_2", pos, term2.transform.rotation, 1.5f);
            }
        }

        private static void CreateRuntimeCamera(string camName, Vector3 pos, Quaternion rot, float phaseOffset)
        {
            var root = new GameObject(camName);
            root.transform.SetPositionAndRotation(pos, rot);

            var pivot = new GameObject("Yaw_Pivot");
            pivot.transform.SetParent(root.transform, false);

            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Camera_Housing";
            body.transform.SetParent(pivot.transform, false);
            body.transform.localScale = new Vector3(0.24f, 0.18f, 0.42f);
            var col = body.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);

            var sweep = root.AddComponent<CameraSweepPreview>();
            sweep.yawPivot = pivot.transform;
            sweep.phaseOffset = phaseOffset;
        }

        private static void WireLevel1Elevator()
        {
            if (GameObject.Find("Level1_Elevator_Controller") != null) return;

            var cab = GameObject.Find("Elevator_Cab_Interior");
            var portal = GameObject.Find("Elevator_Exterior_Portal");
            var anchor = portal != null ? portal : cab;
            if (anchor == null) return;

            Vector3 portalPos = portal != null
                ? new Vector3(portal.transform.position.x, 0f, portal.transform.position.z)
                : new Vector3(cab.transform.position.x, 0f, cab.transform.position.z - 1.5f);

            // Disable the old static elevator portal/cab so it doesn't block or clip with the working elevator.
            if (portal != null) portal.SetActive(false);
            if (cab != null) cab.SetActive(false);

            // Cut a 2.1m x 2.55m doorway through Wall_North_Back at the elevator's X position so the cab sits behind the wall.
            CutDoorwayInWall("Wall_North_Back", portalPos.x, 2.1f, 2.55f);

            var host = new GameObject("Level1_Elevator_Controller");
            // Place the 2.8m-deep cab (doors at localZ = -1.34) right at the old elevator's location behind the wall.
            host.transform.position = new Vector3(portalPos.x, 0f, 10.35f);
            host.transform.rotation = Quaternion.identity;

            var elev = host.AddComponent<ElevatorPortalController>();
            elev.buildElevatorStructure = true;
            elev.buildDoorsAndButtonOnly = false;
            elev.requiredTask = BugOutTaskId.Level1_BadgeChecksum;
            elev.nextSceneName = "Level2_Office";
            elev.unlockTitle = "ELEVATOR UNLOCKED // LEVEL 2";
            elev.unlockMessage = "Doors opening! Press [ESC] to close terminal, walk inside, and click the green UP button.";
        }

        private static void CutDoorwayInWall(string wallName, float holeCenterX, float holeWidth, float holeHeight)
        {
            var wall = GameObject.Find(wallName);
            if (wall == null) return;

            Vector3 wallPos = wall.transform.position;
            Vector3 wallScale = wall.transform.localScale;
            var mr = wall.GetComponent<MeshRenderer>();
            Material wallMat = mr != null ? mr.sharedMaterial : null;
            Transform parent = wall.transform.parent;

            float wallLeft = wallPos.x - wallScale.x * 0.5f;
            float wallRight = wallPos.x + wallScale.x * 0.5f;
            float wallBottom = wallPos.y - wallScale.y * 0.5f;
            float wallTop = wallPos.y + wallScale.y * 0.5f;

            float holeLeft = holeCenterX - holeWidth * 0.5f;
            float holeRight = holeCenterX + holeWidth * 0.5f;

            wall.SetActive(false);

            if (holeLeft > wallLeft + 0.05f)
            {
                float w = holeLeft - wallLeft;
                CreateWallSegment($"{wallName}_Left", parent, new Vector3(wallLeft + w * 0.5f, wallPos.y, wallPos.z), new Vector3(w, wallScale.y, wallScale.z), wallMat);
            }
            if (wallRight > holeRight + 0.05f)
            {
                float w = wallRight - holeRight;
                CreateWallSegment($"{wallName}_Right", parent, new Vector3(holeRight + w * 0.5f, wallPos.y, wallPos.z), new Vector3(w, wallScale.y, wallScale.z), wallMat);
            }
            if (wallTop > holeHeight + 0.05f)
            {
                float h = wallTop - holeHeight;
                CreateWallSegment($"{wallName}_Header", parent, new Vector3(holeCenterX, holeHeight + h * 0.5f, wallPos.z), new Vector3(holeWidth, h, wallScale.z), wallMat);
            }
        }

        private static void CreateWallSegment(string segName, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = segName;
            if (parent != null) go.transform.SetParent(parent, true);
            go.transform.position = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }

        private static void WireLevel2Elevator()
        {
            var elev = Object.FindFirstObjectByType<ElevatorPortalController>();
            if (elev == null)
            {
                var placed = GameObject.Find("BugOut_Elevator") ?? GameObject.Find("Executive_Elevator_Portal");
                if (placed != null) elev = Ensure<ElevatorPortalController>(placed);
            }
            if (elev == null) return;

            elev.isDoorOnly = false;
            elev.requiredTask = BugOutTaskId.Level2_ElevatorPassword;
            elev.nextSceneName = "Level3_Core";
            elev.unlockTitle = "EXECUTIVE ELEVATOR UNLOCKED // LEVEL 3";
            elev.unlockMessage = "Doors opening! Press [ESC] to close terminal, walk inside, and click the green UP button.";
        }

        private static void WireLevel3BlastDoor()
        {
            var blastDoor = GameObject.Find("ServerRoom_Blast_Door");
            if (blastDoor == null) return;

            var elev = Ensure<ElevatorPortalController>(blastDoor);
            elev.isDoorOnly = true;
            elev.buildElevatorStructure = false;
            elev.requiredTask = BugOutTaskId.Level3A_VanceDuel;
            elev.unlockTitle = "THE FLIP // SERVER ROOM OPEN";
            elev.unlockMessage = "Victor Vance quarantined! Step through the blast door into the Server Room.";
            elev.RegisterDoorObject(blastDoor, new Vector3(0f, 3.0f, 0f));
        }

        private static void WireLevel3ExtractionElevator()
        {
            if (GameObject.Find("Level3_Extraction_Elevator") != null) return;

            var term2 = GameObject.Find("Server_Terminal_2_SurgicalPurge");
            var wallNorth = GameObject.Find("Wall_North");
            float northZ = wallNorth != null ? wallNorth.transform.position.z : 9.1f;
            float xPos = term2 != null ? term2.transform.position.x : -4.5f;

            var host = new GameObject("Level3_Extraction_Elevator");
            host.transform.position = new Vector3(xPos, 0f, northZ - 1.48f);
            host.transform.rotation = Quaternion.identity;

            var elev = host.AddComponent<ElevatorPortalController>();
            elev.buildElevatorStructure = true;
            elev.buildDoorsAndButtonOnly = false;
            elev.requiredTask = BugOutTaskId.Level3B_FinalChoice;
            elev.nextSceneName = "Level1_Lobby";
            elev.unlockTitle = "DAMON PURGED // EXTRACTION ELEVATOR OPEN";
            elev.unlockMessage = "Mission complete! Walk inside and click the green UP button to extract.";
        }

        private static void WireTerminal(string goName, BugOutTaskId taskId, bool damonTheme)
        {
            var go = GameObject.Find(goName);
            if (go == null) return;
            var term = Ensure<CodingTerminalInteractable>(go);
            term.taskId = taskId;
            term.overrideDamonTheme = damonTheme;

            if (go.GetComponent<BoxCollider>() == null)
            {
                var bc = go.AddComponent<BoxCollider>();
                bc.isTrigger = true;
                bc.size = new Vector3(1.1f, 1.6f, 1.1f);
                bc.center = new Vector3(0f, 0.8f, 0f);
            }
        }

        private static void WireIntel(string goName, string header, string body,
            bool crimson = false, string exploitId = "", string coworkerName = "")
        {
            var go = GameObject.Find(goName);
            if (go == null) return;
            var intel = Ensure<IntelPickup>(go);
            intel.cardHeader = header;
            intel.cardBody = body;
            intel.isCrimsonTheme = crimson;
            intel.unlocksExploitId = exploitId;
            intel.coworkerRecordName = coworkerName;

            if (go.GetComponent<BoxCollider>() == null)
            {
                var bc = go.AddComponent<BoxCollider>();
                bc.isTrigger = true;
                bc.size = new Vector3(1.35f, 1.35f, 0.45f);
            }
        }

        private static T Ensure<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }
    }
}
