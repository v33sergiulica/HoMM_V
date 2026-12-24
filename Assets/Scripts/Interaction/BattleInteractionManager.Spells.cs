using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using HommClone.Creatures;
using HommClone.Grid;
using HommClone.Spells;
using HommClone.Turns;

namespace HommClone.Interaction
{
    /// <summary>
    /// Choosing the target of a spell.
    /// </summary>
    public partial class BattleInteractionManager
    {
        private static readonly Color SpellAreaColor = new Color(1.0f, 0.50f, 0.14f, 0.78f);
        private static readonly Color SpellRockColor = new Color(0.62f, 0.30f, 0.95f, 0.88f);
        private static readonly Color SpellEnemyColor = new Color(1.0f, 0.22f, 0.12f, 0.96f);
        private static readonly Color SpellAllyColor = new Color(1.0f, 0.78f, 0.14f, 0.96f);
        private static readonly Color SpellImmuneColor = new Color(0.55f, 0.62f, 0.72f, 0.72f);
        private static readonly Color BuffTargetColor = new Color(0.95f, 0.82f, 0.24f, 0.9f);
        private static readonly Color CurseTargetColor = new Color(0.7f, 0.4f, 1f, 0.9f);
        private static readonly Color HolyAreaColor = new Color(1f, 0.93f, 0.55f, 0.62f);
        private static readonly Color CurseAreaColor = new Color(0.55f, 0.30f, 0.80f, 0.62f);
        private static readonly Color SummoningAreaColor = new Color(0.36f, 0.88f, 0.50f, 0.72f);
        private const int MaxListedHits = 6;

        private bool _isWallTurned;
        private CreatureStack _teleportedStack; // Chosen for a Teleportation that still needs a destination

        private void HandleSpellTargeting(ITimelineParticipant activeUnit)
        {
            if (_uiManager != null) _uiManager.HideHoverTooltip();
            ClearHighlights();

            Spell spell = _selectedSpell;
            if (spell.Shape == SpellShape.Wall && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) _isWallTurned = !_isWallTurned;

            Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());
            CreatureStack target = null;
            Vector2Int tile;
            if (spell.IsAreaOfEffect)
            {
                Tile hovered = ResolveUnderlyingTile(ray);
                if (hovered == null) return;
                tile = hovered.GridPosition;
            }
            else
            {
                if (_teleportedStack != null)
                {
                    HandleTeleportDestination(activeUnit, ray);
                    return;
                }
                target = FindHoveredStack(ray, activeUnit.PlayerIndex);
                if (target == null || target.IsDead || target.IsHero || !spell.CanTarget(activeUnit, target)) return;
                string objection = spell.FindObjection(activeUnit, target);
                if (objection != null)
                {
                    ShowSpellTooltip($"<color={UI.MedievalUITheme.HexGold}><b>{target.Name}</b></color>\n<color={UI.MedievalUITheme.HexCrimson}>{objection}</color>");
                    return;
                }
                tile = target.GridPosition;
            }
            var aim = new SpellAim(target, tile, spell.Shape == SpellShape.Wall && _isWallTurned);

            SpellMastery mastery = activeUnit.GetMasteryForSpell(spell);
            string tooltip = $"<color={UI.MedievalUITheme.HexGold}><b>Cast {spell.SpellName}</b></color> <color={UI.MedievalUITheme.HexMuted}>({Spell.Describe(mastery)})</color>\n";
            _hasActiveHighlights = true;
            if (spell is DamageSpell damaging)
            {
                List<SpellHit> hits = damaging.FindHits(activeUnit, target, tile, _isWallTurned, mastery, activeUnit.PlayerIndex);
                ShowSpellArea(damaging, tile, hits, activeUnit.PlayerIndex);
                tooltip += DescribeHits(damaging, hits, activeUnit, mastery);
            }
            else if (spell is SummoningSpell { IsPlaced: true } summoning)
            {
                string objection = summoning.FindAreaObjection(activeUnit, aim);
                PaintSpellArea(summoning, tile, objection == null ? SummoningAreaColor : SpellImmuneColor);
                tooltip += DescribeShape(summoning);
                tooltip += objection == null ? summoning.DescribePlacement(activeUnit, mastery) : $"<color={UI.MedievalUITheme.HexCrimson}>{objection}</color>";
            }
            else if (spell is EffectSpell effect && effect.IsAreaOfEffect)
            {
                List<CreatureStack> targets = effect.FindTargets(activeUnit, aim, activeUnit.PlayerIndex);
                if (effect.Shape != SpellShape.Army) PaintSpellArea(effect, tile, effect.Type == SpellType.Buff ? HolyAreaColor : CurseAreaColor);
                foreach (CreatureStack stack in targets) PaintStack(stack, spell.CanAffect(activeUnit, stack) ? GetEffectColor(activeUnit, stack) : SpellImmuneColor);
                tooltip += effect.DescribeTargets(activeUnit, targets, mastery);
            }
            else
            {
                PaintStack(target, GetEffectColor(activeUnit, target));
                tooltip += spell.DescribeEffect(activeUnit, target, mastery);
                if (target.CanResistSpell(spell)) tooltip += $"\nChance to resist: {CombatRules.SpellResistChance:P0}";
            }
            ShowSpellTooltip(tooltip);

