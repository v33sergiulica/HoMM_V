using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using HommClone.Combat.Sync;
using HommClone.Grid;
using HommClone.Spells;

namespace HommClone.Creatures
{
    /// <summary>
    /// What using an ability would do, for the highlights and tooltips.
    /// </summary>
    public sealed class AbilityPreview
    {
        public bool isValid;
        public string problem = "";       // Why it is not valid
        public string effects = "";       // Tooltip lines besides the damage
        public bool canRetaliate;
        public readonly List<CreatureStack.SideHit> hits = new List<CreatureStack.SideHit>();
        public readonly HashSet<Vector2Int> area = new HashSet<Vector2Int>();
        public readonly HashSet<Vector2Int> destination = new HashSet<Vector2Int>(); // Tiles somebody moves to
    }

    /// <summary>
    /// The activated ability of a stack: charges, targets, previews and execution.
    /// </summary>
    public partial class CreatureStack
    {
        public const string HasteEffect = "Haste";
        public const string SlowEffect = "Slow";
        public const string DashEffect = "Dash";
        public const string InvisibleEffect = "Invisible";
        public const string FortuneEffect = "Wheel of Fortune";
        public const string BerserkEffect = "Berserker Rage";
        public const string ArmourBurnEffect = "Burnt Armour";
        public const string FrostbiteEffect = "Frostbite";

        private int _abilityUsesLeft;
        private bool _isForestRaging;
        private bool _isDiving;
        private Vector2Int _diveOrigin;
        private Vector2Int _diveTile;
        private bool _deniesRetaliation; // Berserker Rage strikes too wildly to be answered
        private bool _isLeaping;
        private bool _wasIntercepted;    // Ran into an invisible enemy, which ended the action it had planned

        public ActivatedAbility Ability => creatureData != null && !IsPhantom ? creatureData.ActivatedAbility : ActivatedAbility.None;
        public int AbilityUsesLeft => _abilityUsesLeft;

        /// <summary>
        /// Name of the ability as the creature's data sheet spells it.
        /// </summary>
        public string AbilityName
        {
            get
            {
                if (Ability == ActivatedAbility.None) return "";
                CreatureAbility source = creatureData.ActivatedAbilitySource;
                return source != null && !string.IsNullOrEmpty(source.AbilityName) ? source.AbilityName : Ability.ToString();
            }
        }

        /// <summary>
        /// In the air between take-off and strike of Battle Dive or Rush Dive: nobody can reach or see it.
        /// </summary>
        public bool IsDiving => _isDiving;
        public Vector2Int DiveOrigin => _diveOrigin;
        public Vector2Int DiveTile => _diveTile;

        public bool IsInvisible => activeEffects.Count > 0 && FindEffect(InvisibleEffect) != null;

        /// <summary>
        /// Whether a player can neither see nor target this stack.
        /// </summary>
        public bool IsHiddenFrom(int player) => _isDiving || (player != playerIndex && IsInvisible);

        /// <summary>
        /// Same, for the player at this screen.
        /// </summary>
        public bool IsHiddenFromViewer => _isDiving || (IsInvisible && IsHiddenFrom(Viewer));

        /// <summary>
        /// Rage of the Forest, which lasts for the rest of the battle.
        /// </summary>
        public bool IsForestRaging => _isForestRaging;

        /// <summary>
        /// Spell Power this stack lends its hero through Channeling.
        /// </summary>
        public int ChannelBonus { get; private set; }

        /// <summary>
        /// Luck given (or taken, if negative) by a Wheel of Fortune that is still in effect.
        /// </summary>
        public int FortuneLuck { get; private set; }

        /// <summary>
        /// Defense turned into Attack by Berserker Rage until the next turn.
        /// </summary>
        public int BerserkShift { get; private set; }

        private void ResetAbilityState()
        {
            _abilityUsesLeft = CombatRules.GetAbilityUses(Ability);
            _isForestRaging = false;
            _isDiving = false;
            _deniesRetaliation = false;
            _isLeaping = false;
            _wasIntercepted = false;
            ChannelBonus = 0;
            FortuneLuck = 0;
            BerserkShift = 0;
        }

        /// <summary>
        /// The strongest Channeling of a player's living stacks. Several do not add up.
        /// </summary>
        public static int GetStrongestChannel(int player)
        {
            int strongest = 0;
            foreach (CreatureStack stack in _allBattleStacks)
            {
                if (stack != null && !stack.IsDead && stack.playerIndex == player) strongest = Mathf.Max(strongest, stack.ChannelBonus);
            }
            return strongest;
        }

        // --- Who can use it, and on whom ---

        private static Turns.TurnManager GetTurnManager() => FindFirstObjectByType<Turns.TurnManager>();

        private Heroes.Hero GetHero(bool isOwn)
        {
            var turnManager = GetTurnManager();
            return turnManager != null ? turnManager.GetParticipatingHero(isOwn ? playerIndex : 3 - playerIndex) : null;
        }

        /// <summary>
        /// Whether the rules allow using the ability this turn and somebody is there to use it on.
        /// </summary>
        public bool CanUseAbility() => IsAbilityReady() && HasAbilityTarget();

        /// <summary>
        /// Why the ability cannot be used at all right now, or null if it can.
        /// </summary>
        public string GetAbilityProblem()
        {
            if (!IsAbilityReady()) return DescribeProblem(null);
            return HasAbilityTarget() ? null : "Nobody to use it on";
        }

        private bool IsAbilityReady()
        {
            if (IsDead || _isDiving || Ability == ActivatedAbility.None) return false;
            return CombatRules.CanUse(new AbilityUser
            {
                ability = Ability,
                usesLeft = _abilityUsesLeft,
                count = count,
                canShoot = CombatRules.IsAimedShot(Ability) && CanShoot(),
                isHeld = IsEntangled,
                touchesEnemy = TouchesEnemy(),
                isInEffect = FindEffect(Ability == ActivatedAbility.Dash ? DashEffect : InvisibleEffect) != null,
                amount = GetAbilityAmount()
            });
        }

        private int GetAbilityAmount()
        {
            Heroes.Hero hero;
            switch (Ability)
            {
                case ActivatedAbility.BerserkerRage:
                    return FindBerserkVictim(out _) != null ? 1 : 0;
                case ActivatedAbility.ManaFeed:
                    hero = GetHero(true);
                    return hero != null ? Mathf.Min(currentMana, hero.MaxMana - hero.CurrentMana) : 0;
                case ActivatedAbility.SiphonMana:
                    hero = GetHero(false);
                    return hero != null ? CombatRules.GetSiphonedMana(count, hero.CurrentMana) : 0;
                case ActivatedAbility.Channeling:
                    hero = GetHero(true);
                    return hero != null ? CombatRules.GetChannelBonus(SpellPower, hero.Knowledge) - GetStrongestChannel(playerIndex) : 0;
                case ActivatedAbility.StealAmmunition:
                    return CombatRules.GetStolenAmmo(count, creatureData.WeeklyGrowth);
                default:
                    return 0;
            }
        }

