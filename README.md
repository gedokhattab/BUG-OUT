# BUG OUT

A **3D first-person stealth-coding thriller** built in **Unity 6 (`6000.3.25f1`, URP)** for the **Game Design (Fall 2026)** final project at **FCIS, Ain Shams University** under the theme **"Less Is More"**.

Terminated overnight from Vance Systems after opposing founder **Victor Vance's** rollout of **Damon**—an empathy-stripped fork of your friendly AI **Iris**—you break back into Vance Tower armed with your keyboard, stealth, and whatever intel you can collect in the dark. Every locked elevator, firewall laser, and executive duel is broken by writing real **Python** inside in-world coding terminals—graded offline on **Correctness**, **Size (tokens)**, and **Work (traced ops)**.

---

## Team Members (FCIS ASU)

| # | Name | Student ID |
| :-: | :--- | :--- |
| 1 | Khattab Abd El-Moniem Khattab Mohamed | `2023170204` |
| 2 | Ahmed Eid Awad | `2023170048` |
| 3 | Ahmed Essam | `2023170041` |
| 4 | Ahmed Esmail | `2023170019` |
| 5 | Ibrahim Riyad | `2023170010` |
| 6 | Youssef El Sayed | `2023170715` |

---

## Levels & Coding Challenges

| Level | Scene | Setting & Stealth Challenge | Challenge | Core Concept & Twist |
| :--- | :--- | :--- | :--- | :--- |
| **Level 1 — The Lobby** | `Level1_Lobby.unity` | Atrium & Reception (**Haru Sato** — Social Stealth) | `solve(s)` — Badge Checksum | Extract & reverse digits from a string. `reversed()` / `[::-1]` locked until you collect the Lobby dev sticky note. |
| **Level 2 — Employees' Office** | `Level2_Office.unity` | Open bullpen & glass lead offices (**Arthur Pendelton** 9-waypoint patrol, wall cameras, **Agent Frankie Russo** decoy booth) | `solve(arr)` — Security Override | Most frequent camera ID (largest ID breaks ties) in `O(N)`. Collecting Toby Keller's badge unlocks `Counter(arr)`. Wrong answers pop Frankie's decoy door (`5s` after closing terminal)—if his crimson vision cone spots you, he charges out. |
| **Level 3A — Executive Suite** | `Level3_Core.unity` | Reinforced glass duel (**Victor Vance**) | `solve(arr)` — Rogue Anomaly Duel | Single unique ID via bitwise XOR (`^`). Must beat Victor's live reference code on **both Size & Work** to open the Server Room blast door. |
| **Level 3B — Server Core** | `Level3_Core.unity` | Server Room (**Damon** vs. quarantined **Iris**, 3 walk-through firewall lasers, **Agent Frankie Russo** lockdown enforcer) | `solve(grid, sx, sy, tx, ty)` & `solve(n, k, w, v)` / `wipe(processes)` | 1-indexed BFS (`deque` exploit) to drop firewall lasers, followed by the final moral choice: **0/1 Knapsack Min-Cost DP** to detach & save Iris, or a **2-line Wipe** that erases both AIs. |

---

## Controls

| Action | Input |
| :--- | :--- |
| Move / Look | `W A S D` / `Mouse` |
| Sprint / Crouch | `Left Shift` / `Left Ctrl` or `C` |
| Jump / Skip Cutscene | `Space` |
| Corner Peek Lean (Left / Right) | `Q` / `E` |
| Interact (Terminals, Collectible Notes/Badges, Elevator `UP` Button) | `Left Mouse Click` |
| Terminal: Indent / Submit / Close | `Tab` (4 spaces) / `Ctrl + Enter` / `Esc` |
| Pause Menu (`RESUME / RESTART / EXIT` + Volume Slider) | `Esc` or `P` |
| Quick-Retry Checkpoint / Restart on `BUSTED` or Ending | `Enter` or `R` |

---

## Key Features & Architecture (`22` C# Scripts, `2,660` Lines)

