using System.Collections;
using System.Collections.Generic;
using HommClone.Creatures;
using HommClone.Heroes;
using HommClone.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HommClone.World
{
    public enum HeroPage { Army, Inventory, Skills, Perks, Biography }

    /// <summary>
    /// The full-screen page of a hero, with tabs on its left edge. Of an enemy it shows only what may be known.
    /// </summary>
    public partial class HeroCharacterSheetUI : BookScreen
    {
        private const int ArmySlots = 7;
        private const float TabSize = 88f;
        private const float TabX = 14f;
        private const float SelectedTabShift = 8f;

        public static HeroCharacterSheetUI Instance { get; private set; }

        private static readonly (HeroPage page, string title)[] Tabs =
        {
            (HeroPage.Army, "Army and Stats"), (HeroPage.Inventory, "Inventory"), (HeroPage.Skills, "Skills"),
            (HeroPage.Perks, "Perks and Abilities"), (HeroPage.Biography, "Biography")
        };

        private readonly Dictionary<HeroPage, BookSlot> _tabs = new Dictionary<HeroPage, BookSlot>();
        private readonly List<HeroData> _heroes = new List<HeroData>();
        private readonly List<TroopEntry> _troops = new List<TroopEntry>();
        private HeroData _hero;
        private HeroData _heroOnStage;
        private HeroPage _page;
        private bool _isEnemy;
        private bool _isSecretive;    // An enemy whose belongings and skills nobody knows
        private List<Hero> _fighters; // In battle: the heroes who take part
        private Hero _fighter;        // The one on the page
        private bool _wasTreeOpen;

        protected override CommandWheelIcon LowerLeftIcon => CommandWheelIcon.Horse;
        protected override CommandWheelIcon LowerRightIcon => CommandWheelIcon.Map;

        /// <summary>
        /// Draws the pictures and the meadow in small steps after the map has loaded, so that the page opens at once.
        /// </summary>
        public static IEnumerator Prepare()
        {
            BookLandscape.Prepare();
            yield return null;
            _ = BookArt.Knight;
            yield return null;
            _ = ParchmentArt.Section;
            _ = ParchmentArt.Leather;
            yield return null;
            _ = CommandWheelArt.RoundPlate;
            yield return null;
            foreach ((HeroPage page, _) in Tabs)
            {
                GetTabIcon(page);
                yield return null;
            }
            while (!BookLandscape.IsPrepared) yield return null;
            if (Instance != null && Instance.IsOpen) yield break; // Opened in the meantime
            BookStage.GetOrCreate().Hide();
            yield return null;
            GetOrCreateInstance();
        }

        public static HeroCharacterSheetUI GetOrCreateInstance()
        {
            if (Instance == null) Instance = FindFirstObjectByType<HeroCharacterSheetUI>();
            if (Instance == null) Instance = new GameObject("HeroCharacterSheetUI_Manager").AddComponent<HeroCharacterSheetUI>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildScreen();
            Wheel.Describe = DescribeButton;
            Wheel.Door.Clicked += HideWindow;
            Wheel.Previous.Clicked += () => ShowNeighbour(-1);
            Wheel.Next.Clicked += () => ShowNeighbour(1);
            Wheel.LowerLeft.Clicked += OpenAdventureSkills;
            Wheel.LowerRight.Clicked += FindOnMap;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        protected override void CreateBehindPage(Transform canvas)
        {
            for (int i = 0; i < Tabs.Length; i++)
            {
                HeroPage page = Tabs[i].page;
                BookSlot tab = BookSlot.Create(canvas, $"Tab{page}", TabX, 172f + i * 106f, TabSize, BookArt.Tab);
                tab.GetComponent<Image>().type = Image.Type.Simple;
                tab.Show(GetTabIcon(page), 21f);
                tab.Tip = Bold(Tabs[i].title);
                tab.Clicked = () => ShowPage(page);
                tab.HoverChanged += (slot, isHovered) =>
                {
                    HideTip();
                    if (isHovered) ShowTip(slot, slot.Tip);
                };
                _tabs[page] = tab;
            }
        }

        private static Sprite GetTabIcon(HeroPage page) => page switch
        {
            HeroPage.Army => CommandWheelArt.GetIcon(CommandWheelIcon.Shield, true),
            HeroPage.Inventory => MedievalUITheme.IconTreasureChest,
            HeroPage.Skills => CommandWheelArt.GetIcon(CommandWheelIcon.Swords, true),
            HeroPage.Perks => CommandWheelArt.GetIcon(CommandWheelIcon.Ability, true),
            _ => CommandWheelArt.GetIcon(CommandWheelIcon.Helmet, true)
        };

        // --- Opening and closing ---

        public void ShowWindow(HeroData hero) => ShowWindow(hero, HeroPage.Army);

        /// <summary>
        /// Shows a hero in battle, with their present mana and what is left of their army. Nothing can be changed there.
        /// </summary>
        public void ShowInBattle(List<Hero> fighters, Hero hero)
        {
            _fighters = fighters.FindAll(fighter => fighter.Data != null);
            ShowWindow(hero.Data);
        }

        public void ShowWindow(HeroData hero, HeroPage page)
        {
            if (hero == null) return;
            if (_fighters == null && (hero.army == null || hero.army.Count == 0)) GameDataManager.GetOrCreateInstance().InitializeStarterArmies();
            _hero = hero;
            CollectHeroes();
            Open();
            SetCovered(false);
            if (_heroOnStage != hero)
            {
                Stage.ShowHero(hero);
                _heroOnStage = hero;
            }
            Wheel.Previous.SetUsable(_heroes.Count > 1);
            Wheel.Next.SetUsable(_heroes.Count > 1);
            Wheel.LowerLeft.SetUsable(!_isEnemy && _fighter == null);
            Wheel.LowerRight.SetUsable(_fighter == null);
            _isSecretive = _isEnemy && (_fighter == null || !BattleUIManager.IsFighting); // Once they fight there is nothing left to hide
            _tabs[HeroPage.Inventory].gameObject.SetActive(!_isSecretive);
            _tabs[HeroPage.Perks].gameObject.SetActive(!_isSecretive);
            ShowPage(_isSecretive && (page == HeroPage.Inventory || page == HeroPage.Perks) ? HeroPage.Army : page);
        }

        public void HideWindow()
        {
            if (!IsOpen) return;
            _heroOnStage = null;
            Close();
        }

        public void ToggleWindow(HeroData hero)
        {
            if (IsOpen) HideWindow();
            else ShowWindow(hero);
        }

        /// <summary>
        /// The arrows go through the heroes of the player, or those in the battle; everyone else's hero is an enemy.
        /// </summary>
        private void CollectHeroes()
        {
            _heroes.Clear();
            _fighter = _fighters?.Find(fighter => fighter.Data == _hero);
            if (_fighter != null)
            {
                int viewer = BattleUIManager.Viewer;
                _heroes.AddRange(_fighters.ConvertAll(fighter => fighter.Data));
                _isEnemy = _fighter.PlayerIndex != viewer;
                CollectTroops(_fighters.Find(fighter => fighter.PlayerIndex == viewer)?.Data);
                return;
            }
            HeroData active = GameDataManager.GetOrCreateInstance().GetActiveHero();
            if (WorldMapManager.Instance != null) _heroes.AddRange(WorldMapManager.Instance.GetOwnHeroes());
            else if (active != null) _heroes.Add(active);
            _isEnemy = _heroes.Count > 0 && !_heroes.Contains(_hero);
            HeroData observer = _heroes.Contains(active) ? active : _heroes.Count > 0 ? _heroes[0] : null;
            if (_isEnemy) _heroes.Clear();
            CollectTroops(observer);
        }

        /// <summary>
        /// Without scouting the counts of an enemy are only estimates. A hero with stealth shows their strongest troop everywhere.
        /// </summary>
        private void CollectTroops(HeroData observer)
        {
            _troops.Clear();
            if (_fighter != null && BattleUIManager.IsFighting)
            {
                _troops.AddRange(BattleUIManager.CollectTroops(_fighter.PlayerIndex));
                return;
            }
            if (_hero.army == null) return;
            bool isBlurred = _isEnemy && (observer == null || !observer.HasScouting());
            bool isDisguised = isBlurred && _hero.HasStealth();
            CreatureData strongest = null;
            int smallest = int.MaxValue;
            foreach (ArmySlot troop in _hero.army)
            {
                if (troop == null || troop.creatureData == null || troop.count <= 0) continue;
                smallest = Mathf.Min(smallest, troop.count);
                if (strongest == null || troop.creatureData.AIValue > strongest.AIValue) strongest = troop.creatureData;
            }
            for (int place = 0; place < Mathf.Min(ArmySlots, _hero.army.Count); place++)
            {
                ArmySlot troop = _hero.army[place];
                if (troop == null || troop.creatureData == null || troop.count <= 0) continue;
                _troops.Add(new TroopEntry
                {
                    Place = place,
                    Creature = isDisguised ? strongest : troop.creatureData,
                    Count = isDisguised ? smallest.ToString() : isBlurred ? MonsterInspectionUI.GetVagueDescriptor(troop.count) : troop.count.ToString(),
                    Hero = _isEnemy ? null : _hero
                });
            }
        }

        private void ShowNeighbour(int step)
        {
            int index = _heroes.IndexOf(_hero);
            if (index >= 0) ShowWindow(_heroes[(index + step + _heroes.Count) % _heroes.Count], _page);
        }

        private void OpenAdventureSkills() => AdventureSkillTreeUI.GetOrCreateInstance().Show(_hero);

        private void FindOnMap()
        {
            HeroData hero = _hero;
            HideWindow();
            if (WorldMapManager.Instance != null) WorldMapManager.Instance.LookAtHero(hero);
        }

        private void OpenCreature(TroopEntry troop)
        {
            SetCovered(true);
            _heroOnStage = null;
            CreatureInfoUI.GetOrCreateInstance().Show(_troops, _troops.IndexOf(troop), () => ShowWindow(_hero, _page));
        }

        private void Update()
        {
            if (!IsOpen) return;
            bool isTreeOpen = AdventureSkillTreeUI.Instance != null && AdventureSkillTreeUI.Instance.IsOpen;
            if (_wasTreeOpen && !isTreeOpen) ShowPage(_page); // Something may have been learned
            _wasTreeOpen = isTreeOpen;

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || isTreeOpen || HasJustOpened || MedievalUITheme.WasEscapeConsumedThisFrame) return;
            if (CreatureInfoUI.Instance != null && CreatureInfoUI.Instance.IsOpen) return;
            bool isHelpKey = keyboard.hKey.wasPressedThisFrame && !Turns.TurnManager.IsAnyInputFieldFocused();
            if (!keyboard.escapeKey.wasPressedThisFrame && !isHelpKey) return;
            MedievalUITheme.ConsumeEscapeThisFrame();
            HideWindow();
        }

        private string DescribeButton(CommandWheelButton button)
        {
            if (button == Wheel.Door) return $"{Bold("Close")}  {Muted(_fighter != null ? "[Esc]" : "[H]")}\nBack to the {PlaceBehind}.";
            if (_fighter != null && (button == Wheel.LowerRight || button == Wheel.LowerLeft)) return null;
            if (button == Wheel.LowerRight) return $"{Bold("Find on the map")}\nCloses the page and looks at the hero.";
            if (button == Wheel.LowerLeft)
            {
                if (_isEnemy) return $"{Bold("Adventure skills")}\nThose of an enemy are a secret.";
                return $"{Bold("Adventure skills")}\nMovement, path finding, scouting and stealth.\n{_hero.adventureSkillTokens} to choose.";
            }
            return _heroes.Count > 1 ? Bold(button == Wheel.Previous ? "Previous hero" : "Next hero") : $"{Bold("Other heroes")}\nThere is no other hero to show.";
        }

        // --- Page ---

        private void ShowPage(HeroPage page)
        {
            _page = page;
            Wheel.LowerLeft.SetBadge(!_isEnemy && _fighter == null && _hero.adventureSkillTokens > 0 ? _hero.adventureSkillTokens.ToString() : null);
            foreach ((HeroPage tabPage, string title) in Tabs)
            {
                bool isSelected = tabPage == page;
                _tabs[tabPage].SetFrameColor(isSelected ? Color.white : new Color(0.72f, 0.70f, 0.68f));
                RectTransform rect = _tabs[tabPage].Rect;
                rect.anchoredPosition = new Vector2(TabX + (isSelected ? SelectedTabShift : 0f), rect.anchoredPosition.y);
                if (isSelected) ClearPage(title);
            }
            AddHeader();
            switch (page)
            {
                case HeroPage.Army: AddArmyPage(); break;
                case HeroPage.Inventory: AddInventoryPage(); break;
                case HeroPage.Skills: AddSkillsPage(); break;
                case HeroPage.Perks: AddPerksPage(); break;
                default: AddBiographyPage(); break;
            }
        }

        private void AddHeader()
        {
            RectTransform section = AddSection("Header", FirstSection, HeaderHeight);
            Image frame = BookParts.Picture(section, "PortraitFrame", 13f, 13f, 174f, 174f, BookArt.Slot);
            frame.type = Image.Type.Sliced;
            BookParts.Picture(frame.transform, "Portrait", 5f, 5f, 164f, 164f, MedievalUITheme.GetHeroPortraitOrDefault(_hero));

            const float x = 203f;
            const float width = SectionWidth - x - 16f;
            string heroName = MedievalUITheme.SanitizeAscii(_hero.heroName);
            TMPro.TextMeshProUGUI nameText = BookParts.Text(section, "Name", x, 16f, width, 32f, _isEnemy ? $"{heroName} <size=70%><color={MedievalUITheme.HexCrimson}>Enemy</color></size>" : heroName,
                25f, BookParts.Label, TMPro.TextAlignmentOptions.MidlineLeft);
            nameText.fontStyle = TMPro.FontStyles.Italic;
            BookParts.FitLine(nameText);
            BookParts.FitLine(BookParts.Text(section, "Class", x, 47f, width, 32f, $"<b>{HeroStories.GetClassName(_hero.faction)}</b>  <size=72%><color={MedievalUITheme.HexMuted}>{_hero.faction}</color></size>",
                26f, Color.white, TMPro.TextAlignmentOptions.MidlineLeft));
            BookParts.Text(section, "Level", x, 80f, width, 26f, $"Level: {_hero.level}", 20f, BookParts.Label, TMPro.TextAlignmentOptions.MidlineLeft)
                .fontStyle = TMPro.FontStyles.Italic;

            BookParts.Text(section, "Experience", x, 130f, width, 24f, $"Experience: {_hero.currentXP:N0} of {_hero.xpToNextLevel:N0}", 16f, BookParts.Label,
                TMPro.TextAlignmentOptions.MidlineLeft);
            Image track = BookParts.Picture(section, "ExperienceBar", x, 158f, width, 27f, BookArt.Slot);
            track.type = Image.Type.Sliced;
            track.color = new Color(0.8f, 0.8f, 0.8f);
            float share = _hero.xpToNextLevel > 0 ? Mathf.Clamp01((float)_hero.currentXP / _hero.xpToNextLevel) : 0f;
            Image fill = BookParts.Picture(track.transform, "Fill", 5f, 5f, (width - 10f) * share, 17f, null);
            fill.color = new Color(0.20f, 0.62f, 0.12f);
        }
    }
}