        private bool HasAbilityTarget()
        {
            switch (CombatRules.GetAbilityTarget(Ability))
            {
                case AbilityTarget.Nothing:
                    bool needsVictims = Ability == ActivatedAbility.DeathWail || Ability == ActivatedAbility.Explosion;
                    return !needsVictims || FindStrikeVictims(GetStrike(gridPosition, 0)).Count > 0;
                case AbilityTarget.Tile:
                    return true;
                default:
                    var reachable = GetReachableWithOwnTile();
                    return _allBattleStacks.Exists(stack => CanTargetWithAbility(stack, reachable));
            }
        }

        public bool CanTargetWithAbility(CreatureStack target) => CanTargetWithAbility(target, GetReachableWithOwnTile());

        private bool CanTargetWithAbility(CreatureStack target, Dictionary<Vector2Int, List<Vector2Int>> reachable)
        {
            if (target == null || target.IsDead || target._isDiving) return false;
            return CombatRules.CanTarget(Ability, new AbilityVictim
            {
                isSelf = target == this,
                isFriendly = target.playerIndex == playerIndex,
                isInvisible = target.IsInvisible,
                isWounded = target.currentHealth < target.MaxHealth,
                hasLosses = target.HasLosses,
                isCursed = target.HasMagicalEffect(isPositive: false),
                isAnchored = target.IsAnchored,
                isAdjacent = IsAdjacentTo(target),
                isInReach = Ability == ActivatedAbility.Leap ? FindLeapTiles(target).Count > 0 : FindPathBeside(target, reachable) != null,
                hasRoom = Ability != ActivatedAbility.TeleportOther || FindTeleportTile(target).HasValue,
                ammo = target.creatureData.IsRanged ? target.currentAmmo : 0,
                spellImmunity = target.SpellImmunity,
                canBeCleansed = CouldCleanse(target),
                traits = target.Traits
            });
        }

        public bool CanTargetTileWithAbility(Vector2Int tile)
        {
            var gridManager = FindFirstObjectByType<GridManager>();
            if (CombatRules.GetAbilityTarget(Ability) != AbilityTarget.Tile || gridManager == null || gridManager.GetTileAt(tile) == null) return false;
            if (Ability == ActivatedAbility.RushDive) return !OccupiesTile(tile); // The line needs a direction
            if (Ability != ActivatedAbility.Stormcaller) return true;
            ThunderClouds clouds = GetTurnManager()?.Clouds;
            return clouds == null || clouds.CanAdd(tile);
        }

        /// <summary>
        /// Whether the ability can be used right now on this target, with `tile` as the chosen or landing tile.
        /// </summary>
        public bool CanUseAbilityOn(CreatureStack target, Vector2Int tile)
        {
            if (!CanUseAbility()) return false;
            switch (CombatRules.GetAbilityTarget(Ability))
            {
                case AbilityTarget.Nothing: return true;
                case AbilityTarget.Tile: return CanTargetTileWithAbility(tile);
                default: return CanTargetWithAbility(target) && (Ability != ActivatedAbility.Leap || FindLeapTiles(target).Contains(tile));
            }
        }

        /// <summary>
        /// Held in place against pushes, pulls and teleports: as an object, by Hold Ground, or as a treant whose roots hold somebody.
        /// </summary>
        public bool IsAnchored => IsObject || (Traits.Has(CreatureTrait.HoldGround) && !_hasMoved) || IsHoldingSomebody;

        private bool TouchesEnemy()
        {
            return _allBattleStacks.Exists(other => other != null && !other.IsDead && other.playerIndex != playerIndex && !other.IsInvisible && !other.IsObject && IsAdjacentTo(other));
        }

        // --- Effects of damaging spells ---

        /// <summary>
        /// Extra physical damage the stack takes after a Deep Freeze, in percent.
        /// </summary>
        public int Frostbite => GetEffectAmount(FrostbiteEffect);

        public void SufferFrostbite(int percent, int casterLevel)
        {
            AddStatusEffect(new ActiveStatusEffect { effectName = FrostbiteEffect, duration = 1, amount = percent, nature = EffectNature.Curse, casterLevel = casterLevel });
            ShowEffect($"Frostbite!\n<size=75%>+{percent}% physical damage</size>", "#88ddff", "suffers from", "Frostbite");
        }

        /// <summary>
        /// Extra effect that the caster's perk adds to a spell which has just hurt this stack.
        /// </summary>
        /// <param name="turns">How long burnt armour stays weak.</param>
        public void SufferSpellRider(SpellRider rider, int turns, int casterLevel)
        {
            switch (rider)
            {
                case SpellRider.Burn:
                    if (Traits.Has(CreatureTrait.Armoured)) break;
                    AddStatusEffect(new ActiveStatusEffect { effectName = ArmourBurnEffect, duration = turns, nature = EffectNature.Curse, casterLevel = casterLevel });
                    ShowEffect("Burnt armour!\n<size=75%>-50% Defense</size>", "#ff7733", "has its", "armour burnt");
                    break;
                case SpellRider.Freeze:
                case SpellRider.Stun:
                    SetATB(CombatRules.GetAtbAfterRider(atb, rider));
                    if (rider == SpellRider.Freeze) ShowEffect("Frozen!", "#88ddff", "is", "frozen");
                    else ShowEffect("Stunned!", "#ffe066", "is", "stunned");
                    break;
            }
        }

        // --- Tiles ---

        private Dictionary<Vector2Int, List<Vector2Int>> GetReachableWithOwnTile()
        {
            var gridManager = FindFirstObjectByType<GridManager>();
            var reachable = gridManager != null
                ? gridManager.GetReachableTiles(gridPosition, Speed, creatureData.IsFlying, IsLarge)
                : new Dictionary<Vector2Int, List<Vector2Int>>();
            reachable[gridPosition] = new List<Vector2Int>();
            return reachable;
        }

        private static int GetWalkLength(List<Vector2Int> path)
        {
            int steps = 0;
            for (int i = 1; i < path.Count; i++) steps += Mathf.Abs(path[i].x - path[i - 1].x) + Mathf.Abs(path[i].y - path[i - 1].y);
            return steps;
        }

        /// <summary>
        /// Shortest walk to a tile next to the target: empty if the stack is there already, null if it is out of reach.
        /// </summary>
        private List<Vector2Int> FindPathBeside(CreatureStack target, Dictionary<Vector2Int, List<Vector2Int>> reachable)
        {
            List<Vector2Int> best = null;
            Vector2Int bestTile = default;
            foreach (var option in reachable)
            {
                if (CombatRules.GetFootprintDistance(option.Key, IsLarge, target.gridPosition, target.IsLarge) > 1) continue;
                if (best != null && !CombatRules.IsBetterTile(GetWalkLength(option.Value), option.Key, GetWalkLength(best), bestTile)) continue;
                best = option.Value;
                bestTile = option.Key;
            }
            return best;
        }