            if (!Mouse.current.leftButton.wasPressedThisFrame || !spell.CanCastAt(activeUnit, aim)) return;
            if (spell.EffectKind == SpellEffectKind.Teleportation) ChooseTeleportedStack(target);
            else CastSelectedSpell(activeUnit, aim);
        }

        private static Color GetEffectColor(ITimelineParticipant caster, CreatureStack target) => target.PlayerIndex == caster.PlayerIndex ? BuffTargetColor : CurseTargetColor;

        private void ChooseTeleportedStack(CreatureStack stack)
        {
            _teleportedStack = stack;
            if (_uiManager != null) _uiManager.ShowTargetingHint(_selectedSpell.SpellName, $"Left-Click a free place for {stack.Name}");
        }

        private void HandleTeleportDestination(ITimelineParticipant caster, Ray ray)
        {
            _hasActiveHighlights = true;
            PaintStack(_teleportedStack, BuffTargetColor);
            Tile hovered = ResolveUnderlyingTile(ray);
            if (hovered == null) return;

            Vector2Int destination = hovered.GridPosition;
            bool isFree = _teleportedStack.CanTeleportTo(destination, caster.PlayerIndex);
            foreach (Vector2Int part in CreatureStack.GetFootprint(destination, _teleportedStack.IsLarge)) PaintTile(part, isFree ? HolyAreaColor : SpellImmuneColor);
            ShowSpellTooltip($"<color={UI.MedievalUITheme.HexGold}><b>Teleport {_teleportedStack.Name}</b></color>\n" +
                (isFree ? "Left-Click: take it here" : $"<color={UI.MedievalUITheme.HexCrimson}>No room here</color>"));
            if (isFree && Mouse.current.leftButton.wasPressedThisFrame) CastSelectedSpell(caster, new SpellAim(_teleportedStack, destination));
        }

        private void ShowSpellTooltip(string text)
        {
            if (_uiManager != null) _uiManager.ShowHoverTooltip(Mouse.current.position.ReadValue(), text);
        }

        /// <summary>
        /// Paints the tiles a spell covers, then everybody it hits.
        /// </summary>
        private void ShowSpellArea(DamageSpell spell, Vector2Int centre, List<SpellHit> hits, int casterIndex)
        {
            if (spell.IsAreaOfEffect && spell.School == MagicSchool.Destructive) PaintSpellArea(spell, centre, SpellAreaColor);
            foreach (SpellHit hit in hits)
            {
                PaintStack(hit.stack, hit.TotalDamage <= 0 ? SpellImmuneColor : hit.stack.PlayerIndex == casterIndex ? SpellAllyColor : SpellEnemyColor);
            }
        }

        private void PaintSpellArea(Spell spell, Vector2Int centre, Color color)
        {
            int radius = CombatRules.GetSpellRadius(spell.Shape);
            RectInt area = spell.Shape == SpellShape.Battlefield
                ? new RectInt(0, 0, _gridManager.Width, _gridManager.Height)
                : new RectInt(centre.x - radius, centre.y - radius, 2 * radius + 1, 2 * radius + 1);
            foreach (Vector2Int position in area.allPositionsWithin)
            {
                if (!CombatRules.IsTileInSpellArea(spell.Shape, _isWallTurned, centre, position)) continue;
                bool isUnderRocks = spell.Id == SpellId.Armageddon && CombatRules.IsUnderRocks(_gridManager.Width, _gridManager.Height, position, false);
                PaintTile(position, isUnderRocks ? SpellRockColor : color);
            }
        }

        private void PaintStack(CreatureStack stack, Color color)
        {
            foreach (Vector2Int position in stack.GetOccupiedTiles()) PaintTile(position, color);
        }

        private void PaintTile(Vector2Int position, Color color)
        {
            Tile tile = _gridManager.GetTileAt(position);
            if (tile != null) tile.SetColor(color);
        }

