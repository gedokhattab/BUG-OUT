# BUG OUT

A **1st-person 3D stealth-coding thriller** built in **Unity 6 (URP)** with a *Tron: Ares* dark-obsidian and neon visual style (**Iris Cyan `#00F0FF`** vs. **Damon Crimson `#FF0D52`**).

Terminated overnight from Vance Systems, you slip back into the tower armed with your keyboard, a rogue AI handler (**Iris**), and whatever intel you can uncover in the dark. Every locked elevator, firewall laser, and executive duel is broken by writing real **Python** inside in-world coding terminals — graded on **Correctness**, **Size (tokens)**, and **Work (ops)**.

---

## Levels & Coding Challenges

| Level | Setting | Challenge | Core Concept & Twist |
| :--- | :--- | :--- | :--- |
| **Level 1 — The Lobby** | Atrium & Reception (*Haru Sato*) | `solve(s)` — Badge Checksum | Extract & reverse digits from a string. `reversed()` / `[::-1]` locked until you find the Lobby dev sticky note. |
| **Level 2 — Employees' Office** | Open bullpen (*Arthur Pendelton*, cameras, *Frankie Russo*) | `solve(arr)` — Security Override | Most frequent camera ID (largest ID breaks ties) in $O(N)$. Scanning Toby Keller's desk unlocks `Counter(arr)`. Wrong answers route into Frankie's room. |
| **Level 3A — Executive Suite** | Glass-partitioned duel (*Victor Vance*) | `solve(arr)` — Rogue Anomaly Duel | Single unique ID via bitwise XOR (`^`). Must beat Victor's live reference code on **both Size & Work** to flip the lockdown and unlock the Server Room. |
| **Level 3B — Server Core** | Multi-aisle Server Room (*Damon* vs. *Iris*) | `solve(grid, sx, sy, tx, ty)` & `solve(n, k, w, v)` / `wipe(processes)` | 1-indexed BFS to drop firewall lasers, followed by the final choice: **0/1 Knapsack Min-Cost DP** to detach & save Iris, or a **2-line Wipe** that erases both AIs. |

---

## Controls

| Action | Input |
| :--- | :--- |
| Move / Look | `W A S D` / `Mouse` |
| Sprint / Crouch / Kinetic Slide | `Left Shift` / `Left Ctrl` or `C` / `Shift + Crouch` |
| Jump | `Space` |
| Corner Lean (Left / Right) | `Q` / `E` |
| Interact (Terminals, Notes, Badges) | `Left Mouse Click` |
| Terminal: Indent / Submit / Close | `Tab` (4 spaces) / `Ctrl + Enter` / `Esc` |

---

## Architecture

- **Movement & Silent Interaction:** `BugOutFirstPersonWalker.cs` + `PlayerInteractor.cs` (zero-HUD interaction discovery).
- **UI Toolkit Terminal & Intel Cards:** `TerminalUIController.cs`, `IntelOverlayUI.cs`, `BugOutUIToolkitHelper.cs`, styled with `Resources/UI/BugOutTheme.tss` + `BugOutTerminal.uss` and bundled open-source **Roboto Mono** SDF fonts.
- **Sandboxed Python 3 Subprocess Judge:**
  - `BugOutJudgeManager.cs` spawns Python asynchronously (`python -I -B`) with a strict **2.5s TLE timeout** and JSON stdin/stdout IPC.
  - `Assets/StreamingAssets/Judge/judge_runner.py` validates player code with Python's `ast` module (blocking unsafe imports/builtins and enforcing per-level exploit locks), measures Work ops via `sys.settrace`, and runs hidden stress tests + live Victor Vance duel benchmarks.
- **Auto-Wired Runtime Bootstrap:** `BugOutRuntimeBootstrap.cs` wires terminals, intel cards, and the judge cleanly on Play Mode without overwriting scene edits.

---

## Getting Started

### Prerequisites
- **Unity `6000.3.25f1`** (URP)
- **Python 3.10+** available on system `PATH` *(or place a Windows Embeddable Python distribution inside `Assets/StreamingAssets/Judge/python/python.exe` for standalone builds)*

### Running in Unity
1. Clone this repository and open the Unity project folder in **Unity Hub** (`6000.3.25f1`).
2. Open any scene under `Assets/_BugOut/Scenes/`:
   - `Level1_Lobby.unity`
   - `Level2_Office.unity`
   - `Level3_Core.unity`
3. Press **Play (`Ctrl + P`)**, walk up to any coding terminal or desk note, and **Left-Click** to interact.

---

## Repository Layout

```text
Assets/
├── StreamingAssets/Judge/
│   └── judge_runner.py              # AST-sandboxed Python 3 judge & test suites
└── _BugOut/
    ├── Materials/                   # URP obsidian, glass & neon emission materials
    ├── Models/                      # 26 custom Blender FBX environment & prop models
    ├── Resources/UI/                # BugOutTheme.tss, BugOutTerminal.uss, RobotoMono fonts
    ├── Scenes/                      # Level1_Lobby, Level2_Office, Level3_Core
    ├── Scripts/
    │   ├── Core/                    # GameStateManager, BugOutTaskData, BugOutRuntimeBootstrap
    │   ├── Interaction/             # PlayerInteractor, CodingTerminalInteractable, IntelPickup
    │   ├── Judge/                   # BugOutJudgeManager (async Python subprocess IPC)
    │   ├── Player/                  # BugOutFirstPersonWalker (New Input System)
    │   ├── UI/                      # TerminalUIController, IntelOverlayUI, BugOutUIToolkitHelper
    │   └── World/                   # CameraSweepPreview
    └── Textures/                    # Coworker badges, decals, reference layouts
```

---

## Roadmap

- [x] **Milestone 1:** 3D level construction, 1st-person stealth controller, UI Toolkit coding terminal & intel overlays
- [x] **Milestone 2:** Sandboxed Python 3 subprocess judge, all 5 coding tasks, exploit locks & live Victor Vance duel
- [ ] **Milestone 3:** Dynamic elevator/blast doors & seamless elevator cab transitions between levels
- [ ] **Milestone 4:** Security camera vision cones, 3-pip alert system & Arthur Pendelton NavMesh patrol
- [ ] **Milestone 5:** Level 2 Frankie decoy door routing, Level 3A glass lockdown flip & Level 3B laser drop / dual endings
- [ ] **Milestone 6–7:** NPC rigs & dialogue, audio pass, main menu & final polish