        /// <summary>
        /// Whom Berserker Rage attacks: the enemy with the shortest walk, or a friend if no enemy is within reach.
        /// </summary>
        private CreatureStack FindBerserkVictim(out List<Vector2Int> path)
        {
            path = null;
            var reachable = GetReachableWithOwnTile();
            foreach (bool isFriendly in new[] { false, true })
            {
                CreatureStack best = null;
                foreach (CreatureStack stack in _allBattleStacks)
                {
                    if (stack == null || stack == this || stack.IsDead || stack.IsHiddenFrom(playerIndex) || (stack.playerIndex == playerIndex) != isFriendly) continue;
                    List<Vector2Int> walk = FindPathBeside(stack, reachable);
                    if (walk == null) continue;
                    if (best != null && !CombatRules.IsBetterTile(GetWalkLength(walk), stack.gridPosition, GetWalkLength(path), best.gridPosition)) continue;
                    best = stack;
                    path = walk;
                }
                if (best != null) return best;
            }
            return null;
        }

        /// <summary>
        /// Free tiles next to the target that this stack can leap to.
        /// </summary>
        public List<Vector2Int> FindLeapTiles(CreatureStack target)
        {
            var tiles = new List<Vector2Int>();
            int margin = IsLarge ? 2 : 1;
            int span = target.IsLarge ? 2 : 1;
            for (int x = target.gridPosition.x - margin; x <= target.gridPosition.x + span; x++)
            {
                for (int y = target.gridPosition.y - margin; y <= target.gridPosition.y + span; y++)
                {
                    Vector2Int tile = new Vector2Int(x, y);
                    if (CombatRules.IsInLeapRange(CombatRules.GetLeapDistance(gridPosition, tile), Speed) && IsFree(tile)) tiles.Add(tile);
                }
            }
            return tiles;
        }

        /// <summary>
        /// Free place next to this stack that is closest to the target Teleport Other brings over.
        /// </summary>
        private Vector2Int? FindTeleportTile(CreatureStack target)
        {
            Vector2Int? best = null;
            int bestDistance = 0;
            int margin = target.IsLarge ? 2 : 1;
            int span = IsLarge ? 2 : 1;
            for (int x = gridPosition.x - margin; x <= gridPosition.x + span; x++)
            {
                for (int y = gridPosition.y - margin; y <= gridPosition.y + span; y++)
                {
                    Vector2Int tile = new Vector2Int(x, y);
                    int distance = CombatRules.GetCentreDistance(target.gridPosition, target.IsLarge, tile, target.IsLarge);
                    if (best.HasValue && !CombatRules.IsBetterTile(distance, tile, bestDistance, best.Value)) continue;
                    if (CombatRules.GetFootprintDistance(tile, target.IsLarge, gridPosition, IsLarge) != 1 || !target.IsFree(tile)) continue;
                    best = tile;
                    bestDistance = distance;
                }
            }
            return best;
        }

        /// <summary>
        /// Every place on the board where this stack could stand, row by row.
        /// </summary>
        private List<Vector2Int> FindFreeTiles()
        {
            var tiles = new List<Vector2Int>();
            var gridManager = FindFirstObjectByType<GridManager>();
            if (gridManager == null) return tiles;
            for (int y = 0; y < gridManager.Height; y++)
            {
                for (int x = 0; x < gridManager.Width; x++)
                {
                    if (IsFree(new Vector2Int(x, y))) tiles.Add(new Vector2Int(x, y));
                }
            }
            return tiles;
        }

        // --- Damage ---

        private AbilityStrike GetStrike(Vector2Int tile, int rawDamage)
        {
            if (CombatRules.IsAimedShot(Ability)) rawDamage = CombatRules.ScaleRawDamage(rawDamage, GetShotShare());
            return new AbilityStrike
            {
                ability = Ability,
                user = ToCombatant(),
                origin = _isDiving ? _diveOrigin : gridPosition,
                isUserLarge = IsLarge,
                tile = tile,
                rawDamage = rawDamage,
                spellPower = SpellPower
            };
        }

        private StrikeVictim ToStrikeVictim(CreatureStack stack)
        {
            return new StrikeVictim
            {
                stats = stack.ToCombatant(),
                position = stack.gridPosition,
                isLarge = stack.IsLarge,
                isSelf = stack == this,
                isFriendly = stack.playerIndex == playerIndex,
                fireMark = stack.FireMark,
                morale = stack.Morale
            };
        }

        private List<CreatureStack> FindStrikeVictims(AbilityStrike strike)
        {
            return _allBattleStacks.FindAll(stack => stack != null && !stack.IsDead && !stack._isDiving && CombatRules.IsInStrikeArea(strike, ToStrikeVictim(stack)));
        }

        /// <summary>
        /// Rolls and measures the damage for everybody before anyone gets hurt, then deals it.
        /// </summary>
        private void LandStrike(AbilityStrike strike, List<CreatureStack> victims, string verb)
        {
            bool isMagical = CombatRules.IsMagicalDamage(strike.ability);
            bool isPhysical = CombatRules.IsPhysicalDamage(strike.ability);
            int[] damage = new int[victims.Count];
            for (int i = 0; i < damage.Length; i++)
            {
                damage[i] = CombatRules.GetStrikeDamage(strike, ToStrikeVictim(victims[i]));
                if (isPhysical && victims[i].DodgesAttack(Traits)) damage[i] = 0;
                if (isMagical && damage[i] > 0 && victims[i].ResistsMagic(AbilityName)) damage[i] = -1;
            }
            for (int i = 0; i < damage.Length; i++)
            {
                if (damage[i] < 0) continue;
                if (damage[i] == 0 && !isPhysical)
                {
                    victims[i].ShowEffect("Immune!", "#88ccff", "is", $"immune to {AbilityName}");
                    continue;
                }
                float chance = GetTriggerChance(victims[i]);
                int dealt = Hit(victims[i], damage[i], verb, out _);
                if (dealt > 0 && isPhysical) ApplyLastingEffects(victims[i], dealt, chance);
            }
        }

        private float GetShotShare()
        {
            ThunderClouds clouds = GetTurnManager()?.Clouds;
            return CombatRules.GetClearShare(Confusion) * (clouds == null ? 1f : clouds.GetShotShare(gridPosition, IsLarge));
        }

