# ⚔️ Heroes of Might & Magic 3D - Tactical RPG & Strategy Engine

[![Unity Version](https://img.shields.io/badge/Unity-2022.3%2B-blue.svg)](https://unity.com/)
[![Language](https://img.shields.io/badge/Language-C%23-green.svg)](https://learn.microsoft.com/en-us/dotnet/csharp/)
[![Architecture](https://img.shields.io/badge/Architecture-Data--Driven%20%7C%20Event--Driven-purple.svg)]()
[![Playable Demo](https://img.shields.io/badge/Playable%20Demo-v1.0.0%20Release-brightgreen.svg)](https://github.com/v33sergiulica/HoMM_V/releases)

A feature-rich 3D Tactical Turn-Based Strategy & RPG Engine built in **Unity (C#)** inspired by the mechanics of *Heroes of Might and Magic V: Tribes of the East*.

The project implements a complete dual-layer gameplay loop:
1. **Strategic World Map Exploration & Kingdom Economy Layer**: Procedural multi-biome generation, A* pathfinding with terrain-cost weights and monster avoidance heuristics, conquerable resource mines, town construction trees, dwelling recruitments, Fog of War, and hero RPG progression.
2. **Tactical Grid-Based Combat Layer**: Non-linear Time-To-Act (ATB) continuous timeline initiative queue, multi-depth Iterative Deepening Minimax AI with Alpha-Beta pruning running asynchronously on background worker threads, 2x2 multi-tile unit collision footprints, directional melee angling, tactical spellcasting, and dynamic cinematic strike cameras.
3. **Multiplayer Networking Engine**: Custom thread-safe TCP socket client/server networking layer supporting Host/Client LAN/WAN play, Hotseat mode, state synchronization, length-prefixed packet streams, and in-game real-time chat.

> 📦 **Playable Prototype**: Download the latest build from the [GitHub Releases Page](https://github.com/v33sergiulica/HoMM_V/releases).

---

## 📑 Table of Contents
- [Core Systems & Algorithmic Highlights](#-core-systems--algorithmic-highlights)
  - [1. AI Decision Engine (Asynchronous Minimax & Heuristics)](#1-ai-decision-engine-asynchronous-minimax--heuristics)
  - [2. Time-To-Act (TTA / ATB) Combat Initiative System](#2-time-to-act-tta--atb-combat-initiative-system)
  - [3. Tactical Combat Grid & Spatial Pathfinding](#3-tactical-combat-grid--spatial-pathfinding)
  - [4. Procedural Adventure Map Generator & Biomes](#4-procedural-adventure-map-generator--biomes)
  - [5. Hero RPG Progression, Directed Acyclic Graph (DAG) Skill Trees & Artifact Sets](#5-hero-rpg-progression-directed-acyclic-graph-dag-skill-trees--artifact-sets)
  - [6. Town Management, Construction DAG & Recruitment Economy](#6-town-management-construction-dag--recruitment-economy)
  - [7. Fog of War & Line-of-Sight Revelation](#7-fog-of-war--line-of-sight-revelation)
  - [8. Custom TCP Socket Multiplayer Engine](#8-custom-tcp-socket-multiplayer-engine)
  - [9. Complete State Serialization & Save/Load System](#9-complete-state-serialization--saveload-system)
  - [10. Dynamic Camera & Audio Engine](#10-dynamic-camera--audio-engine)
- [Software Architecture & Design Patterns](#-software-architecture--design-patterns)
- [Tech Stack](#-tech-stack)
- [Getting Started](#-getting-started)

---

## 🌟 Core Systems & Algorithmic Highlights

### 1. AI Decision Engine (Asynchronous Minimax & Heuristics)
- **Iterative Deepening Minimax with Alpha-Beta Pruning** ([`MinimaxSearchEngine.cs`](Assets/Scripts/AI/MinimaxSearchEngine.cs)):
  - Explores move-and-attack, ranged attack, kiting/positioning, and defend actions up to 6 plies deep within a configurable time budget.
  - Alpha-Beta branch cutoff significantly minimizes state space exploration.
- **Multithreaded Non-Blocking Execution**:
  - Evaluates simulations off the Unity main thread via `System.Threading.Tasks.Task.Run` using pure C# state representations ([`VirtualBattleState.cs`](Assets/Scripts/AI/VirtualBattleState.cs) & [`VirtualStackState.cs`](Assets/Scripts/AI/VirtualBattleState.cs)).
  - Eliminates main-thread hitches, keeping camera rotation and UI interactions silky smooth at 60 FPS while the AI calculates decisions.
- **Heuristic Scoring Functions**:
  - **Dynamic Power Ratio Normalization**: Army power ratios calculated using balanced design formulas factoring creature tier, stats, abilities, and count.
  - **Shooter Neutralization & Danger Zone Penalties**: Heuristic reward bonuses for pinning enemy ranged stacks in melee; positional threat penalties for lingering in enemy line-of-fire.
  - **Retaliation & Casualty Evaluation**: Accurate pre-calculation of mutual counterattack casualties to avoid suicidal trades.

### 2. Time-To-Act (TTA / ATB) Combat Initiative System
- **Continuous ATB Tick Algorithm** ([`TurnManager.cs`](Assets/Scripts/Turns/TurnManager.cs)):
  - Eliminates rigid alternating team rounds. Each stack advances on a continuous timeline where tick time to next turn is $\Delta t = \frac{100 - \text{ATB}}{\text{Initiative}}$.
  - The participant with the smallest required ticks reaches 100 ATB, advancing all participants proportionally.
- **Deterministic Lookahead Simulator** (`PredictFutureTimeline`):
  - Clones current timeline states and executes a forward simulation over $N$ steps to populate the visual dynamic turn order queue on the HUD.
- **Actions & Morale Mechanics**:
  - **Wait**: Postpones stack action to later in the current cycle by resetting ATB to 50 instead of 0.
  - **Defend**: Resets ATB to 0 while granting a +5 Defense stat bonus until the next turn.
  - **Morale Rolls**: High morale stacks roll for extra actions (ATB reset to 50 after standard action); low morale rolls cause turn skipping.
  - **Luck Rolls**: Double damage on positive luck procs; halved damage on negative luck procs.

### 3. Tactical Combat Grid & Spatial Pathfinding
- **Dual Pathfinding Architecture**:
  - **Combat Grid BFS Flood-Fill** ([`GridManager.cs`](Assets/Scripts/Grid/GridManager.cs)): Calculates exact reachable tiles for ground units navigating around obstacles and other stacks in 4 cardinal directions.
  - **Unrestricted Flight Traversal**: Flying units ignore terrain obstacles, computing reachable destinations based on Manhattan distance.
  - **2x2 Multi-Tile Unit Footprints** ([`LargeCreatureAbility.cs`](Assets/Scripts/Creatures/Abilities/LargeCreatureAbility.cs)): Spatial collision logic verifying 4-tile clearance (`(x,y)`, `(x+1,y)`, `(x,y+1)`, `(x+1,y+1)`).
- **Directional Melee Angling** ([`BattleInteractionManager.cs`](Assets/Scripts/Interaction/BattleInteractionManager.cs)):
  - Computes the optimal approach vector from mouse hover coordinates relative to the target's center, directing the attacker to strike from North, South, East, or West.
- **Piecewise Damage Formula**:
  - Authentic non-linear Attack vs. Defense multiplier curve mapping $(D - A)$ differences from $-120$ to $+100$ to prevent stat inflation exploits.

### 4. Procedural Adventure Map Generator & Biomes
- **Seeded Procedural Generation** ([`WorldMapGenerator.cs`](Assets/Scripts/World/WorldMapGenerator.cs)):
  - Generates balanced adventure maps across 3 presets: **Small (18x18)**, **Medium (26x26)**, and **Large (36x36)** with reproducible seed control.
- **Biome Partitioning & Cellular Noise**:
  - Generates Haven Grassland and Necropolis Wasteland biomes partitioned by distance fields.
  - Perlin noise drives procedural water/river contours and natural mountain border placement.
- **Road Network & Structure Placement**:
  - Procedurally carves road networks connecting player starting castles to a central crossroad ring.
  - Places balanced points of interest: Mines (Gold, Sawmill, Ore Pit, Crystal Cavern), Adventure Dwellings, Spell Shrines, Treasure Chests, and Resource Pickables.
  - **Chokepoint Monster Protection**: Spawns neutral monster stacks protecting resource hubs; approaching guarded nodes dynamically initiates combat encounters.

### 5. Hero RPG Progression, Directed Acyclic Graph (DAG) Skill Trees & Artifact Sets
- **Sideline Hero Integration** ([`Hero.cs`](Assets/Scripts/Heroes/Hero.cs)):
  - Heroes command battles from the sidelines, providing dynamic Attack, Defense, Morale, and Luck bonuses to all friendly stacks ([`HeroBattleModifiers.cs`](Assets/Scripts/Heroes/HeroBattleModifiers.cs)).
  - Direct Hero Strikes and spellcasting with Expert Mastery scaling.
- **Skill & Perk Directed Acyclic Graph (DAG)** ([`HeroPerk.cs`](Assets/Scripts/Heroes/HeroPerk.cs), [`HeroPerkDatabase.cs`](Assets/Scripts/Heroes/HeroPerkDatabase.cs)):
  - Primary skills (Logistics, Leadership, Luck, Offense, Armorer, Light/Dark/Destructive Magic) with Basic, Advanced, and Expert ranks.
  - Multi-tier perks linked through prerequisite graphs supporting `AllOf` and `AnyOf` dependency requirements.
  - Perks alter combat rules: *Retribution* (bonus attack per positive morale), *Vanguard Valor* (+33 ATB on retaliation morale roll), *Fervent Strike* (+3 Attack on good morale), *Rallying Defense* (+6 Defense on defend), and *Fear* (enemy morale reduction).
- **10-Slot Paperdoll Equipment & Artifact Sets** ([`ArtifactData.cs`](Assets/Scripts/Artifacts/ArtifactData.cs), [`ArtifactCatalog.cs`](Assets/Scripts/Artifacts/ArtifactCatalog.cs)):
  - Equipment slots: Head, Neck, Body, Main Hand, Off Hand, Left Ring, Right Ring, Feet, Cape, and Pocket.
  - **Set Bonus Engine** ([`ArtifactSetData.cs`](Assets/Scripts/Artifacts/ArtifactSetData.cs)): Partial and full set completion bonuses (e.g. *Lionheart Pride Set* granting cascading bonuses at 2/3 and 3/3 pieces equipped).

### 6. Town Management, Construction DAG & Recruitment Economy
- **Town Building Construction Tree** ([`TownBuildingDatabase.cs`](Assets/Scripts/Towns/TownBuildingDatabase.cs)):
  - Faction-specific building DAGs for Haven and Necropolis across 5 categories:
    - **Economy**: Village Hall $\rightarrow$ Town Hall $\rightarrow$ City Hall $\rightarrow$ Capitol (+500 to +4,000 gold/day).
    - **Fortifications**: Fort $\rightarrow$ Citadel $\rightarrow$ Castle (+50% to +100% creature growth bonuses, arrow towers).
    - **Magic Guild**: Levels 1 through 5, unlocking progressively higher-tier spells for heroes.
    - **Utility**: Tavern (morale & hero recruitment), Blacksmith, Marketplace, Shipyard.
    - **Creature Dwellings**: Tiers 1 through 7 with upgrade paths.
- **Recruitment & Garrison Transfer** ([`TownScreenUI.cs`](Assets/Scripts/Towns/UI/TownScreenUI.cs)):
  - Weekly dwelling population growth with accumulation.
  - Full garrison army management and two-way army slot swapping between town defense and visiting hero armies.

### 7. Fog of War & Line-of-Sight Revelation
- **Dual-Player Line-of-Sight Engine** ([`WorldFogOfWarManager.cs`](Assets/Scripts/World/WorldFogOfWarManager.cs)):
  - Independent exploration tracking for Player 1 and Player 2.
  - 3-tier visibility states: `Unexplored` (shrouded in darkness), `Explored` (terrain visible, dynamic entities hidden), and `Visible` (fully lit in active line-of-sight).
  - Vision sources include Heroes (scaled by Scouting / Logistics skill rank), Friendly Towns, and Controlled Mines.
  - Conceals opponent heroes, wandering monsters, and unclaimed resource piles when outside active visual range.

### 8. Custom TCP Socket Multiplayer Engine
- **Dedicated Client/Server TCP Networking** ([`GameNetManager.cs`](Assets/Scripts/Network/GameNetManager.cs)):
  - Built from the ground up using raw C# `System.Net.Sockets` (`TcpListener` and `TcpClient`).
  - Supports **Host (Server)**, **Client**, and local **Hotseat** modes.
- **Length-Prefixed Framing Protocol**:
  - Handles packet fragmentation and coalescing over TCP streams using a custom binary packet header (`NetPacketType`).
  - Safe background reader thread paired with a thread-safe `ConcurrentQueue<Action>` dispatcher ensuring all state changes execute on Unity's main thread.
- **Full Multiplayer Synchronization**:
  - Synchronizes world map turns, hero path movements, pre-battle army draft configurations, full GameState JSON payloads, combat actions (Move, Melee, Ranged, Spell, Wait, Defend), match results, and live in-game multiplayer chat ([`MultiplayerChatUI.cs`](Assets/Scripts/UI/MultiplayerChatUI.cs)).

### 9. Complete State Serialization & Save/Load System
- **Comprehensive JSON Game State Snapshots** ([`SaveSystem.cs`](Assets/Scripts/World/SaveSystem.cs)):
  - Serializes calendar tracking (Day, Week, Month), active player turn, player resources, hero statistics, inventories, equipped artifacts, unlocked DAG perks, known spells, and secondary skills.
  - Serializes town building trees, dwelling reserves, garrisons, controlled mines, defeated monster coordinates, collected treasure chests, and compressed Fog of War exploration bitstrings.
- **Metadata Indexing & Save Browser**:
  - Instant save metadata scanning for quick browsing, loading, and autosaving/quicksaving directly from the in-game escape menu or main menu.

### 10. Dynamic Camera & Audio Engine
- **Dynamic Orbiting & Cinematic Action Camera** ([`BattleCameraController.cs`](Assets/Scripts/Camera/BattleCameraController.cs)):
  - Keyboard pan (WASD), mouse orbit rotation, and zoom controls with smooth interpolation (`Vector3.Lerp` & `Mathf.LerpAngle`).
  - **Cinematic Strike Mode**: Automatically zooms into an over-the-shoulder action perspective during melee and ranged attack sequences, smoothly restoring to the strategic vantage point after impact.
- **Soundtrack Crossfader & Spatial SFX** ([`AudioManager.cs`](Assets/Scripts/Audio/AudioManager.cs)):
  - Dynamic dual-channel BGM crossfading playlists between World Map exploration and Combat scenes.
  - Dedicated sound effects for melee clashes, ranged arrow releases, magic spells, footsteps, morale/luck procs, and victory/defeat fanfares.

---

## 🛠️ Software Architecture & Design Patterns

The codebase is built adhering to SOLID principles and industry-standard game programming patterns:
- **Data-Driven Architecture**: Separation of static definitions (`CreatureData`, `Spell`, `HeroPerk`, `ArtifactData`) using `ScriptableObject` templates from runtime state instances (`CreatureStack`, `HeroData`, `WorldTown`).
- **Strategy Pattern**: Modular unit abilities (`CasterAbility`, `FlyingAbility`, `LargeCreatureAbility`, `NoRangePenaltyAbility`) implement polymorphic behaviors modifying pathfinding, AI value calculations, and combat rules.
- **Observer Pattern**: Extensive use of C# events (`Action`, `OnTurnChanged`, `OnResourceChanged`) decoupling gameplay state changes from UI views and networking broadcasts.
- **Interface Segregation**: `ITimelineParticipant` abstracts both `CreatureStack` and `Hero` entities under a unified timeline interface for the TTA engine.
- **Thread-Safe Producer-Consumer**: TCP socket background reader feeds incoming network packets into a `ConcurrentQueue<Action>` executed on the Unity main thread lifecycle (`LateUpdate` / `Update`).
- **Object Pooling & Performance Optimizations**: `MaterialPropertyBlock` applied for grid highlights to avoid runtime material instance allocations; pure C# struct/class snapshots for Minimax AI search to eliminate garbage collection pressure.

---

## 💻 Tech Stack
- **Engine**: Unity 2022.3+ (Universal Render Pipeline / Built-in Pipeline compatible)
- **Programming Language**: C# (.NET Standard 2.1)
- **Input System**: Unity New Input System (`UnityEngine.InputSystem`)
- **UI Framework**: Unity TextMeshPro, Canvas UI
- **Networking**: C# Native Sockets (`System.Net.Sockets.TcpClient`, `TcpListener`)
- **Data Serialization**: JSON (`JsonUtility`) with custom schema mappers

---

## 🚀 Getting Started

### Prerequisites
- Unity **2022.3 LTS** or newer.

### Installation & Running
1. Clone the repository:
   ```bash
   git clone https://github.com/v33sergiulica/HoMM_V.git
   ```
2. Open **Unity Hub**, click **Add project from disk**, and select the cloned project folder.
3. Open the project in Unity.
4. Launch from:
   - **`Assets/Scenes/MainMenuScene.unity`** for the full experience (Campaign, Custom Skirmish with map size/seed selector, Hotseat, or LAN/WAN Multiplayer Host/Client).
   - Or start directly in **`Assets/Scenes/WorldMapScene.unity`** / **`Assets/Scenes/BattleScene.unity`**.

### Controls
- **World Map**:
  - `Left Click`: Move Hero along A* path / Interact with towns, mines, resources, shrines, and monsters.
  - `Right Click`: Inspect monster stack threat level / Inspect world interactables.
  - `WASD` / `Arrow Keys`: Pan camera.
  - `Mouse Scroll`: Zoom in / out.
  - `Space`: Skip Day / Advance Turn.
  - `Escape`: Open in-game Menu (Save / Load / Settings).
- **Tactical Combat**:
  - `Left Click`: Move unit / Execute directional melee attack / Shoot ranged target / Cast selected spell.
  - `Right Click`: Inspect unit full stat sheet (Attack, Defense, Health, Initiative, Abilities).
  - `Hold Right Click + Drag`: Orbit 3D combat camera.
  - `W` / `Wait Button`: Delay turn (ATB $\rightarrow$ 50).
  - `D` / `Defend Button`: Fortify position (+5 Defense, ATB $\rightarrow$ 0).
  - `S` / `Spells Button`: Open Hero / Caster Spellbook.

