using System;
using System.Collections.Generic;
using HommClone.Creatures;
using HommClone.Heroes;
using HommClone.Spells;
using HommClone.World;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HommClone.UI
{
    /// <summary>
    /// A troop as a page shows it: the count may be an estimate, and the hero is only set when their bonuses may be known.
    /// </summary>
    public sealed class TroopEntry
    {
        public int Place;
        public CreatureData Creature;
        public string Count;
        public HeroData Hero;
    }

    /// <summary>
    /// The page of one troop, with the creature on the meadow. The arrows go through the army it belongs to.
    /// </summary>
    public sealed class CreatureInfoUI : BookScreen
    {
        private const int SpellPlaces = 5;

        public static CreatureInfoUI Instance { get; private set; }

        private readonly List<TroopEntry> _troops = new List<TroopEntry>();
        private int _index;
        private Action _closed;

        protected override CommandWheelIcon LowerLeftIcon => CommandWheelIcon.Book;
        protected override CommandWheelIcon LowerRightIcon => CommandWheelIcon.Helmet;

        public static CreatureInfoUI GetOrCreateInstance()
        {
            if (Instance == null) Instance = new GameObject("CreatureInfoUI_Manager").AddComponent<CreatureInfoUI>();
            return Instance;
        }

        private void Awake()
        {
            BuildScreen(89); // Below the resource bar
            Wheel.Describe = DescribeButton;
            Wheel.Door.Clicked += Leave;
            Wheel.Previous.Clicked += () => ShowNeighbour(-1);
            Wheel.Next.Clicked += () => ShowNeighbour(1);
            Wheel.LowerRight.Clicked += Leave;
            Wheel.LowerLeft.SetUsable(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <param name="closed">Called when the page is left, to go back to where it was opened.</param>
        public void Show(List<TroopEntry> troops, int index, Action closed)
        {
            _troops.Clear();
            _troops.AddRange(troops);
            _closed = closed;
            Open();
            Wheel.Previous.SetUsable(_troops.Count > 1);
            Wheel.Next.SetUsable(_troops.Count > 1);
            Wheel.LowerRight.SetUsable(closed != null);
            ShowTroop(index);
        }

        private void Leave()
        {
            Close();
            Action closed = _closed;
            _closed = null;
            closed?.Invoke();
        }

        private void ShowNeighbour(int step) => ShowTroop((_index + step + _troops.Count) % _troops.Count);

        private void Update()
        {
            if (!IsOpen || HasJustOpened || Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame || MedievalUITheme.WasEscapeConsumedThisFrame) return;
            MedievalUITheme.ConsumeEscapeThisFrame();
            Leave();
        }

        private string DescribeButton(CommandWheelButton button)
        {
            if (button == Wheel.Door) return $"{Bold("Close")}  {Muted("[Esc]")}\n{(_closed != null ? "Back to the hero." : "Back to the map.")}";
            if (button == Wheel.LowerRight) return _closed != null ? $"{Bold("Hero")}\nBack to the hero." : null;
            if (button == Wheel.LowerLeft) return null;
            return _troops.Count > 1 ? Bold(button == Wheel.Previous ? "Previous troop" : "Next troop") : $"{Bold("Other troops")}\nThere is no other troop to show.";
        }

        // --- Page ---

        private void ShowTroop(int index)
        {
            _index = index;
            TroopEntry troop = _troops[index];
            Stage.ShowCreature(troop.Creature);
            ClearPage("Creature Info");
            AddHeader(troop);
            AddAttributes(troop);

            List<CreatureSpellEntry> spells = BestiaryUI.ResolveCreatureSpellEntries(troop.Creature);
            const float abilitiesY = SecondSection + 206f;
            const float spellsHeight = 146f;
            float abilitiesHeight = PageBottom - abilitiesY - (spells.Count > 0 ? spellsHeight + 10f : 0f);
            AddAbilities(troop.Creature, abilitiesY, abilitiesHeight);
            if (spells.Count > 0) AddSpells(spells, PageBottom - spellsHeight, spellsHeight);
        }

        private void AddHeader(TroopEntry troop)
        {
            CreatureData creature = troop.Creature;
            RectTransform section = AddSection("Header", FirstSection, HeaderHeight);
            Image frame = BookParts.Picture(section, "PortraitFrame", 13f, 13f, 174f, 174f, BookArt.Slot);
            frame.type = Image.Type.Sliced;
            BookParts.Picture(frame.transform, "Portrait", 5f, 5f, 164f, 164f, MedievalUITheme.LoadRealCreaturePortrait(creature));
            int rank = MedievalUITheme.GetUpgradeRank(creature);

            void Line(float y, string text, float size) =>
                BookParts.Text(section, "Line", 203f, y, SectionWidth - 219f, 32f, text, size, BookParts.Heading, TextAlignmentOptions.MidlineLeft).fontStyle = FontStyles.Italic;
            Line(14f, $"<b>{creature.CreatureName}</b>", 25f);
            Line(46f, rank > 0 ? $"Tier {creature.Tier}, upgraded" : $"Tier {creature.Tier}", 21f);
            Line(76f, $"Town: {creature.FactionType}", 21f);
            Line(152f, $"Quantity: <color=#FFFFFF><b>{troop.Count}</b></color>", 21f);
        }

        /// <summary>
        /// Values that the hero raises are green, as in battle.
        /// </summary>
        private void AddAttributes(TroopEntry troop)
        {
            CreatureData creature = troop.Creature;
            HeroBattleModifiers bonus = HeroBattleModifiers.FromHero(troop.Hero);
            RectTransform section = AddSection("Attributes", SecondSection, 196f);
            BookParts.Title(section, "Attributes");
            void Row(int column, int row, Sprite icon, string label, string value, int gain = 0) =>
                BookParts.Row(section, column == 0 ? 18f : 262f, 44f + row * 28f, 216f, icon, label, value, gain > 0 ? BookParts.Better : gain < 0 ? BookParts.Worse : Color.white);

            Row(0, 0, MedievalUITheme.IconStatAttack, "Attack", (creature.Attack + bonus.attackBonus).ToString(), bonus.attackBonus);
            Row(0, 1, MedievalUITheme.IconStatDefense, "Defense", (creature.Defense + bonus.defenseBonus).ToString(), bonus.defenseBonus);
            Row(0, 2, CommandWheelArt.GetIcon(CommandWheelIcon.Swords, true), "Damage", creature.MinDamage == creature.MaxDamage ? creature.MinDamage.ToString() : $"{creature.MinDamage} - {creature.MaxDamage}");
            Row(0, 3, BookArt.Heart, "Hit points", creature.MaxHealth.ToString());
            Row(0, 4, BookArt.Arrows, "Shots", creature.IsRanged ? creature.MaxAmmo.ToString() : "None");
            Row(1, 0, MedievalUITheme.IconStatMorale, "Morale", bonus.moraleBonus.ToString(), bonus.moraleBonus);
            Row(1, 1, MedievalUITheme.IconStatLuck, "Luck", bonus.luckBonus.ToString(), bonus.luckBonus);
            Row(1, 2, MedievalUITheme.IconMovement, "Speed", creature.Speed.ToString());
            Row(1, 3, CommandWheelArt.GetIcon(CommandWheelIcon.Hourglass, true), "Initiative", creature.Initiative.ToString());
            Row(1, 4, MedievalUITheme.IconGems, "Mana", creature.MaxMana > 0 ? creature.MaxMana.ToString() : "None");
        }

        private void AddAbilities(CreatureData creature, float y, float height)
        {
            RectTransform section = AddSection("Abilities", y, height);
            BookParts.Title(section, "Abilities");

            RectTransform window = BookParts.Group(section, "Window", 16f, 44f, SectionWidth - 32f, height - 58f);
            var catcher = window.gameObject.AddComponent<Image>();
            catcher.color = Color.clear;
            window.gameObject.AddComponent<RectMask2D>();
            string text = BestiaryUI.DescribeAbilities(creature);
            TextMeshProUGUI label = BookParts.Text(window, "Text", 0f, 0f, SectionWidth - 56f, 0f, text.Length > 0 ? text : "None", 18f, MedievalUITheme.IvoryLight, TextAlignmentOptions.TopLeft);
            label.textWrappingMode = TextWrappingModes.Normal;
            label.paragraphSpacing = 18f;
            float textHeight = label.GetPreferredValues(label.text, SectionWidth - 56f, 0f).y;
            label.rectTransform.sizeDelta = new Vector2(SectionWidth - 56f, textHeight);
            if (textHeight <= window.sizeDelta.y) return;

            var scroll = window.gameObject.AddComponent<ScrollRect>();
            scroll.content = label.rectTransform;
            scroll.viewport = window;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 28f;

            Image track = BookParts.Picture(section, "Scrollbar", SectionWidth - 34f, 44f, 20f, height - 58f, BookArt.Slot);
            track.type = Image.Type.Sliced;
            track.preserveAspect = false;
            track.raycastTarget = true;
            var bar = track.gameObject.AddComponent<Scrollbar>();
            Image handle = BookParts.Picture(track.transform, "Handle", 0f, 0f, 0f, 0f, null);
            handle.color = new Color(0.72f, 0.52f, 0.26f);
            handle.raycastTarget = true;
            bar.handleRect = handle.rectTransform;
            handle.rectTransform.offsetMin = new Vector2(5f, 5f);
            handle.rectTransform.offsetMax = new Vector2(-5f, -5f);
            bar.targetGraphic = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = bar;
        }

        private void AddSpells(List<CreatureSpellEntry> spells, float y, float height)
        {
            RectTransform section = AddSection("Spells", y, height);
            BookParts.Title(section, "Spells");
            float size = Mathf.Min(88f, (SectionWidth - 30f) / Mathf.Max(SpellPlaces, spells.Count));
            int places = Mathf.Max(SpellPlaces, spells.Count);
            float left = (SectionWidth - places * size) * 0.5f;
            for (int i = 0; i < places; i++)
            {
                BookSlot slot = AddSlot(section, $"Spell{i + 1}", left + i * size, 44f, size);
                if (i >= spells.Count) continue;
                Spell spell = spells[i].spell;
                slot.Show(BattleUIManager.GetSpellGrimoireIcon(spell), 7f);
                slot.Tip = $"{Bold(spell.SpellName)}  {Muted(spells[i].mastery.ToString())}\n{spell.Description}\n{Muted($"{spell.School} magic, {spell.ManaCost} mana")}";
            }
        }
    }
}