        /// <summary>
        /// Lightning strikes a stack that ends its turn under a thundercloud.
        /// </summary>
        public void SufferThundercloud(ThunderClouds clouds)
        {
            int damage = clouds.GetDamage(gridPosition, IsLarge);
            if (IsDead || damage <= 0) return;
            GetNeighbourTraits(out CreatureTrait allies, out CreatureTrait enemies);
            damage = CombatRules.GetSpellDamage(damage, SpellElement.Air, Traits, allies, enemies, 0f);
            if (damage > 0 && !ResistsMagic("the thundercloud")) SufferEffectDamage(damage, "is struck by <color=#88ccff>lightning</color> from a thundercloud");
        }

        // --- Previews ---

        /// <summary>
        /// Works out what using the ability like this would do, without changing anything.
        /// </summary>
        public AbilityPreview PreviewAbility(CreatureStack target, Vector2Int tile)
        {
            var preview = new AbilityPreview { isValid = CanUseAbilityOn(target, tile) };
            if (!preview.isValid)
            {
                preview.problem = DescribeProblem(target);
                return preview;
            }

            switch (Ability)
            {
                case ActivatedAbility.Leap:
                    int bonus = CombatRules.GetLeapAttackBonus(AttackBeforeAuras, CombatRules.GetLeapDistance(gridPosition, tile));
                    AddAttackBonus(bonus);
                    AddMeleePreview(preview, target, tile, 0);
                    AddAttackBonus(-bonus);
                    preview.canRetaliate = target.CanRetaliateAgainst(this, 0);
                    preview.effects = $"\nAttack: +{bonus}" + (preview.canRetaliate ? $"\n<color={UI.MedievalUITheme.HexCrimson}>Retaliation deals {CombatRules.LeapRetaliation:0}x damage</color>" : "");
                    break;

                case ActivatedAbility.BerserkerRage:
                    CreatureStack victim = FindBerserkVictim(out List<Vector2Int> path);
                    int shift = GetBerserkShift();
                    AddAttackBonus(shift);
                    AddDefenseBonus(-shift);
                    AddMeleePreview(preview, victim, path.Count > 0 ? path[path.Count - 1] : gridPosition, GetWalkLength(path));
                    AddAttackBonus(-shift);
                    AddDefenseBonus(shift);
                    preview.effects = $"\nAttack: +{shift}, Defense: -{shift} until its next turn";
                    break;

                case ActivatedAbility.HarmTouch:
                    int health = target.currentHealth + target._bonusHealth;
                    preview.hits.Add(new SideHit { stack = target, chance = 1f, minDamage = health, maxDamage = health });
                    AddWalkPreview(preview, target);
                    if (target.HasMagicalEffect(isPositive: true)) preview.effects = "\nDispels its helpful magic";
                    break;

                case ActivatedAbility.TeleportOther:
                    preview.destination.UnionWith(GetFootprint(FindTeleportTile(target).Value, target.IsLarge));
                    preview.effects = "\nBrings it next to this stack";
                    break;

                default:
                    AddStrikePreview(preview, target, tile);
                    if (Ability == ActivatedAbility.LayHands) AddWalkPreview(preview, target);
                    preview.effects = DescribeAbilityEffects(target);
                    break;
            }
            return preview;
        }

        public static IEnumerable<Vector2Int> GetFootprint(Vector2Int origin, bool isLarge)
        {
            int span = isLarge ? 1 : 0;
            for (int dx = 0; dx <= span; dx++)
            {
                for (int dy = 0; dy <= span; dy++) yield return new Vector2Int(origin.x + dx, origin.y + dy);
            }
        }

        private void AddWalkPreview(AbilityPreview preview, CreatureStack target)
        {
            List<Vector2Int> path = FindPathBeside(target, GetReachableWithOwnTile());
            if (path != null && path.Count > 0) preview.destination.UnionWith(GetFootprint(path[path.Count - 1], IsLarge));
        }

        private void AddMeleePreview(AbilityPreview preview, CreatureStack target, Vector2Int attackFrom, int tilesWalked)
        {
            GetDamageEstimation(target, true, out int minDamage, out int maxDamage, out _, out _, attackFrom, tilesWalked);
            preview.hits.Add(new SideHit { stack = target, chance = 1f, minDamage = minDamage, maxDamage = maxDamage });
            if (attackFrom != gridPosition) preview.destination.UnionWith(GetFootprint(attackFrom, IsLarge));
        }

        /// <summary>
        /// Everybody a strike would hit if they all stay where they are now, and the tiles it covers.
        /// </summary>
        private void AddStrikePreview(AbilityPreview preview, CreatureStack target, Vector2Int tile)
        {
            if (!CombatRules.IsDamaging(Ability)) return;
            Vector2Int realPosition = gridPosition;
            bool isDive = CombatRules.IsDive(Ability);
            if (isDive) TakeOffFrom(realPosition); // By then it is in the air, away from every aura and out of its own way

            GetRollRange(out int lowestRoll, out int highestRoll);
            AbilityStrike weakest = GetStrike(tile, lowestRoll);
            AbilityStrike strongest = GetStrike(tile, highestRoll);
            List<CreatureStack> victims = target != null ? new List<CreatureStack> { target } : FindStrikeVictims(weakest);
            foreach (CreatureStack victim in victims)
            {
                if (victim.IsHiddenFrom(playerIndex)) continue;
                StrikeVictim stats = ToStrikeVictim(victim);
                preview.hits.Add(new SideHit
                {
                    stack = victim,
                    chance = 1f,
                    minDamage = CombatRules.GetStrikeDamage(weakest, stats),
                    maxDamage = CombatRules.GetStrikeDamage(strongest, stats)
                });
            }

            var gridManager = FindFirstObjectByType<GridManager>();
            for (int x = 0; gridManager != null && target == null && x < gridManager.Width; x++)
            {
                for (int y = 0; y < gridManager.Height; y++)
                {
                    if (CombatRules.IsTileInStrikeArea(weakest, new Vector2Int(x, y))) preview.area.Add(new Vector2Int(x, y));
                }
            }

            if (isDive)
            {
                gridPosition = realPosition;
                _isDiving = false;
            }
            if (target != null && Ability == ActivatedAbility.StormBolt)
            {
                foreach (SideHit hit in PreviewSideHits(target, true, gridPosition, 0, null, preview.area)) preview.hits.Add(hit);
            }
        }

