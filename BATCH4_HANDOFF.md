# Batch 4 handoff

Branch `feat/abilities-batch-4`. Not pushed, not merged. The user's own `.gitignore` change stays uncommitted.

## Done
- **Part 1** (`497f3db`): Magic Attack goes through its target; a treant that holds an enemy cannot be pushed. Tested: about 686,000 simulated actions against the real code, 0 mismatches.
- **Part 2, real combat and player input** (WIP commit): compiles with Unity's compiler, 0 errors and 0 warnings. **Never tested or run in Play mode.**
  - Rules: `CombatRules.Activated.cs`, `CombatRules.cs`, `CreatureData.cs`
  - Execution: `CreatureStack.Abilities.cs`, `CreatureStack.cs`, `Hero.cs`, `TurnManager.cs` (clouds, `Flee`), `GridManager.cs`, `Tile.cs`
  - Input: `BattleInteractionManager.Abilities.cs`, `BattleInteractionManager.cs`, `BattleCursorManager.cs`, `GameNetManager.cs` (`UseAbility`, `Flee`)
  - Also: `BattleAIManager.cs` (ignores diving stacks, sees only visible ones as blocking), `BattleUIManager.cs` (ability descriptions, targeting hint)
- Skipped: Order of the Chief (no creature has it).

## Not reachable yet
No button calls `BattleInteractionManager.StartAbility()` or `Flee()`, and nothing sets `BattleUIManager.IsAbilityButtonHovered`. The AI never uses abilities. So players cannot use any ability until the wheel (step 5) exists.

## Known bug
`FireGround.GetDamage` (`CombatRules.cs`) indexes with the off-board position of a diving stack, so a griffin that takes off while ground fire burns will throw. Fix: return 0 if `origin.x < 0`.

## Remaining, in order
1. Fix the bug above.
2. **AI simulation.** Drafts, never compiled: `Docs/Batch4Drafts/*.cs.txt`. Move them to `Assets/Scripts/AI/` as `.cs` (with `.meta`), then delete the drafts folder. They still need:
   - `VirtualStackState`: `ability`, `abilityUses`, `dashTurns`/`dashBonus`, `invisibleTurns`, `isDiving`, `diveOrigin`, `diveTile`, `isUnseen`, `IsOffBoard`, `IsHiddenFrom(player)`, `berserkShift` and its turns, `fortuneLuck`/`fortuneTurns`, `channelBonus`, `isForestRaging`, `stolenAmmo`, `knowledge` (heroes); methods `Dispel`, `StartDash`, `StartForestRage`, `ChangeFortune`, `GoBerserk`. Every mutable field goes in `CopyMutableFrom`, now also `abilities`, `luck`, `luckDamageMultiplier`, `initiativeBeforeEffects`. Turn counters go in `BeginTurn`/`TickEffects`, dash in `RefreshInitiative`.
   - `VirtualBattleState`: make it `partial`; add `clouds` (`Clone`, `CopyFrom`, advance, damage in `EndAction` and the threat map, shot share in shots); `GetMoraleValue`; split `FindBestBlasts` into `ClearBlasts`/`AddToBlasts`/`PickBlasts`; `SimulateMeleeAttack` gets a retaliation factor (0 = none, 3 = Leap); no helpers in attacks on friends; resolve dives and pass unseen stacks inside `AdvanceToNextTurn`; skip off-board stacks in `RefreshOccupants`, the threat map, side hits, Bear Roar and distance maps; invisible stacks do not block shooters, are not retaliated against, and are revealed by attacks and damaging spells; use `AdjustPower` and `GetPendingDiveValue` in `Evaluate`.
   - `MinimaxSearchEngine`: make it `partial`; `MinimaxActionType.UseAbility`; rename `isDamageSpell` to `dealsDamage`; call `AddAbilityCandidates` after the spells; hidden-target filters; apply, root bonus, log and threat for leap tiles.
   - `BattleAIManager`: snapshot of the new fields (hidden enemies placed off the board so the AI does not cheat), cases in `AddActiveEffects`, `UseAbility` execution with a Defend fallback, hidden stacks filtered from the fallback AI, `CombatRules.GetExpectedLuckMultiplier` instead of the private copy.
3. **Tests**: real-vs-AI parity, `aibench` against Batch 3 (`669e46a`) including Batch 4 armies, pruning errors, depth 3-4 Mono timings, memory per node.
4. Play-mode check of the abilities.
5. **Part 3, radial command wheel** (not started): Defend centre, Wait top, Spells/Ability top-left, Flee bottom-left with confirmation, Auto-Combat top-right, Settings bottom-right (no battle settings panel exists yet). Includes the picker for stacks with both spells and an ability, disabled state for diving stacks, tooltips, procedural icons. Check what a fleeing hero's surviving army should be in `ReturnToWorldMap`.
6. Final compile, clean commits, and the report with skipped abilities and the "Rules I had to interpret" list.