        /// <summary>
        /// Expected damage and kills for the tooltip: stack by stack if there are only a few, and in total.
        /// </summary>
        public static string DescribeHits(DamageSpell spell, List<SpellHit> hits, ITimelineParticipant caster, SpellMastery mastery)
        {
            var text = new StringBuilder(DescribeShape(spell));
            int enemies = 0;
            int allies = 0;
            int kills = 0;
            int damage = 0;
            int resisting = 0;
            foreach (SpellHit hit in hits)
            {
                int casualties = hit.stack.CalculateCasualties(hit.stack, hit.TotalDamage);
                if (hits.Count <= MaxListedHits)
                {
                    text.Append($"{hit.stack.Name}: ");
                    if (hit.TotalDamage <= 0) text.Append(!hit.isImmune && spell.Id == SpellId.DivineVengeance ? "has slain nobody yet\n" : "immune\n");
                    else text.Append($"<b>{hit.TotalDamage}</b> dmg{(hit.rockDamage > 0 ? $" ({hit.rockDamage} from rocks)" : "")}, kills <color=#FF4444><b>{casualties}</b></color>\n");
                }
                if (hit.TotalDamage <= 0) continue;
                if (hit.stack.PlayerIndex == caster.PlayerIndex) allies++;
                else enemies++;
                damage += hit.TotalDamage;
                kills += casualties;
                if (hit.damage > 0 && hit.stack.CanResistSpell(spell)) resisting++;
            }

            if (hits.Count == 0) text.Append($"<color={UI.MedievalUITheme.HexMuted}>{(spell.Id == SpellId.WordOfLight ? "No undead, demons or orcs here" : spell.Id == SpellId.CurseOfTheNetherworld ? "Only undead and demons here" : "Nobody in the area")}</color>");
            else if (hits.Count == 1) text.Length--; // The line of the only stack says it all
            else text.Append($"Hits <b>{enemies}</b> enemy, <b>{allies}</b> friendly | Damage: <b>{damage}</b> | Kills: <b>{kills}</b>");
            text.Append(spell.DescribeExtras(caster, mastery));
            if (resisting > 0) text.Append($"\nChance to resist: {CombatRules.SpellResistChance:P0}{(hits.Count > 1 ? $" ({resisting} of {enemies + allies})" : "")}");
            if (allies > 0) text.Append($"\n<color={UI.MedievalUITheme.HexCrimson}><b>Warning: Friendly Fire!</b></color>");
            return text.ToString();
        }

        private static string DescribeShape(Spell spell)
        {
            switch (spell.Shape)
            {
                case SpellShape.Cross: return "Area: <b>Cross of 5 tiles</b>\n";
                case SpellShape.Square3: return "Area: <b>3x3</b>\n";
                case SpellShape.Ring: return "Area: <b>Ring of 8 tiles</b>\n";
                case SpellShape.Wall: return "Area: <b>Wall of 3 tiles</b> (R: turn)\n";
                case SpellShape.Square5: return "Area: <b>5x5</b>\n";
                case SpellShape.Battlefield: return spell.Id == SpellId.Armageddon ? "Area: <b>Whole battlefield</b>, rocks in the middle\n"
                    : spell.Id == SpellId.WordOfLight ? "Area: <b>All undead, demons and orcs</b>\n" : "Area: <b>Everybody except undead and demons</b>\n";
                case SpellShape.Chain: return $"Jumps to up to <b>{CombatRules.ChainLightningHops}</b> more stacks\n";
                default: return "";
            }
        }

        private void CastSelectedSpell(ITimelineParticipant caster, SpellAim aim)
        {
            Spell spell = _selectedSpell;
            IsBusy = true;
            InvalidateSecondaryRangeCache();
            CancelSpellTargeting();

            var net = Network.GameNetManager.Instance;
            if (net != null && net.IsConnected)
            {
                net.BroadcastBattleAction(new Network.NetBattleActionData
                {
                    actionType = Network.NetBattleActionType.CastSpell,
                    unitPos = caster is CreatureStack stack ? stack.GridPosition : Vector2Int.zero,
                    targetPos = aim.target != null ? aim.target.GridPosition : aim.tile,
                    attackFromPos = spell.EffectKind == SpellEffectKind.Teleportation ? aim.tile // Where it takes the target
                        : aim.isTurned ? Vector2Int.up : Vector2Int.zero,                        // Direction of a wall
                    spellName = spell.SpellName
                });
            }
            StartCast(caster, spell, aim);
        }

        /// <summary>
        /// Reads back the aim that CastSelectedSpell sent.
        /// </summary>
        private SpellAim FindRemoteAim(Spell spell, Network.NetBattleActionData action)
        {
            CreatureStack target = spell.IsAreaOfEffect ? null : _gridManager.GetVisibleCreatureAt(action.targetPos, action.sourcePlayerIndex);
            bool isTeleportation = spell.EffectKind == SpellEffectKind.Teleportation;
            return new SpellAim(target, isTeleportation ? action.attackFromPos : action.targetPos, !isTeleportation && action.attackFromPos != Vector2Int.zero);
        }

        private bool IsValidRemoteAim(ITimelineParticipant caster, Spell spell, in SpellAim aim)
        {
            if (spell.IsAreaOfEffect) return _gridManager.GetTileAt(aim.tile) != null && spell.CanCastAt(caster, aim);
            if (aim.target == null || aim.target.IsHero || !spell.CanTarget(caster, aim.target) || !spell.CanAffect(caster, aim.target)) return false;
            return spell.EffectKind != SpellEffectKind.Teleportation || aim.target.CanTeleportTo(aim.tile, caster.PlayerIndex);
        }

        private void StartCast(ITimelineParticipant caster, Spell spell, SpellAim aim)
        {
            if (caster is Heroes.Hero hero) StartCoroutine(hero.CastSpellCoroutine(spell, aim, EndTurn));
            else if (caster is CreatureStack stack) StartCoroutine(stack.CastSpellCoroutine(spell, aim, EndTurn));
        }
    }
}