        private string DescribeProblem(CreatureStack target)
        {
            if (!IsAbilityReady())
            {
                if (_abilityUsesLeft <= 0) return "No uses left in this battle";
                if (Ability == ActivatedAbility.RushDive && count < CombatRules.MinRushDiveCount) return $"Needs at least {CombatRules.MinRushDiveCount} creatures";
                if (CombatRules.IsAimedShot(Ability)) return "Cannot shoot now";
                if (IsEntangled) return "Held by roots";
                if (Ability == ActivatedAbility.Invisibility && TouchesEnemy()) return "Too close to an enemy";
                return "Not possible now";
            }
            if (Ability == ActivatedAbility.Stormcaller) return "Clouds cannot overlap";
            if (target == null) return "Choose a target";
            switch (CombatRules.GetAbilityTarget(Ability))
            {
                case AbilityTarget.Enemy when target.playerIndex == playerIndex: return "Choose an enemy";
                case AbilityTarget.Friend when target.playerIndex != playerIndex: return "Choose a friendly stack";
            }
            switch (Ability)
            {
                case ActivatedAbility.CallLightning:
                case ActivatedAbility.WheelOfFortune:
                case ActivatedAbility.RandomCurse:
                case ActivatedAbility.RandomBlessing:
                    return target == this ? "Choose another stack" : "Immune";
                case ActivatedAbility.Repair:
                    return target.Traits.Has(CreatureTrait.Mechanical) ? "Not damaged" : "Only repairs machines";
                case ActivatedAbility.ResurrectAllies:
                    return target.HasLosses ? "Immune" : "Nothing to heal";
                case ActivatedAbility.TeleportOther when target.IsAnchored:
                    return "Holds its ground";
                case ActivatedAbility.StealAmmunition when !target.creatureData.IsRanged || target.currentAmmo <= 0:
                    return "Has no ammunition";
                case ActivatedAbility.LayHands when target.currentHealth >= target.MaxHealth:
                    return "Needs no healing";
                default:
                    return "Out of reach";
            }
        }

        /// <summary>
        /// What the ability does besides damage, one line per effect.
        /// </summary>
        private string DescribeAbilityEffects(CreatureStack target)
        {
            Heroes.Hero hero;
            switch (Ability)
            {
                case ActivatedAbility.CallLightning:
                    return target.DescribeResistance();
                case ActivatedAbility.RandomCurse:
                case ActivatedAbility.RandomBlessing:
                    return DescribeRandomSpells(target);
                case ActivatedAbility.LayHands:
                    return $"\nHeals {target.MaxHealth - target.currentHealth} health" +
                           (target.HasMagicalEffect(isPositive: false) ? "\nDispels harmful magic" : "");
                case ActivatedAbility.Dash:
                    return $"\nInitiative: {Initiative:0.#} to {GetInitiativeFrom(2f * InitiativeBeforeControl):0.#} for its next {CombatRules.DashTurns} actions";
                case ActivatedAbility.BattleDive:
                    return "\nStrikes on its next turn, then lands on a random free tile";
                case ActivatedAbility.RushDive:
                    return "\nStrikes on its next turn";
                case ActivatedAbility.ManaFeed:
                    return $"\nGives {GetAbilityAmount()} mana to its hero";
                case ActivatedAbility.SiphonMana:
                    return $"\nDrains {GetAbilityAmount()} mana from the enemy hero";
                case ActivatedAbility.HarpoonStrike:
                    return target.IsAnchored ? "\nIt holds its ground" : "\nDrags it 1 tile closer";
                case ActivatedAbility.Repair:
                    return $"\nRepairs {CombatRules.GetRepairAmount(count, target.currentHealth, target.MaxHealth)} health";
                case ActivatedAbility.ResurrectAllies:
                    target.PreviewResurrection(SpellId.Resurrection, CombatRules.GetAllyResurrection(count), out int healed, out int revived, out _);
                    return $"\nHeals {healed} health\nRevives {revived}";
                case ActivatedAbility.Flamestrike:
                    return "\nLeaves a Mark of Fire";
                case ActivatedAbility.Stormcaller:
                    return $"\nLasts {CombatRules.CloudTurns} turns\nShots from inside: -{Mathf.Min(90, count)}%";
                case ActivatedAbility.RageOfTheForest:
                    return $"\nAttack: +{GetForestShift()}, Defense: -{GetForestShift()}, Initiative: +{CombatRules.ForestRageInitiative:0}\nLoses Entangling Roots";
                case ActivatedAbility.Invisibility:
                    return $"\nInvisible for {CombatRules.InvisibleTurns} turns";
                case ActivatedAbility.Channeling:
                    hero = GetHero(true);
                    return $"\nHero's Spell Power: +{CombatRules.GetChannelBonus(SpellPower, hero.Knowledge)}";
                case ActivatedAbility.StealAmmunition:
                    return $"\nTakes {Mathf.Min(target.currentAmmo, GetAbilityAmount())} of {target.currentAmmo} shots";
                case ActivatedAbility.WheelOfFortune:
                    return $"\nLuck: {(target.playerIndex == playerIndex ? "+" : "-")}1 to {CombatRules.MaxFortune} for {SpellPower} turns";
                default:
                    return "";
            }
        }

        // --- Execution ---

        /// <summary>
        /// Uses the ability instead of a normal action. `tile` is the chosen tile, or the landing tile of a leap.
        /// </summary>
        public IEnumerator UseAbilityCoroutine(CreatureStack target, Vector2Int tile, System.Action onComplete)
        {
            if (!CanUseAbilityOn(target, tile))
            {
                onComplete?.Invoke();
                yield break;
            }

            BeginAnimation();
            bool animEnded = false;
            try
            {
                if (_abilityUsesLeft != CombatRules.UnlimitedUses) _abilityUsesLeft--;
                _lastAction = CombatRules.IsDamaging(Ability) ? StackLastActionType.Attack : StackLastActionType.None;
                ShowEffect(AbilityName, UI.MedievalUITheme.HexGold, "uses", AbilityName);

                switch (Ability)
                {
                    case ActivatedAbility.Leap:
                        yield return LeapAttackCoroutine(target, tile);
                        break;
                    case ActivatedAbility.BerserkerRage:
                        yield return GoBerserkCoroutine();
                        break;
                    case ActivatedAbility.BattleDive:
                    case ActivatedAbility.RushDive:
                        yield return TakeOffCoroutine(tile);
                        break;
                    case ActivatedAbility.HarmTouch:
                    case ActivatedAbility.LayHands:
                        List<Vector2Int> path = FindPathBeside(target, GetReachableWithOwnTile());
                        if (path != null && path.Count > 0) yield return MoveAlongPathCoroutine(path, null);
                        if (!IsDead && !_wasIntercepted && !target.IsDead) yield return PlayAbilityCoroutine(target, tile);
                        break;
                    default:
                        yield return PlayAbilityCoroutine(target, tile);
                        break;
                }

                if (this != null && !IsDead && !_isDiving) FaceDefaultDirection();
                if (target != null && !target.IsDead) target.FaceDefaultDirection();
                EndAnimation();
                animEnded = true;
                onComplete?.Invoke();
            }
            finally
            {
                if (!animEnded) EndAnimation();
            }
        }

