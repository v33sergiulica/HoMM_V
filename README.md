# Heroes of Might & Magic 3D - Tactical RPG & Strategy Engine

[![Unity Version](https://img.shields.io/badge/Unity-6000.1.11f1%20(Unity%206%20URP)-blue.svg)](https://unity.com/)
[![Language](https://img.shields.io/badge/Language-C%23-green.svg)](https://learn.microsoft.com/en-us/dotnet/csharp/)
[![Architecture](https://img.shields.io/badge/Architecture-Data--Driven%20%7C%20Event--Driven-purple.svg)]()
[![Playable Demo](https://img.shields.io/badge/Playable%20Demo-v1.1.0%20Release-brightgreen.svg)](https://github.com/v33sergiulica/HoMM_V/releases)

A 3D Tactical Turn-Based Strategy & RPG Engine built in **Unity 6 (URP, C#)** inspired by *Heroes of Might and Magic V: Tribes of the East*.

The project implements a complete multi-mode strategy loop across **7 playable factions**, **157 creatures (Tiers 1-8 with dual alternate upgrades)**, **47 spells across 4 magic schools**, **146 creature abilities**, a **chunked Zone-Graph Random Map Generator**, an **asynchronous Minimax + Neural-Net AI engine**, a **JSON-driven Challenges mode**, and a **custom TCP socket multiplayer layer**.

> **Playable Prototype**: Download the latest build from the [GitHub Releases Page](https://github.com/v33sergiulica/HoMM_V/releases).

---

## Screenshots

| Main Menu & 3D Citadel Diorama | Scalable World Map & Fog of War |
| :---: | :---: |
| ![Main Menu](Docs/screenshots/main_menu.png) | ![World Map](Docs/screenshots/world_map.png) |
| *Weathered parchment menu over a live 3D Inferno citadel diorama* | *Zone-Graph RMG, 3x3 faction castles, minimap & road network* |

| Tactical Grid Combat & Directional Cursors | Town 5x6 Building Tree & Recruitment |
| :---: | :---: |
| ![Tactical Combat](Docs/screenshots/tactical_combat.png) | ![Town Screen](Docs/screenshots/town_screen.png) |
| *ATB timeline, outlined hover previews, 8-way sword cursors & spells* | *HoMM V 5x6 parchment tech tree & dual-upgrade troop recruitment* |

| JSON-Driven Challenges Draft | Interactive 3D Bestiary |
| :---: | :---: |
| ![Challenges Mode](Docs/screenshots/challenges_draft.png) | ![3D Bestiary](Docs/screenshots/bestiary.png) |
| *Budget drafting for troops, spells, artifacts & perks with best-cost records* | *On-demand 3D turntable showcasing all 157 creatures across all factions* |

---

## Table of Contents
- [Game Modes](#game-modes)
- [Core Systems & Algorithmic Highlights](#core-systems--algorithmic-highlights)
  - [1. AI Decision Engine (Asynchronous Minimax, Playouts & Neural Eval)](#1-ai-decision-engine-asynchronous-minimax-playouts--neural-eval)
  - [2. Time-To-Act (ATB) Combat, Abilities & Tactical UX](#2-time-to-act-atb-combat-abilities--tactical-ux)
  - [3. Magic System (4 Schools, 47 Spells & Creature Casters)](#3-magic-system-4-schools-47-spells--creature-casters)
  - [4. Scalable World Map Engine & Zone-Graph RMG](#4-scalable-world-map-engine--zone-graph-rmg)
  - [5. 7 Playable Factions, Town 5x6 Trees & Recruitment](#5-7-playable-factions-town-5x6-trees--recruitment)
  - [6. Hero RPG Progression, Skill Trees & Artifact Sets](#6-hero-rpg-progression-skill-trees--artifact-sets)
  - [7. JSON-Driven Challenges Mode](#7-json-driven-challenges-mode)
  - [8. 3D Visuals, Animation Driver & Bestiary](#8-3d-visuals-animation-driver--bestiary)
  - [9. Custom TCP Socket Multiplayer Engine](#9-custom-tcp-socket-multiplayer-engine)
  - [10. Save/Load System, Map Blueprints & Audio](#10-saveload-system-map-blueprints--audio)
- [Project Structure & Testing](#project-structure--testing)
- [Tech Stack](#tech-stack)
- [Getting Started & Controls](#getting-started--controls)

---

## Game Modes

- **Adventure / Hotseat Campaign**: Full strategic World Map + Tactical Combat loop across 7 playable factions (`Haven`, `Necropolis`, `Inferno`, `Sylvan`, `Dungeon`, `Academy`, `Fortress`) with selectable map sizes, templates, seeds, and Saved Maps library.
- **Quick Duel Arena**: Jump directly into tactical combat (`DuelLauncher`, `DuelLobbyUI`, `QuickDuelCatalog`) with pre-built or custom army matchups.
- **Challenges Mode**: No-code JSON-driven tactical puzzles (`Assets/StreamingAssets/Challenges/*.json`) where players draft armies, spells, artifacts, and perks within a currency budget against neutral boss armies that have no hero, tracking completion and lowest currency spent.
- **Online Duels (LAN/WAN)**: Two players connect over a custom TCP Host/Client link, set up their armies in a shared lobby with chat, and fight a synchronized battle.
- **Online Adventure (experimental)**: Shared World Map with synchronized hero movement. Still in progress: fights against neutral monsters can get stuck online.

---

## Core Systems & Algorithmic Highlights

### 1. AI Decision Engine (Asynchronous Minimax, Playouts & Neural Eval)
- **Iterative Deepening Minimax with Alpha-Beta Pruning** ([`MinimaxSearchEngine.cs`](Assets/Scripts/AI/MinimaxSearchEngine.cs), `MinimaxSearchEngine.Abilities.cs`, `MinimaxSearchEngine.Playouts.cs`):
  - Explores move-and-attack, ranged shots, kiting/positioning, spellcasting, creature abilities, and defend actions within a configurable thinking budget.
- **Neural Evaluation & Playouts** ([`BattleNet.cs`](Assets/Scripts/AI/BattleNet.cs), [`BattleNet.Weights.cs`](Assets/Scripts/AI/BattleNet.Weights.cs), [`CreatureWorth.cs`](Assets/Scripts/AI/CreatureWorth.cs)):
  - Combines handcrafted tactical heuristics (shooter pinning, danger zones, retaliation trade analysis) with lightweight neural board evaluation.
- **Multithreaded Non-Blocking Simulation** ([`VirtualBattleState.cs`](Assets/Scripts/AI/VirtualBattleState.cs) + partials for Abilities, Casting, Light/Dark Magic, Spells, and Summoning):
  - Runs off the Unity main thread via `Task.Run` over pure-C# state snapshots so camera movement and UI stay responsive at 60 FPS.
  - Supports **Player 1 Auto-Combat** toggleable mid-battle.

### 2. Time-To-Act (ATB) Combat, Abilities & Tactical UX
- **Continuous ATB Timeline** ([`TurnManager.cs`](Assets/Scripts/Turns/TurnManager.cs), [`ITimelineParticipant.cs`](Assets/Scripts/Turns/ITimelineParticipant.cs)):
  - Advances stacks continuously by initiative ($\Delta t = \frac{100 - \text{ATB}}{\text{Initiative}}$) with deterministic forward simulation (`PredictFutureTimeline`) powering the HUD turn-order strip.
  - Supports **Wait** (ATB to 50), **Defend** (+5 Defense), **Morale** (extra turn / turn delay), **Luck** (double/half damage), deterministic RNG ([`BattleRng.cs`](Assets/Scripts/Combat/Sync/BattleRng.cs)), and sync checksums ([`BattleChecksum.cs`](Assets/Scripts/Turns/BattleChecksum.cs)).
- **Tactical Grid & 2x2 Large Units** ([`GridManager.cs`](Assets/Scripts/Grid/GridManager.cs), [`BattleArenaEnvironment.cs`](Assets/Scripts/Grid/BattleArenaEnvironment.cs)):
  - BFS flood-fill movement, unobstructed flying traversal, 2x2 multi-tile collision footprints, and non-linear piecewise Attack vs. Defense damage scaling.
- **Modular Creature Abilities & Combat Rules** (`Assets/Scripts/Creatures/CombatRules.*.cs`, `Assets/Scripts/Creatures/Abilities/`):
  - **146 ability assets** and modular `CreatureAbility` subclasses including `FlyingAbility`, `LargeCreatureAbility`, `NoRangePenaltyAbility`, `CasterAbility`, `DeathStareAbility` (-1 enemy morale aura while alive), `UndeadAbility` (neutral 0 morale lock + Mind immunity), `ImmuneToMagicAbility` (hostile & friendly spell immunity + AoE immunity), `UnlimitedRetaliationAbility` (respecting `INoEnemyRetaliationAbility`), and `FearAttackAbility` (100% at Tier 8: cancels retaliation, resets ATB to 0, forces target to flee toward arena edge).
- **HoMM V Combat Hover Feedback & Procedural Cursors** ([`BattleCursorManager.cs`](Assets/Scripts/Interaction/BattleCursorManager.cs), [`BattleInteractionManager.cs`](Assets/Scripts/Interaction/BattleInteractionManager.cs), [`BattleUIManager.cs`](Assets/Scripts/UI/BattleUIManager.cs)):
  - Boxless bold outlined floating hover text (`Kills` & `Retaliation`) plus live min-max damage previews in the bottom combat log bar.
  - Procedurally generated 32x32 RGBA32 cursors with angular hysteresis: **8-way directional melee swords**, classic diagonal **archery arrow**, and **movement marker**.
  - Interactive `BattleCommandWheel`, scrollable right-click Creature Info sheet, and Right-Click/Escape spell cancel.

### 3. Magic System (4 Schools, 47 Spells & Creature Casters)
- **Canonical Spell Registry** ([`SpellCatalog.cs`](Assets/Scripts/Spells/SpellCatalog.cs)):
  - **47 spell assets** across **Destructive** (`DamageSpell`, `FireballSpell`, `IceBoltSpell`), **Light** (`LightSpell`, `HasteSpell`), **Dark** (`DarkSpell`, `SlowSpell`), and **Summoning** (`SummoningSpell`, `ConjuredCreatures`) with `SpellBurstVfx`.
- **Free-Placement AoE & Friendly Fire**:
  - Area-of-effect spells (such as `Fireball`) can target any tile on the grid, damaging all overlapping allies and enemies (deduplicating 2x2 Large stacks) while respecting `ImmuneToMagic`.
- **Hero & Creature Casting**:
  - Heroes learn spells via **5-level Mage Guilds** and **World Spell Shrines**, scaling power with per-school mastery (`Basic`, `Advanced`, `Expert`).
  - Caster creatures support configurable `CreatureData.InnateSpells` plus thematic faction fallbacks and mana pools.

### 4. Scalable World Map Engine & Zone-Graph RMG
- **Chunked Rendering & Data-Only Grid** ([`WorldGridManager.cs`](Assets/Scripts/World/WorldGridManager.cs), [`WorldTerrainChunk.cs`](Assets/Scripts/World/WorldTerrainChunk.cs), [`WorldEntityRegistry.cs`](Assets/Scripts/World/WorldEntityRegistry.cs)):
  - Divides large maps into **16x16 terrain chunks** with lazy world-space ground textures, combined multi-submesh static obstacles per chunk, pooled path previews ([`WorldPathPreviewVisual.cs`](Assets/Scripts/World/WorldPathPreviewVisual.cs)), and 8-way admissible A* pathfinding with strict no-corner-cutting and stop-in-front interaction.
- **HoMM V Land-Only Zone-Graph RMG** ([`WorldZoneGraphGenerator.cs`](Assets/Scripts/World/WorldZoneGraphGenerator.cs)):
  - **Unlocked Map Sizes**: Tiny (`72x72`), Small (`96x96`), Medium (`136x136`), Large (`176x176`) (with XL/H/I roadmap tiers).
  - **Templates**: `Bordered Lands` (organic mountain/forest borders with 1-tile guarded chokepoint passes) and `Free Roam` (open passes).
  - **Symmetric Opposite-Corner Homelands**: Guaranteed Sawmill (Wood), Ore Pit (Ore), Gems Mine, and Gold Mine inside every player's homeland, organic A* road networks, per-zone biome ground tinting, and **Atomic Guarded Clusters** (zero random wandering monsters; every guard protects a carved alcove or pass).
- **Adventure Landmarks, Fog of War & Minimap**:
  - Unified [`WorldAdventureLandmark.cs`](Assets/Scripts/World/WorldAdventureLandmark.cs) (Campfire, Mercenary Camp, Marletto Tower, Star Axis, Garden of Revelation, Learning Stone, Stables), plus Mines, Spell Shrines, Dwellings, Treasure Chests, and Artifact Pickables.
  - Dual-player **Fog of War** ([`WorldFogOfWarManager.cs`](Assets/Scripts/World/WorldFogOfWarManager.cs)) and interactive [`WorldMinimapUI.cs`](Assets/Scripts/UI/WorldMinimapUI.cs).

### 5. 7 Playable Factions, Town 5x6 Trees & Recruitment
- **Complete 7-Faction Roster** ([`TownBuildingDatabase.cs`](Assets/Scripts/Towns/TownBuildingDatabase.cs)):
  - Authentic **5-column x 6-row parchment building trees** ([`TownBuildingTreeUI.cs`](Assets/Scripts/Towns/UI/TownBuildingTreeUI.cs)) for **Haven, Necropolis, Inferno, Sylvan, Dungeon, Academy, and Fortress** with Town Level gates, vertical prerequisite arrows, single-square in-place upgradable **Mage Guild (L1-L5)**, and in-place upgradable **Dwellings (T1-T7)**.
- **Dual-Upgrade Recruitment & 3x3 World Castles** ([`TownRecruitmentUI.cs`](Assets/Scripts/Towns/UI/TownRecruitmentUI.cs), [`WorldPropVisuals.Towns.cs`](Assets/Scripts/World/WorldPropVisuals.Towns.cs)):
  - Recruit Base, Upgrade B, and Upgrade C variants from weekly dwelling reserves with full garrison transfer and 3x3 procedural 3D World Map castles for all 7 factions.

### 6. Hero RPG Progression, Skill Trees & Artifact Sets
- **Skill & Perk DAG** ([`AdventureSkillTree.cs`](Assets/Scripts/Heroes/AdventureSkillTree.cs), [`HeroPerkDatabase.cs`](Assets/Scripts/Heroes/HeroPerkDatabase.cs), [`HeroBattleModifiers.cs`](Assets/Scripts/Heroes/HeroBattleModifiers.cs)):
  - Primary skills (Offense, Leadership, Logistics, Luck, Armorer, Light/Dark/Destructive Magic) across Basic, Advanced, and Expert ranks with multi-tier perks (`Retribution`, `Vanguard Valor`, `Fervent Strike`, `Rallying Defense`, `Fear`, `Frenzy`, `Archery`, `Sharpshooter`, `Tactics`, etc.).
- **10-Slot Equipment & Artifact Sets** ([`ArtifactCatalog.cs`](Assets/Scripts/Artifacts/ArtifactCatalog.cs), [`ArtifactSetData.cs`](Assets/Scripts/Artifacts/ArtifactSetData.cs), [`HeroEquipmentUI.cs`](Assets/Scripts/UI/HeroEquipmentUI.cs)):
  - Full paperdoll equipment slots with partial/complete set bonuses (e.g., *Lionheart Pride Set*).

### 7. JSON-Driven Challenges Mode
- **No-Code Challenge Definitions** ([`ChallengeDefinition.cs`](Assets/Scripts/Challenges/ChallengeDefinition.cs), [`ChallengeCatalogLoader.cs`](Assets/Scripts/Challenges/ChallengeCatalogLoader.cs)):
  - Automatically loads all `*.json` files from `Assets/StreamingAssets/Challenges/` (including starter [`strigoi_challenge.json`](Assets/StreamingAssets/Challenges/strigoi_challenge.json)), resolving creature, spell, artifact, and perk IDs case-insensitively.
- **Drafting, Perk-to-Skill Rule & Persistence** ([`ChallengesUI.cs`](Assets/Scripts/UI/ChallengesUI.cs), [`ChallengeProgressStore.cs`](Assets/Scripts/Challenges/ChallengeProgressStore.cs)):
  - Draft troops, spells, artifacts, and perks within a challenge budget against pure neutral monster stacks (no enemy hero).
  - Buying a perk automatically grants `+1` rank to its parent primary skill (capped at Expert) and cleanly refunds on deselect.
  - Persists completion badges and lowest currency spent per challenge in `Application.persistentDataPath/challenge_progress.json`.

### 8. 3D Visuals, Animation Driver & Bestiary
- **100% 3D Coverage Across All 157 Creatures**:
  - Custom prefab priority -> `ProceduralCreatureVisualBuilder` partials (Haven, Necropolis, Inferno, Sylvan, Dungeon, Academy, Fortress, Neutrals, Summoning) -> styled fallback.
  - [`UnitAnimationDriver.cs`](Assets/Scripts/Creatures/UnitAnimationDriver.cs) drives rigged Humanoid `Animator` controllers (`IsMoving`, `Attack`, `Cast`, `Hit`, `Die`) with automatic fallback to procedural `TroopAnimator` / classic lunge animations for unrigged units.
  - Editor tool **`Tools/HoMM/Setup Strigoi Animator`** ([`StrigoiAnimatorSetup.cs`](Assets/Editor/StrigoiAnimatorSetup.cs)) automates Mixamo Humanoid retargeting and `AnimatorController` generation.
- **3D Bestiary & Portrait Studio** ([`BestiaryUI.cs`](Assets/Scripts/UI/BestiaryUI.cs), [`RuntimePortraitStudio.cs`](Assets/Scripts/UI/RuntimePortraitStudio.cs), [`MainMenuDiorama.cs`](Assets/Scripts/UI/MainMenuDiorama.cs)):
  - Zero-lag on-demand off-screen 3D turntable for inspecting every creature (Base / Upgrade B / Upgrade C) with orbit, zoom, auto-spin, and model-source badges.
  - Unified HoMM V parchment & dark-iron UI theme ([`MedievalUITheme.cs`](Assets/Scripts/UI/MedievalUITheme.cs)) with custom PNG override hooks.

### 9. Custom TCP Socket Multiplayer Engine
- **Dedicated Client/Server TCP Layer** ([`GameNetManager.cs`](Assets/Scripts/Network/GameNetManager.cs), [`NetPacketFramer.cs`](Assets/Scripts/Network/Framing/NetPacketFramer.cs), [`SceneHandshakeStateMachine.cs`](Assets/Scripts/Network/Sync/SceneHandshakeStateMachine.cs), [`HeroMoveCodec.cs`](Assets/Scripts/Network/Sync/HeroMoveCodec.cs)):
  - Raw `System.Net.Sockets` (`TcpListener` / `TcpClient`) with length-prefixed packet framing, background reader thread, main-thread `ConcurrentQueue` dispatch, scene handshakes, combat action sync, and [`MultiplayerChatUI.cs`](Assets/Scripts/UI/MultiplayerChatUI.cs).

### 10. Save/Load System, Map Blueprints & Audio
- **State Persistence** ([`SaveSystem.cs`](Assets/Scripts/World/SaveSystem.cs), [`WorldMapBlueprint.cs`](Assets/Scripts/World/WorldMapBlueprint.cs), [`SavedMapLibrary.cs`](Assets/Scripts/World/SavedMapLibrary.cs)):
  - Full JSON game saves with RLE/base64 terrain, zone, and Fog of War compression, fast Battle-return state restoration, and a Saved Maps library (`Save / Play / Delete`).
- **Audio & Camera** ([`AudioManager.cs`](Assets/Scripts/Audio/AudioManager.cs), [`BattleCameraController.cs`](Assets/Scripts/Camera/BattleCameraController.cs), [`WorldCameraController.cs`](Assets/Scripts/World/WorldCameraController.cs)):
  - Crossfading BGM for World Map, Combat, and dedicated **Challenge Combat** (`Assets/Resources/Audio/Music/ChallengeCombat.mp3`), spatial SFX, and over-the-shoulder cinematic strike cameras.

---

## Project Structure & Testing

```text
Assets/
  Editor/                   # Batch creature importer & Mixamo Humanoid Animator setup tool
  Resources/
    Abilities/              # 146 CreatureAbility ScriptableObject assets
    Audio/                  # Music (World, Combat, ChallengeCombat, Win/Lose) & SFX
    Creatures/              # 157 CreatureData assets across 7 factions, Neutrals & Challenges
    Spells/                 # 47 Spell assets across Destructive, Light, Dark & Summoning
  Scenes/
    MainMenuScene.unity     # Main Menu, 3D Diorama, New Game, Load, Quick Duel, Challenges, Bestiary
    WorldMapScene.unity     # Chunked Adventure World Map, Towns, Fog of War & Minimap
    SampleScene.unity       # Tactical Grid Combat Arena & Deployment
  Scripts/
    AI/                     # Minimax, Playouts, Neural Eval (BattleNet) & VirtualBattleState
    Artifacts/              # 10-slot artifacts & set bonus catalog
    Audio/                  # Crossfading BGM & SFX manager
    Camera/                 # Orbit & cinematic strike combat camera
    Challenges/             # JSON challenge loader, draft state & progress store
    Combat/                 # Action state machine & deterministic RNG
    Creatures/              # CreatureData, CreatureStack, CombatRules, Abilities, Visuals & AnimatorDriver
    Grid/                   # Tactical grid, tiles & battle arena environment
    Heroes/                 # Sideline Hero, Skill/Perk DAG & battle modifiers
    Interaction/            # Combat interaction, spell targeting & procedural cursors
    Network/                # Custom TCP networking, packet framing & scene handshakes
    Spells/                 # Spell base, schools, catalog & burst VFX
    Towns/                  # 7-faction 5x6 building trees, recruitment & 3D WorldTown
    Turns/                  # ATB TurnManager, BattleSetupManager & checksums
    UI/                     # Parchment/Dark-Iron UI, Bestiary, Challenges, Command Wheel & HUD
    World/                  # Zone-Graph RMG, terrain chunks, Fog of War, landmarks & SaveSystem
  StreamingAssets/
    Challenges/             # No-code JSON challenge definitions (e.g. strigoi_challenge.json)
  Tests/                    # EditMode unit tests (CombatSync, NetPacketFramer, SaveSerialization,
                            # TurnEconomyRules, WorldBattleSync, WorldZoneGraph)
```

---

## Tech Stack
- **Engine**: Unity 6 (`6000.1.11f1`, Universal Render Pipeline)
- **Language**: C# (.NET Standard 2.1)
- **Input**: Unity New Input System (`UnityEngine.InputSystem`)
- **UI**: Unity uGUI & TextMeshPro (programmatic medieval parchment/iron theme)
- **Networking**: Native C# TCP Sockets (`System.Net.Sockets`)
- **Serialization**: JSON (`JsonUtility`) with custom RLE/base64 map & fog codecs

---

## Getting Started & Controls

### Prerequisites & Running
1. Install **Unity 6 (`6000.1.11f1`)** via Unity Hub.
2. Clone the repository and open the folder in Unity Hub:
   ```bash
   git clone https://github.com/v33sergiulica/HoMM_V.git
   ```
3. Open **`Assets/Scenes/MainMenuScene.unity`** and press **Play** to access Campaign/Hotseat, Online Multiplayer, Quick Duel Arena, Challenges, Load Game, and the 3D Bestiary.

### Controls
- **World Map**:
  - `Left Click`: Move hero along 8-way A* path / interact with towns, mines, landmarks, shrines, and monsters.
  - `Right Click`: Inspect monster stack card or world object details.
  - `Hold Right Click + Drag`: Rotate camera; `Mouse to Screen Edge`: Pan camera; `Mouse Scroll`: Zoom in/out.
  - `Space` / `F`: Center the camera on the hero; `C`: Continue the hero's journey.
  - `E`: End turn; `H`: Hero; `B`: Hero skills; `T`: Next town; `K`: Kingdom report.
  - `F5` / `F9`: Quick save / quick load; `Escape`: In-game menu (Save / Load / Save Map / Settings).
- **Tactical Combat**:
  - `Left Click`: Move unit / directional melee attack / ranged shot / cast selected spell.
  - `Right Click`: Cancel active spell targeting, or inspect a unit's full stat sheet and scrollable abilities.
  - `Hold Right Click + Drag`: Orbit 3D combat camera; `WASD` / `Arrow Keys`: Pan camera; `Mouse Scroll`: Zoom in/out.
  - `Shift` (held while hovering enemy with a shooter): Force melee attack preview/execution.
  - `Command Wheel` (on screen): Wait, Defend, Spellbook and the other battle commands.
  - `R` (while placing a wall spell): Rotate the wall; `Escape`: Cancel spell or close panel.
