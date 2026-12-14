using BugOut.Interaction;
using BugOut.Judge;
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

            var player = GameObject.Find("Player_1stPerson");
            if (player != null)
            {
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
            }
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