        /// <summary>
        /// Plays the matching animation around an ability that is used on the spot.
        /// </summary>
        private IEnumerator PlayAbilityCoroutine(CreatureStack target, Vector2Int tile)
        {
            FaceAbilityTarget(target, tile);
            if (CombatRules.IsAimedShot(Ability))
            {
                yield return new WaitForSeconds(0.3f);
                if (Ability == ActivatedAbility.HarpoonStrike && _animationDriver != null) _animationDriver.TieRope(target.transform);
                yield return PlayShotCoroutine(this, target);
            }
            else if (_animationDriver != null && _animationDriver.PlayCast(0.4f))
            {
                yield return new WaitForSeconds(_animationDriver.LastCastDelay);
            }
            else
            {
                yield return PlaySwingCoroutine();
            }

            if (IsDead) yield break;
            ApplyAbility(target, tile);
            yield return WaitForAnimationsCoroutine(1.3f, this, target);
        }

        private void FaceAbilityTarget(CreatureStack target, Vector2Int tile)
        {
            if (target != null && target != this)
            {
                FaceTarget(target.transform.position);
                return;
            }
            var gridManager = FindFirstObjectByType<GridManager>();
            Tile chosen = CombatRules.GetAbilityTarget(Ability) == AbilityTarget.Tile && gridManager != null ? gridManager.GetTileAt(tile) : null;
            if (chosen != null) FaceTarget(chosen.transform.position);
        }

        private void ApplyAbility(CreatureStack target, Vector2Int tile)
        {
            Heroes.Hero hero;
            int amount;
            switch (Ability)
            {
                case ActivatedAbility.CallLightning:
                    SpellBurstVfx.StrikeLightning(target);
                    LandStrike(GetStrike(tile, 0), new List<CreatureStack> { target }, "strikes lightning into");
                    break;
                case ActivatedAbility.DeathWail:
                    AbilityStrike wail = GetStrike(gridPosition, 0);
                    LandStrike(wail, FindStrikeVictims(wail), "wails at");
                    break;
                case ActivatedAbility.Explosion:
                    AbilityStrike blast = GetStrike(gridPosition, 0);
                    LandStrike(blast, FindStrikeVictims(blast), "burns");
                    break;
                case ActivatedAbility.ScatterShot:
                    currentAmmo--;
                    AbilityStrike volley = GetStrike(tile, CalculateRawDamage());
                    LandStrike(volley, FindStrikeVictims(volley), "shoots");
                    break;
                case ActivatedAbility.HarpoonStrike:
                    currentAmmo--;
                    int healthBefore = target.TotalHealth + target._bonusHealth;
                    LandStrike(GetStrike(tile, CalculateRawDamage()), new List<CreatureStack> { target }, "harpoons");
                    if (!target.IsDead && target.TotalHealth + target._bonusHealth < healthBefore) target.PullTowards(this);
                    break;
                case ActivatedAbility.StormBolt:
                    HurlStormBolt(target);
                    break;
                case ActivatedAbility.Flamestrike:
                    int health = target.TotalHealth + target._bonusHealth;
                    LandStrike(GetStrike(tile, CalculateRawDamage()), new List<CreatureStack> { target }, "strikes flames at");
                    if (!target.IsDead && target.TotalHealth + target._bonusHealth < health) target.SufferFireMark();
                    break;
                case ActivatedAbility.Stormcaller:
                    AbilityStrike storm = GetStrike(tile, 0);
                    GetTurnManager()?.AddCloud(tile, count, Initiative);
                    LandStrike(storm, FindStrikeVictims(storm), "strikes lightning into");
                    break;
                case ActivatedAbility.HarmTouch:
                    if (target.HasMagicalEffect(isPositive: true)) target.ShowEffect("Dispelled!", "#c080ff", "loses its", "helpful magic");
                    target.Dispel(isPositive: true);
                    Hit(target, target.currentHealth + target._bonusHealth, "touches", out _);
                    break;
                case ActivatedAbility.LayHands:
                    if (target.HasMagicalEffect(isPositive: false)) target.ShowEffect("Cleansed!", UI.MedievalUITheme.HexGold, "is freed from", "harmful magic");
                    target.Dispel(isPositive: false);
                    target.Heal(target.MaxHealth - target.currentHealth);
                    break;
                case ActivatedAbility.Repair:
                    target.Heal(CombatRules.GetRepairAmount(count, target.currentHealth, target.MaxHealth));
                    break;
                case ActivatedAbility.ResurrectAllies:
                    target.Heal(CombatRules.GetAllyResurrection(count));
                    break;
                case ActivatedAbility.TeleportOther:
                    target.PutAt(FindTeleportTile(target).Value);
                    break;
                case ActivatedAbility.Dash:
                    StartDash();
                    break;
                case ActivatedAbility.RageOfTheForest:
                    StartForestRage();
                    break;
                case ActivatedAbility.Invisibility:
                    AddStatusEffect(new ActiveStatusEffect { effectName = InvisibleEffect, duration = CombatRules.InvisibleTurns, onRemove = stack => stack.RefreshVisibility() });
                    RefreshVisibility();
                    break;
                case ActivatedAbility.WheelOfFortune:
                    amount = BattleRng.Shared.NextInt(1, CombatRules.MaxFortune + 1);
                    target.ChangeFortune(target.playerIndex == playerIndex ? amount : -amount, SpellPower, CasterLevel);
                    break;
                case ActivatedAbility.RandomCurse:
                case ActivatedAbility.RandomBlessing:
                    CastRandomSpell(target);
                    break;
                case ActivatedAbility.StealAmmunition:
                    amount = Mathf.Min(target.currentAmmo, GetAbilityAmount());
                    target.currentAmmo -= amount;
                    target.ShowEffect($"-{amount} shots", "#ffcc66", "loses", $"{amount} shots");
                    break;
                case ActivatedAbility.ManaFeed:
                    hero = GetHero(true);
                    amount = GetAbilityAmount();
                    ConsumeMana(amount);
                    hero.GainMana(amount);
                    ShowEffect($"-{amount} mana", UI.MedievalUITheme.HexAzure, "hands its hero", $"{amount} mana");
                    break;
                case ActivatedAbility.SiphonMana:
                    SiphonMana();
                    break;
                case ActivatedAbility.Channeling:
                    hero = GetHero(true);
                    ChannelBonus = CombatRules.GetChannelBonus(SpellPower, hero.Knowledge);
                    ShowEffect($"+{ChannelBonus} Spell Power", UI.MedievalUITheme.HexAzure, "strengthens its hero by", $"{ChannelBonus} Spell Power");
                    break;
            }
        }

        /// <summary>
        /// Storm Strike from any distance: the target and every enemy connected to it take full damage.
        /// </summary>
        private void HurlStormBolt(CreatureStack target)
        {
            int rawDamage = CalculateRawDamage();
            List<SideHit> sideHits = MeasureSideHits(target, true, 0, rawDamage);
            LandStrike(GetStrike(target.gridPosition, rawDamage), new List<CreatureStack> { target }, "hurls a storm bolt at");
            ShowStorm(target, sideHits);
            LandSideHits(sideHits, false, "also strikes");
        }

