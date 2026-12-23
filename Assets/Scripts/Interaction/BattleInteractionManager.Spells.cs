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
        private const int MaxListedHits = 6;

        private bool _isWallTurned;

        private static SpellMastery ResolveActiveSpellMastery(ITimelineParticipant activeUnit, Spell spell)
        {
            if (activeUnit is Heroes.Hero hero) return hero.ResolveMasteryForSpell(spell);
            return activeUnit is CreatureStack stack ? stack.GetMasteryForSpell(spell) : SpellMastery.None;
        }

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
                target = FindHoveredStack(ray, activeUnit.PlayerIndex);
                if (target == null || target.IsDead || target.IsHero) return;
                if (!spell.CanAffect(target))
                {
                    ShowSpellTooltip($"<color={UI.MedievalUITheme.HexGold}><b>{target.Name}</b></color>\n<color={UI.MedievalUITheme.HexCrimson}>Immune to {(target.IsImmuneToMagic ? "Magic" : spell.SpellName)}</color>");
                    return;
                }
                if ((target.PlayerIndex == activeUnit.PlayerIndex) != (spell.Type == SpellType.Buff)) return;
                tile = target.GridPosition;
            }

            SpellMastery mastery = ResolveActiveSpellMastery(activeUnit, spell);
            string tooltip = $"<color={UI.MedievalUITheme.HexGold}><b>Cast {spell.SpellName}</b></color> <color={UI.MedievalUITheme.HexMuted}>({Spell.Describe(mastery)})</color>\n";
            _hasActiveHighlights = true;
            if (spell is DestructiveSpell destructive)
            {
                List<SpellHit> hits = destructive.FindHits(activeUnit, target, tile, _isWallTurned, mastery, activeUnit.PlayerIndex);
                ShowSpellArea(destructive, tile, hits, activeUnit.PlayerIndex);
                tooltip += DescribeHits(destructive, hits, activeUnit, mastery);
            }
            else
            {
                if (target != null) PaintStack(target, spell.Type == SpellType.Buff ? BuffTargetColor : CurseTargetColor);
                tooltip += spell.DescribeEffect(activeUnit, target, mastery);
                if (target != null && target.CanResistSpell(spell)) tooltip += $"\nChance to resist: {CombatRules.SpellResistChance:P0}";
            }
            ShowSpellTooltip(tooltip);

            if (Mouse.current.leftButton.wasPressedThisFrame) CastSelectedSpell(activeUnit, target, tile);
        }

        private void ShowSpellTooltip(string text)
        {
            if (_uiManager != null) _uiManager.ShowHoverTooltip(Mouse.current.position.ReadValue(), text);
        }

        /// <summary>
        /// Paints the tiles a spell covers, then everybody it hits.
        /// </summary>
        private void ShowSpellArea(DestructiveSpell spell, Vector2Int centre, List<SpellHit> hits, int casterIndex)
        {
            if (spell.IsAreaOfEffect)
            {
                bool isGlobal = spell.Shape == SpellShape.Battlefield;
                int radius = CombatRules.GetSpellRadius(spell.Shape);
                RectInt area = isGlobal
                    ? new RectInt(0, 0, _gridManager.Width, _gridManager.Height)
                    : new RectInt(centre.x - radius, centre.y - radius, 2 * radius + 1, 2 * radius + 1);
                foreach (Vector2Int position in area.allPositionsWithin)
                {
                    if (!CombatRules.IsTileInSpellArea(spell.Shape, _isWallTurned, centre, position)) continue;
                    bool isUnderRocks = isGlobal && CombatRules.IsUnderRocks(_gridManager.Width, _gridManager.Height, position, false);
                    PaintTile(position, isUnderRocks ? SpellRockColor : SpellAreaColor);
                }
            }
            foreach (SpellHit hit in hits)
            {
                PaintStack(hit.stack, hit.TotalDamage <= 0 ? SpellImmuneColor : hit.stack.PlayerIndex == casterIndex ? SpellAllyColor : SpellEnemyColor);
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
        public static string DescribeHits(DestructiveSpell spell, List<SpellHit> hits, ITimelineParticipant caster, SpellMastery mastery)
        {
            var text = new StringBuilder(DescribeShape(spell.Shape));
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
                    if (hit.TotalDamage <= 0) text.Append("immune\n");
                    else text.Append($"<b>{hit.TotalDamage}</b> dmg{(hit.rockDamage > 0 ? $" ({hit.rockDamage} from rocks)" : "")}, kills <color=#FF4444><b>{casualties}</b></color>\n");
                }
                if (hit.TotalDamage <= 0) continue;
                if (hit.stack.PlayerIndex == caster.PlayerIndex) allies++;
                else enemies++;
                damage += hit.TotalDamage;
                kills += casualties;
                if (hit.damage > 0 && hit.stack.CanResistSpell(spell)) resisting++;
            }

            if (hits.Count == 0) text.Append($"<color={UI.MedievalUITheme.HexMuted}>Nobody in the area</color>");
            else if (hits.Count == 1) text.Length--; // The line of the only stack says it all
            else text.Append($"Hits <b>{enemies}</b> enemy, <b>{allies}</b> friendly | Damage: <b>{damage}</b> | Kills: <b>{kills}</b>");
            text.Append(spell.DescribeExtras(caster, mastery));
            if (resisting > 0) text.Append($"\nChance to resist: {CombatRules.SpellResistChance:P0}{(hits.Count > 1 ? $" ({resisting} of {enemies + allies})" : "")}");
            if (allies > 0) text.Append($"\n<color={UI.MedievalUITheme.HexCrimson}><b>Warning: Friendly Fire!</b></color>");
            return text.ToString();
        }

        private static string DescribeShape(SpellShape shape)
        {
            switch (shape)
            {
                case SpellShape.Cross: return "Area: <b>Cross of 5 tiles</b>\n";
                case SpellShape.Square3: return "Area: <b>3x3</b>\n";
                case SpellShape.Ring: return "Area: <b>Ring of 8 tiles</b>\n";
                case SpellShape.Wall: return "Area: <b>Wall of 3 tiles</b> (R: turn)\n";
                case SpellShape.Square5: return "Area: <b>5x5</b>\n";
                case SpellShape.Battlefield: return "Area: <b>Whole battlefield</b>, rocks in the middle\n";
                case SpellShape.Chain: return $"Jumps to up to <b>{CombatRules.ChainLightningHops}</b> more stacks\n";
                default: return "";
            }
        }

        private void CastSelectedSpell(ITimelineParticipant caster, CreatureStack target, Vector2Int tile)
        {
            Spell spell = _selectedSpell;
            bool isTurned = spell.Shape == SpellShape.Wall && _isWallTurned;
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
                    targetPos = tile,
                    attackFromPos = isTurned ? Vector2Int.up : Vector2Int.zero, // Direction of a turned wall
                    spellName = spell.SpellName
                });
            }
            StartCast(caster, spell, target, tile, isTurned);
        }

        private void StartCast(ITimelineParticipant caster, Spell spell, CreatureStack target, Vector2Int tile, bool isTurned)
        {
            bool isAtTile = spell != null && spell.IsAreaOfEffect;
            if (caster is Heroes.Hero hero)
            {
                StartCoroutine(isAtTile ? hero.CastSpellAtTileCoroutine(spell, tile, isTurned, EndTurn) : hero.CastSpellCoroutine(spell, target, EndTurn));
            }
            else if (caster is CreatureStack stack)
            {
                StartCoroutine(isAtTile ? stack.CastSpellAtTileCoroutine(spell, tile, isTurned, EndTurn) : stack.CastSpellCoroutine(spell, target, EndTurn));
            }
        }
    }
}
