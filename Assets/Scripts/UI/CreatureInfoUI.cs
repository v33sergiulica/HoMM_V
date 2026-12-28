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
        public string CountLabel = "Quantity";
        public string Note;
        public HeroData Hero;
        public CreatureStack Stack; // In battle: its present values are shown, whatever changed them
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
            BuildScreen();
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

        /// <summary>
        /// Closes the page without going back to where it was opened.
        /// </summary>
        public void HideWindow()
        {
            _closed = null;
            if (IsOpen) Close();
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
            if (button == Wheel.Door) return $"{Bold("Close")}  {Muted("[Esc]")}\n{(_closed != null ? "Back to the hero." : $"Back to the {PlaceBehind}.")}";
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
            float abilitiesY = SecondSection + 206f;
            if (troop.Stack != null) abilitiesY += AddStatus(troop.Stack, abilitiesY);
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
            if (troop.Note != null) BookParts.FitLine(BookParts.Text(section, "Note", 203f, 112f, SectionWidth - 219f, 28f, troop.Note, 18f, BookParts.Label, TextAlignmentOptions.MidlineLeft));
            Line(152f, $"{troop.CountLabel}: <color=#FFFFFF><b>{troop.Count}</b></color>", 21f);
        }

        /// <summary>
        /// Values that something raises, such as the hero or a spell, are green, and red if they are lower than usual.
        /// </summary>
        private void AddAttributes(TroopEntry troop)
        {
            CreatureData creature = troop.Creature;
            CreatureStack stack = troop.Stack;
            HeroBattleModifiers bonus = HeroBattleModifiers.FromHero(troop.Hero);
            RectTransform section = AddSection("Attributes", SecondSection, 196f);
            BookParts.Title(section, "Attributes");
            void Row(int column, int row, Sprite icon, string label, string value, float gain = 0f) =>
                BookParts.Row(section, column == 0 ? 18f : 262f, 44f + row * 28f, 216f, icon, label, value, gain > 0.05f ? BookParts.Better : gain < -0.05f ? BookParts.Worse : Color.white);
            void Stat(int column, int row, Sprite icon, string label, float value, float usual) => Row(column, row, icon, label, value.ToString("0.#"), value - usual);

            Stat(0, 0, MedievalUITheme.IconStatAttack, "Attack", stack != null ? stack.Attack : creature.Attack + bonus.attackBonus, creature.Attack);
            Stat(0, 1, MedievalUITheme.IconStatDefense, "Defense", stack != null ? stack.Defense : creature.Defense + bonus.defenseBonus, creature.Defense);
            int minDamage = stack != null ? stack.CurrentMinDamage : creature.MinDamage;
            int maxDamage = stack != null ? stack.CurrentMaxDamage : creature.MaxDamage;
            Row(0, 2, CommandWheelArt.GetIcon(CommandWheelIcon.Swords, true), "Damage", minDamage == maxDamage ? minDamage.ToString() : $"{minDamage} - {maxDamage}",
                minDamage + maxDamage - creature.MinDamage - creature.MaxDamage);
            if (stack != null) Row(0, 3, BookArt.Heart, "Hit points", $"{stack.CurrentHealth} / {stack.MaxHealth}", stack.CurrentHealth < stack.MaxHealth ? -1f : stack.MaxHealth - creature.MaxHealth);
            else Row(0, 3, BookArt.Heart, "Hit points", creature.MaxHealth.ToString());
            string shots = !creature.IsRanged ? "None" : stack == null ? creature.MaxAmmo.ToString() : $"{stack.CurrentAmmo} / {creature.MaxAmmo}";
            Row(0, 4, BookArt.Arrows, "Shots", shots, stack != null && creature.IsRanged && stack.CurrentAmmo == 0 ? -1f : 0f);

            Stat(1, 0, MedievalUITheme.IconStatMorale, "Morale", stack != null ? stack.Morale : bonus.moraleBonus, 0f);
            Stat(1, 1, MedievalUITheme.IconStatLuck, "Luck", stack != null ? stack.Luck : bonus.luckBonus, 0f);
            Stat(1, 2, MedievalUITheme.IconMovement, "Speed", stack != null ? stack.Speed : creature.Speed, creature.Speed);
            Stat(1, 3, CommandWheelArt.GetIcon(CommandWheelIcon.Hourglass, true), "Initiative", stack != null ? stack.Initiative : creature.Initiative, creature.Initiative);
            string mana = creature.MaxMana <= 0 ? "None" : stack == null ? creature.MaxMana.ToString() : $"{stack.CurrentMana} / {stack.MaxMana}";
            Row(1, 4, MedievalUITheme.IconGems, "Mana", mana);
        }

        /// <summary>
        /// What is going on with a stack in battle: magic, wounds and what it did this round. Returns the height it took.
        /// </summary>
        private float AddStatus(CreatureStack stack, float y)
        {
            var parts = new List<string>();
            foreach (ActiveStatusEffect effect in stack.ActiveEffects)
            {
                if (!string.IsNullOrEmpty(effect.effectName)) parts.Add($"<color={MedievalUITheme.HexAzure}>{effect.effectName}{effect.DescribeStrength()}</color> ({effect.TimeLeft})");
            }
            if (stack.LastAction == CreatureStack.StackLastActionType.Defend) parts.Add("Defending");
            if (stack.HasRetaliatedThisRound) parts.Add("Has retaliated");
            if (stack.Data.IsRanged && stack.IsBlocked()) parts.Add("Cannot shoot, an enemy is too close");
            if (parts.Count == 0) return 0f;

            const float width = SectionWidth - 40f;
            TextMeshProUGUI label = BookParts.Text(Page, "Text", 0f, 0f, width, 0f, string.Join(",  ", parts), 18f, MedievalUITheme.IvoryLight, TextAlignmentOptions.TopLeft);
            label.textWrappingMode = TextWrappingModes.Normal;
            float textHeight = label.GetPreferredValues(label.text, width, 0f).y;
            float height = textHeight + 56f;
            RectTransform section = AddSection("Status", y, height);
            BookParts.Title(section, "Current Status");
            label.transform.SetParent(section, false);
            BookParts.Place(label.rectTransform, 20f, 42f, width, textHeight);
            return height + 10f;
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