        private void SiphonMana()
        {
            var turnManager = GetTurnManager();
            Heroes.Hero victim = GetHero(false);
            int amount = GetAbilityAmount();
            victim.ConsumeMana(amount);
            ShowEffect($"-{amount} mana", UI.MedievalUITheme.HexAzure, $"drains {UI.BattleUIManager.FormatParticipantTag(victim.Name, victim.PlayerIndex)} of", $"{amount} mana");

            Heroes.Hero hero = GetHero(true);
            bool feedsHero = hero != null && hero.CurrentMana < hero.MaxMana;
            List<CreatureStack> casters = turnManager.ActiveStacks.FindAll(stack =>
                !stack.IsDead && !stack._isDiving && stack.playerIndex == playerIndex && stack.IsSpellCaster && stack.currentMana < stack.MaxMana);
            int shares = casters.Count + (feedsHero ? 1 : 0);
            if (shares == 0) return;
            if (feedsHero) hero.GainMana(CombatRules.GetSiphonShare(amount, shares, 0));
            for (int i = 0; i < casters.Count; i++)
            {
                int share = CombatRules.GetSiphonShare(amount, shares, i + (feedsHero ? 1 : 0));
                casters[i].currentMana = Mathf.Min(casters[i].MaxMana, casters[i].currentMana + share);
            }
        }

        private void StartDash()
        {
            float bonus = InitiativeBeforeControl;
            AddInitiativeModifier(bonus);
            AddStatusEffect(new ActiveStatusEffect
            {
                effectName = DashEffect,
                duration = CombatRules.DashTurns,
                initiativeChange = bonus,
                onRemove = stack => stack.AddInitiativeModifier(-bonus)
            });
        }

        private int GetForestShift() => Mathf.Max(0, DefenseBeforeAuras) / 2;

        /// <summary>
        /// Lasts for the rest of the battle. Without its roots the treant lets go of everybody it held.
        /// </summary>
        private void StartForestRage()
        {
            int shift = GetForestShift();
            AddAttackBonus(shift);
            AddDefenseBonus(-shift);
            AddInitiativeModifier(CombatRules.ForestRageInitiative);
            _isForestRaging = true;
        }

        /// <summary>
        /// Wheel of Fortune: a new spin replaces the old one, but good and bad luck cancel each other.
        /// </summary>
        private void ChangeFortune(int luck, int turns, int casterLevel)
        {
            bool cancels = FortuneLuck * luck < 0;
            RemoveEffect(FortuneEffect);
            if (cancels)
            {
                ShowEffect("Luck evens out", "#ffcc66", "is freed from its", "fortune");
                return;
            }
            FortuneLuck = luck;
            AddLuckModifier(luck);
            AddStatusEffect(new ActiveStatusEffect
            {
                effectName = FortuneEffect,
                duration = Mathf.Max(1, turns),
                nature = luck > 0 ? EffectNature.Blessing : EffectNature.Curse,
                casterLevel = casterLevel,
                onRemove = stack =>
                {
                    stack.AddLuckModifier(-luck);
                    stack.FortuneLuck = 0;
                }
            });
            string change = $"{(luck > 0 ? "+" : "")}{luck} Luck";
            ShowEffect(change, luck > 0 ? UI.MedievalUITheme.HexEmerald : UI.MedievalUITheme.HexCrimson, "receives", $"{change} for {turns} turns");
        }

        private int GetBerserkShift() => Mathf.Max(0, DefenseBeforeAuras);

        /// <summary>
        /// Trades all Defense for Attack until the next turn and charges the nearest stack, which cannot strike back.
        /// </summary>
        private IEnumerator GoBerserkCoroutine()
        {
            CreatureStack victim = FindBerserkVictim(out List<Vector2Int> path);
            if (victim == null) yield break;

            int shift = GetBerserkShift();
            BerserkShift = shift;
            AddAttackBonus(shift);
            AddDefenseBonus(-shift);
            AddStatusEffect(new ActiveStatusEffect
            {
                effectName = BerserkEffect,
                duration = 1,
                onRemove = stack =>
                {
                    stack.AddAttackBonus(-shift);
                    stack.AddDefenseBonus(shift);
                    stack.BerserkShift = 0;
                }
            });

            _deniesRetaliation = true;
            try
            {
                if (path.Count > 0) yield return MoveAlongPathCoroutine(path, null, victim);
                yield return MeleeAttackCoroutine(victim, null);
            }
            finally
            {
                _deniesRetaliation = false;
            }
        }

        /// <summary>
        /// Jumps over everything in between, strikes with extra Attack and takes a retaliation of triple strength.
        /// </summary>
        private IEnumerator LeapAttackCoroutine(CreatureStack target, Vector2Int tile)
        {
            int bonus = CombatRules.GetLeapAttackBonus(AttackBeforeAuras, CombatRules.GetLeapDistance(gridPosition, tile));
            Vector3 end = GetWorldPositionForGrid(tile);
            FaceTarget(end);
            gridPosition = tile;
            _hasMoved = true;
            yield return FlyCoroutine(end, 0.75f, 1.6f);
            SnapToGridPosition();
            TriggerMines();

            AddAttackBonus(bonus);
            _isLeaping = true;
            try
            {
                yield return MeleeAttackCoroutine(target, null);
            }
            finally
            {
                _isLeaping = false;
                AddAttackBonus(-bonus);
            }
        }

        /// <summary>
        /// Moves the model to `end` in an arc.
        /// </summary>
        private IEnumerator FlyCoroutine(Vector3 end, float duration, float arcHeight)
        {
            Vector3 start = transform.position;
            bool hasWings = creatureData.IsFlying && _animationDriver != null; // Others leap
            if (hasWings) _animationDriver.SetMoving(true);
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                float progress = elapsed / duration;
                transform.position = Vector3.Lerp(start, end, progress) + Vector3.up * (4f * arcHeight * progress * (1f - progress));
                yield return null;
            }
            transform.position = end;
            if (hasWings) _animationDriver.SetMoving(false);
        }

        // --- Dives ---

        private void TakeOffFrom(Vector2Int origin)
        {
            _diveOrigin = origin;
            _isDiving = true;
            gridPosition = CombatRules.OffBoard;
        }

        private IEnumerator TakeOffCoroutine(Vector2Int tile)
        {
            _diveTile = tile;
            TakeOffFrom(gridPosition);
            yield return FlyCoroutine(transform.position + Vector3.up * 6f, 0.95f, 0f);
            RefreshVisibility();
        }