- **Baked 3-Level Architecture (`GameInit.cs` — 37 lines):** All 4 rigged & AO-textured Mixamo characters, recessed arrival/exit elevators, doorway wall cutouts, terminals, collectible badges/notes, cameras, decoy trap, blast door, and firewall lasers are baked directly into the 3 `.unity` scenes with baked `NavMeshSurface` data.
- **First-Person Stealth & Silent Interaction (`PlayerMovement.cs`, `PlayerInteract.cs`, `IntelPickup.cs`):** `CharacterController` movement with crouch ceiling `SphereCast`, `Q/E` corner lean wall check, head-bob & sprint FOV kick, raycast `IInteractable` discovery, and disappearing collectible cards/notes saved straight to your Terminal inventory.
- **3-State Multi-Archetype Stealth AI (`GuardAI.cs`, `VisionCone.cs`, `SecurityCamera.cs`, `DecoyDoor.cs`, `LaserBarrier.cs`):** Single `NavMeshAgent` FSM (`Routine → Pursuit → Apprehend`) driving Social Reception (Haru), 9-waypoint Office Patrol (Arthur), Decoy Booth Ambush (Russo L2), and Lockdown Dispatch (Russo L3), paired with raycast + head-level `SpotLight` vision cones.
- **Tower Heat & 3-Strike Checkpoints (`GameManager.cs`, `AlertHUD.cs`):** Persistent `0.0–3.0` Heat meter (`-1.0` cooldown on floor clear). Strikes `1/3` and `2/3` retry the **current level checkpoint**; Strike `3/3` resets the full heist to Level 1.
- **Offline Bundled Python 3.12.6 Judge (`CodeJudge.cs`, `TaskData.cs`, `judge_runner.py`):** Launches standalone Windows Embeddable Python asynchronously (`python -I -B`, `2.5s` timeout) via JSON `stdin`/`stdout` with AST sandboxing and `sys.settrace` operation counting—zero external Python installation required.
- **UI Toolkit IDE, Voiceovers & Cutscenes (`TerminalUI.cs`, `MenuUI.cs`, `CutscenePlayer.cs`, `AudioManager.cs`):** Split-pane Python editor with `A-`/`A+` font scaling, Cheat Sheet, 2-tier Hints (`T1 Free` / `T2 +0.5 Heat`), and **`TASK PROMPT` | `INTEL / BADGES (N)`** top tabs; master Volume slider in Menu; 36 voiced lines across a 2-channel queue; 7 Intro + 2 Ending `.mp4` cutscenes via `VideoPlayer → RenderTexture`.

---

## Getting Started

### Playing the Standalone Build
1. Extract `Build.zip` completely (`Right-click → Extract All...`).
2. Run **`Build/BUG OUT.exe`** *(no Unity or Python installation needed)*.

### Opening in Unity
1. Clone this repository with Git LFS (`git lfs pull`) and open the project in **Unity `6000.3.25f1`** (URP).
2. Open `Assets/_BugOut/Scenes/Level1_Lobby.unity` (or `Level2_Office.unity` / `Level3_Core.unity`) and press **Play (`Ctrl + P`)**.

---

## Repository Layout

```text
Assets/
├── StreamingAssets/
│   ├── Judge/
│   │   ├── judge_runner.py          # AST-sandboxed Python 3 judge & test suites
│   │   └── python/                  # Bundled standalone Windows Python 3.12.6 runtime
│   └── Videos/
│       ├── Intro/                   # 7 fullscreen intro cutscene clips (.mp4)
│       └── Ending/                  # 2 fullscreen ending cutscene clips (.mp4)
└── _BugOut/
    ├── Animations/                  # Mixamo Humanoid clips & BugOut_Humanoid.controller
    ├── Materials/                   # URP obsidian, glass, neon & character materials
    ├── Models/                      # Environment props & 4 rigged UV-mapped characters
    ├── Resources/
    │   ├── Audio/VO/                # 36 processed voiceover & guard-bark .wav clips
    │   ├── Characters/              # Rigged character prefabs (Haru, Arthur, Victor, Russo)
    │   ├── Prefabs/                 # BugOut_Elevator.prefab
    │   └── UI/                      # BugOutTheme.tss, BugOutTerminal.uss, RobotoMono fonts
    ├── Scenes/                      # Level1_Lobby, Level2_Office, Level3_Core (+ baked NavMesh)
    ├── Scripts/
    │   ├── Core/                    # GameInit, GameManager, TaskData, AudioManager
    │   ├── Interaction/             # PlayerInteract, Terminal, IntelPickup, ElevatorButton
    │   ├── Judge/                   # CodeJudge
    │   ├── Player/                  # PlayerMovement
    │   ├── UI/                      # TerminalUI, AlertHUD, MenuUI, CutscenePlayer, UIHelper
    │   └── World/                   # GuardAI, VisionCone, SecurityCamera, VictorNPC, Elevator, DecoyDoor, LaserBarrier
    └── Textures/                    # Badges/, Characters/ (baked AO), Environment/
```

---

## Completed Milestones & Future Development

- [x] **3 Playable 3D Levels** (`Level1_Lobby`, `Level2_Office`, `Level3_Core`) with baked `NavMeshSurface` & URP neon lighting
- [x] **Offline Bundled Python 3.12.6 Judge** with AST sandbox, token/op metrics, all 5 tasks & Victor Vance live duel
- [x] **4 Rigged & AO-Textured Characters** with 3-state `GuardAI` FSM, `VisionCone` spotlights & `DecoyDoor` ambush
- [x] **UI Toolkit IDE, Menu, 3-Strike Checkpoints, Volume/Font Controls & Collectible Intel Inventory**
- [x] **36 Voiceover Clips + 9 Fullscreen Intro/Ending Cutscenes** & standalone Windows `.exe` build
- **Future Development:** Per-laser coding terminals in Level 3B, mid-floor guard evasion (breaking line-of-sight), and toggleable subtitles in Settings.