        /// <summary>
        /// Ends a dive on the stack's next turn: it strikes from above, unanswered, and lands.
        /// </summary>
        private IEnumerator ResolveDiveCoroutine(System.Action onComplete)
        {
            BeginAnimation();
            bool animEnded = false;
            try
            {
                var gridManager = FindFirstObjectByType<GridManager>();
                Tile targetTile = gridManager != null ? gridManager.GetTileAt(_diveTile) : null;
                Vector3 impact = targetTile != null ? targetTile.transform.position + Vector3.up * heightOffset : transform.position;
                transform.position = impact + Vector3.up * 6f;
                SetVisible(true);
                yield return FlyCoroutine(impact, 0.6f, 0f);

                _lastAction = StackLastActionType.Attack;
                yield return PlaySwingCoroutine();
                AbilityStrike strike = GetStrike(_diveTile, CalculateRawDamage());
                LandStrike(strike, FindStrikeVictims(strike), "dives at");
                yield return WaitForAnimationsCoroutine(0.9f, this);

                gridPosition = ChooseLandingTile();
                _isDiving = false;
                _hasMoved = true;
                yield return FlyCoroutine(GetWorldPositionForGrid(gridPosition), 0.8f, 1.2f);
                SnapToGridPosition();
                RefreshVisibility();
                FaceDefaultDirection();
                TriggerMines();

                EndAnimation();
                animEnded = true;
                onComplete?.Invoke();
            }
            finally
            {
                if (!animEnded) EndAnimation();
            }
        }

        /// <summary>
        /// Battle Dive ends on a random free tile, Rush Dive as close as possible to where it began.
        /// </summary>
        private Vector2Int ChooseLandingTile()
        {
            if (Ability != ActivatedAbility.BattleDive) return FindFreeTileNear(_diveOrigin) ?? _diveOrigin;
            List<Vector2Int> tiles = FindFreeTiles();
            return tiles.Count == 0 ? _diveOrigin : tiles[BattleRng.Shared.NextInt(0, tiles.Count)];
        }

        private Vector2Int? FindFreeTileNear(Vector2Int goal)
        {
            Vector2Int? best = null;
            foreach (Vector2Int tile in FindFreeTiles())
            {
                if (!best.HasValue || CombatRules.IsBetterTile(CombatRules.GetLeapDistance(goal, tile), tile, CombatRules.GetLeapDistance(goal, best.Value), best.Value)) best = tile;
            }
            return best;
        }

        // --- Moving others ---

        /// <summary>
        /// Drags this stack one tile towards the harpooner, unless something is in the way or it is anchored.
        /// </summary>
        private void PullTowards(CreatureStack harpooner)
        {
            if (IsAnchored || IsAdjacentTo(harpooner)) return;
            Vector2Int destination = gridPosition - CombatRules.GetPushStep(harpooner.gridPosition, harpooner.IsLarge, gridPosition, IsLarge);
            if (IsFree(destination)) PutAt(destination, 0.7f);
        }

        /// <summary>
        /// Moves the stack to a free tile without walking there.
        /// </summary>
        private void PutAt(Vector2Int destination, float duration = 0.25f)
        {
            gridPosition = destination;
            _hasMoved = true;
            if (isActiveAndEnabled) StartCoroutine(SlideToGridPositionCoroutine(duration));
            else SnapToGridPosition();
            TriggerMines();
            RevealBesideEnemy();
        }

        // --- Invisibility ---

        /// <summary>
        /// Whoever walks into an invisible enemy stops there, and attacks it if this is its own turn.
        /// </summary>
        private IEnumerator FightAmbusherCoroutine(CreatureStack ambusher)
        {
            _returnPath = null;
            ambusher.Reveal();
            if (ReferenceEquals(GetTurnManager()?.ActiveUnit, this) && IsAdjacentTo(ambusher)) yield return MeleeAttackCoroutine(ambusher, null);
            Reveal();
            _wasIntercepted = true;
        }

        private void Reveal()
        {
            if (!IsInvisible) return;
            RemoveEffect(InvisibleEffect);
            ShowEffect("Revealed!", "#c080ff", "is", "visible again");
        }

        private void RevealBesideEnemy()
        {
            if (IsInvisible && TouchesEnemy()) Reveal();
        }

        /// <summary>
        /// An invisible enemy standing where this stack is about to step.
        /// </summary>
        private CreatureStack FindHiddenEnemyAt(Vector2Int position)
        {
            return _allBattleStacks.Find(other => other != null && !other.IsDead && other.playerIndex != playerIndex && other.IsInvisible &&
                CombatRules.GetFootprintDistance(position, IsLarge, other.gridPosition, other.IsLarge) == 0);
        }

        /// <summary>
        /// Where a flyer comes down when an invisible enemy occupies its landing tile: the nearest free tile next to it.
        /// </summary>
        private Vector2Int FindLandingBeside(CreatureStack other)
        {
            Vector2Int best = gridPosition;
            int bestDistance = int.MaxValue;
            foreach (Vector2Int tile in FindFreeTiles())
            {
                int distance = CombatRules.GetLeapDistance(gridPosition, tile);
                if (distance > Speed || CombatRules.GetFootprintDistance(tile, IsLarge, other.gridPosition, other.IsLarge) != 1) continue;
                if (!CombatRules.IsBetterTile(distance, tile, bestDistance, best)) continue;
                best = tile;
                bestDistance = distance;
            }
            return best;
        }

        /// <summary>
        /// The player whose eyes the screen shows: the local one online or against the AI, the active one in hotseat.
        /// </summary>
        public static int Viewer
        {
            get
            {
                var net = Network.GameNetManager.Instance;
                if (net != null && net.IsConnected) return net.LocalPlayerIndex;
                var ai = FindFirstObjectByType<AI.BattleAIManager>();
                if (ai != null && ai.IsPlayerControlledByAI(2)) return 1;
                Turns.ITimelineParticipant active = GetTurnManager()?.ActiveUnit;
                return active != null ? active.PlayerIndex : 1;
            }
        }

        /// <summary>
        /// Shows or hides the stack for the player at the screen. Its own invisible stacks only lose their base ring.
        /// </summary>
        public void RefreshVisibility()
        {
            if (this == null || IsDead) return;
            SetVisible(!IsHiddenFromViewer);
        }

        private void SetVisible(bool isVisible)
        {
            var body = GetComponent<Collider>();
            if (body != null) body.enabled = isVisible;
            Transform playerBase = transform.Find("PlayerBase");
            if (playerBase != null) playerBase.gameObject.SetActive(isVisible && !IsInvisible);
            if (stackSizeText != null) stackSizeText.gameObject.SetActive(isVisible);
            if (_stackBadgeBgTransform != null) _stackBadgeBgTransform.gameObject.SetActive(isVisible);
            Transform visual = transform.Find("VisualModel");
            if (visual != null) visual.gameObject.SetActive(isVisible);
        }
    }
}
