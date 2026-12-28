using System.Collections.Generic;
using HommClone.Artifacts;
using HommClone.Heroes;
using HommClone.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HommClone.World
{
    /// <summary>
    /// What the five tabs of the hero page show below the portrait.
    /// </summary>
    public partial class HeroCharacterSheetUI
    {
        private const int BackpackColumns = 5;
        private const int BackpackPlaces = BackpackColumns * 2;
        private const int PerksPerSkill = 3;

        private int _backpackPage;

        // --- Army and stats ---

        private void AddArmyPage()
        {
            const float statsHeight = 166f;
            RectTransform stats = AddSection("Attributes", SecondSection, statsHeight);
            BookParts.Title(stats, "Attributes");
            bool isFighting = _fighter != null;
            AddStat(stats, 0, 0, MedievalUITheme.IconStatAttack, "Attack", isFighting ? _fighter.Attack : _hero.GetTotalAttack(), _hero.attack);
            AddStat(stats, 0, 1, MedievalUITheme.IconStatDefense, "Defense", isFighting ? _fighter.Defense : _hero.GetTotalDefense(), _hero.defense);
            AddStat(stats, 0, 2, MedievalUITheme.IconStatSpellPower, "Spell power", isFighting ? _fighter.SpellPower : _hero.GetTotalSpellPower(), _hero.spellPower);
            AddStat(stats, 0, 3, MedievalUITheme.IconStatKnowledge, "Knowledge", isFighting ? _fighter.Knowledge : _hero.GetTotalKnowledge(), _hero.knowledge);
            AddStat(stats, 1, 0, MedievalUITheme.IconStatMorale, "Morale", _hero.GetTotalMorale(), 0);
            AddStat(stats, 1, 1, MedievalUITheme.IconStatLuck, "Luck", _hero.GetTotalLuck(), 0);
            BookParts.Row(stats, 262f, 44f + 2 * 28f, 216f, MedievalUITheme.IconGems, "Mana", isFighting ? $"{_fighter.CurrentMana} / {_fighter.MaxMana}" : _hero.GetMaxMana().ToString(), Color.white);
            if (isFighting) BookParts.Row(stats, 262f, 44f + 3 * 28f, 216f, CommandWheelArt.GetIcon(CommandWheelIcon.Hourglass, true), "Initiative", $"{_fighter.Initiative:0.#}", Color.white);
            else BookParts.Row(stats, 262f, 44f + 3 * 28f, 216f, MedievalUITheme.IconMovement, "Movement",
                _isEnemy ? "?" : $"{_hero.currentMovementPoints:0.#} / {_hero.GetEffectiveMaxMovementPoints():0.#}", Color.white);

            const float armyY = SecondSection + statsHeight + 10f;
            const float size = 96f;
            RectTransform army = AddSection("Army", armyY, PageBottom - armyY);
            BookParts.Title(army, "Army", 14f);
            for (int place = 0; place < ArmySlots; place++)
            {
                Vector2 position = BookParts.GetArmyPlace(place, size, 3f, SectionWidth);
                BookSlot slot = AddSlot(army, $"Troop{place + 1}", position.x, position.y + 54f, size);
                int index = _troops.FindIndex(entry => entry.Place == place);
                if (index >= 0) FillTroop(slot, _troops[index]);
            }

            const float machinesY = 54f + size * 2f + 3f + 20f;
            BookParts.Title(army, "War Machines", machinesY);
            var machines = new[] { (BookArt.Ballista, "Ballista"), (BookArt.Tent, "First aid tent"), (BookArt.AmmoCart, "Ammo cart"), (BookArt.Catapult, "Catapult") };
            for (int i = 0; i < machines.Length; i++)
            {
                BookSlot slot = AddSlot(army, machines[i].Item2, BookParts.GetArmyPlace(i, size, 3f, SectionWidth).x, machinesY + 40f, size, BookArt.ClosedSlot);
                slot.Show(machines[i].Item1, 9f).Dim(0.62f);
                slot.Tip = $"{Bold(machines[i].Item2)}\nThis hero does not have one.";
            }
        }

        private static void AddStat(RectTransform section, int column, int row, Sprite icon, string label, int value, int own)
        {
            Color color = value > own ? BookParts.Better : value < own ? BookParts.Worse : Color.white;
            BookParts.Row(section, column == 0 ? 18f : 262f, 44f + row * 28f, 216f, icon, label, value.ToString(), color);
        }

        private void FillTroop(BookSlot slot, TroopEntry troop)
        {
            slot.Show(MedievalUITheme.LoadRealCreaturePortrait(troop.Creature));
            slot.SetCorner(troop.Count);
            int rank = MedievalUITheme.GetUpgradeRank(troop.Creature);
            if (rank > 0) slot.SetBadge(rank == 2 ? MedievalUITheme.IconUpgradeBadgeB : MedievalUITheme.IconUpgradeBadgeA);
            slot.Tip = $"{Bold(troop.Creature.CreatureName)}\n{troop.Count}\n{Muted("Right click shows more")}";
            slot.RightClicked = () => OpenCreature(troop);
        }

        // --- Inventory ---

        private static readonly (ArtifactSlotType type, string name, int column, int row)[] WornPlaces =
        {
            (ArtifactSlotType.RingLeft, "Left ring", 0, 0), (ArtifactSlotType.Head, "Head", 1, 0), (ArtifactSlotType.Neck, "Neck", 2, 0), (ArtifactSlotType.Pocket, "Pocket", 3, 0),
            (ArtifactSlotType.RingRight, "Right ring", 0, 1), (ArtifactSlotType.Body, "Armour", 1, 1), (ArtifactSlotType.LeftHand, "Shield", 2, 1), (ArtifactSlotType.RightHand, "Weapon", 3, 1),
            (ArtifactSlotType.Feet, "Boots", 1, 2), (ArtifactSlotType.Cape, "Cape", 2, 2)
        };

        private void AddInventoryPage()
        {
            const float wornHeight = 372f;
            const float size = 94f;
            RectTransform worn = AddSection("Worn", SecondSection, wornHeight);
            BookParts.Picture(worn, "Knight", 78f, 8f, 340f, 340f, BookArt.Knight);
            foreach ((ArtifactSlotType type, string placeName, int column, int row) in WornPlaces)
            {
                BookSlot slot = AddSlot(worn, placeName, 30f + column * 114f, 14f + row * 106f, size, BookArt.FaintSlot);
                ArtifactData artifact = _hero.GetEquippedInSlot(type);
                if (artifact == null)
                {
                    slot.Tip = $"{Bold(placeName)}\nNothing worn here.";
                    continue;
                }
                FillArtifact(slot, artifact, "Click takes it off", () => _hero.UnequipArtifact(artifact));
            }
            List<ArtifactSetRequirement> sets = _hero.GetActiveSetBonuses();
            string setText = sets.Count > 0 ? "Set: " + string.Join(", ", sets.ConvertAll(set => set.bonusDescription)) : "No set of artifacts is complete";
            TextMeshProUGUI bonus = BookParts.Text(worn, "Sets", 14f, 334f, SectionWidth - 28f, 28f, setText, 15f, sets.Count > 0 ? BookParts.Better : BookParts.Label, TextAlignmentOptions.Center);
            BookParts.FitLine(bonus);

            const float packY = SecondSection + wornHeight + 10f;
            RectTransform pack = AddSection("Backpack", packY, PageBottom - packY);
            BookParts.Title(pack, "Backpack");
            List<ArtifactData> artifacts = _hero.backpack.FindAll(artifact => artifact != null);
            int pages = Mathf.Max(1, Mathf.CeilToInt(artifacts.Count / (float)BackpackPlaces));
            _backpackPage = Mathf.Clamp(_backpackPage, 0, pages - 1);
            AddTurnButton(pack, "PreviousArtifacts", 12f, MedievalUITheme.IconChevronLeft, _backpackPage > 0, -1);
            AddTurnButton(pack, "NextArtifacts", SectionWidth - 46f, MedievalUITheme.IconChevronRight, _backpackPage < pages - 1, 1);
            for (int i = 0; i < BackpackPlaces; i++)
            {
                BookSlot slot = AddSlot(pack, $"Pack{i + 1}", 13f + i % BackpackColumns * size, 46f + i / BackpackColumns * size, size, BookArt.FaintSlot);
                int index = _backpackPage * BackpackPlaces + i;
                if (index >= artifacts.Count) continue;
                ArtifactData artifact = artifacts[index];
                FillArtifact(slot, artifact, "Click puts it on", () => _hero.EquipArtifact(artifact));
            }
        }

        private void AddTurnButton(RectTransform section, string buttonName, float x, Sprite icon, bool isUsable, int step)
        {
            BookSlot button = AddSlot(section, buttonName, x, 7f, 34f);
            button.Show(icon, 8f);
            if (!isUsable)
            {
                button.Dim(0.5f);
                return;
            }
            button.Clicked = () =>
            {
                _backpackPage += step;
                ShowPage(HeroPage.Inventory);
            };
        }

        private void FillArtifact(BookSlot slot, ArtifactData artifact, string hint, System.Action change)
        {
            slot.Show(MedievalUITheme.GetArtifactSlotIcon(artifact.slotType), 13f);
            slot.SetFrameColor(artifact.rarity == ArtifactRarity.Relic ? new Color(1f, 0.92f, 0.55f) : artifact.rarity == ArtifactRarity.Major ? new Color(0.62f, 0.85f, 1f) : Color.white);
            slot.Tip = DescribeArtifact(artifact);
            if (_fighter != null) return; // Nobody changes clothes in battle
            slot.Tip += $"\n{Muted(hint)}";
            slot.Clicked = () =>
            {
                change();
                ShowPage(HeroPage.Inventory);
            };
        }

        private string DescribeArtifact(ArtifactData artifact)
        {
            var bonuses = new List<string>();
            void Add(string label, float bonus)
            {
                if (bonus != 0f) bonuses.Add($"{label} {bonus:+0.#;-0.#}");
            }
            Add("Attack", artifact.attackBonus);
            Add("Defense", artifact.defenseBonus);
            Add("Spell power", artifact.spellPowerBonus);
            Add("Knowledge", artifact.knowledgeBonus);
            Add("Morale", artifact.moraleBonus);
            Add("Luck", artifact.luckBonus);
            Add("Movement", artifact.movementPointsBonus);

            string color = artifact.rarity == ArtifactRarity.Relic ? MedievalUITheme.HexGold : artifact.rarity == ArtifactRarity.Major ? MedievalUITheme.HexAzure : MedievalUITheme.HexIvory;
            string text = $"{Bold(artifact.name, color)}  {Muted(artifact.rarity.ToString())}\n{artifact.description}";
            if (bonuses.Count > 0) text += $"\n<color={MedievalUITheme.HexEmerald}>{string.Join(", ", bonuses)}</color>";
            ArtifactSetData set = string.IsNullOrEmpty(artifact.setId) ? null : ArtifactCatalog.GetSetById(artifact.setId);
            if (set == null) return text;
            int worn = _hero.equippedArtifacts.FindAll(other => other != null && other.setId == artifact.setId).Count;
            return $"{text}\nSet: {Bold(set.setName)} ({worn} of {set.artifactIds.Count} worn)";
        }

        // --- Skills ---

        private List<SecondarySkillSlot> GetSkills() =>
            _hero.secondarySkills.FindAll(skill => skill != null && SecondarySkillSlot.IsSelectableSkill(skill.type));

        private void AddSkillsPage()
        {
            const float skillsHeight = 352f;
            RectTransform section = AddSection("Skills", SecondSection, skillsHeight);
            List<SecondarySkillSlot> skills = GetSkills();
            int rows = Mathf.Max(3, (skills.Count + 1) / 2);
            float step = (skillsHeight - 16f) / rows;
            float size = Mathf.Min(94f, step - 10f);
            for (int i = 0; i < rows * 2; i++)
            {
                float x = 16f + i % 2 * 240f;
                float y = 8f + i / 2 * step + (step - size) * 0.5f;
                BookSlot slot = AddSlot(section, $"Skill{i + 1}", x, y, size);
                if (i >= skills.Count)
                {
                    slot.SetFree();
                    slot.Tip = $"{Bold("Free place")}\nThe hero learns skills when they gain a level.";
                    continue;
                }
                FillSkill(slot, skills[i]);
                TextMeshProUGUI label = BookParts.Text(section, "SkillName", x + size + 10f, y, 226f - size - 12f, size,
                    $"{SecondarySkillSlot.FormatSkillType(skills[i].type)}\n<size=85%><color={MedievalUITheme.HexBronze}>{skills[i].rank}</color></size>",
                    19f, BookParts.Heading, TextAlignmentOptions.MidlineLeft);
                label.fontStyle = FontStyles.Italic;
                label.textWrappingMode = TextWrappingModes.Normal;
            }

            const float adventureY = SecondSection + skillsHeight + 10f;
            const float lowerHeight = (PageBottom - adventureY - 10f) * 0.5f;
            AddAdventureSkills(AddSection("AdventureSkills", adventureY, lowerHeight));
            AddSpecialisation(AddSection("Specialisation", adventureY + lowerHeight + 10f, lowerHeight));
        }

        private void FillSkill(BookSlot slot, SecondarySkillSlot skill)
        {
            slot.Show(MedievalUITheme.GetSecondarySkillIcon(skill.type), 8f);
            string text = $"{Bold(skill.GetDisplayName())}\n{skill.GetDescription()}";
            slot.Tip = $"{Bold(skill.GetDisplayName())}\n{Muted("Right click shows what it does")}";
            slot.RightClicked = () =>
            {
                var abilities = new List<(Sprite, string)>();
                foreach (HeroPerk perk in HeroPerkDatabase.GetAllPerks())
                {
                    if (perk.ParentSkill == skill.type) abilities.Add((MedievalUITheme.GetPerkIcon(perk), $"{Bold(perk.PerkName)}  {Muted(perk.RequiredRank.ToString())}\n<size=85%>{perk.Description}</size>"));
                }
                ShowTip(slot, abilities.Count > 0 ? $"{text}\n\nIt opens these abilities:" : text, abilities);
            };
        }

        private void AddAdventureSkills(RectTransform section)
        {
            BookParts.Title(section, "Adventure Skills", 5f);
            const float size = 60f;
            List<AdventureSkillNode> nodes = AdventureSkillTree.GetAllNodes();
            float gap = (SectionWidth - 28f - nodes.Count * size) / (nodes.Count - 1);
            for (int i = 0; i < nodes.Count; i++)
            {
                AdventureSkillNode node = nodes[i];
                bool isKnown = !_isSecretive && _hero.unlockedAdventureSkills.Contains(node.id);
                BookSlot slot = AddSlot(section, node.id, 14f + i * (size + gap), 40f, size, isKnown ? BookArt.Slot : BookArt.ClosedSlot);
                slot.Show(MedievalUITheme.GetAdventureSkillIcon(node.id), 6f);
                if (!isKnown) slot.Dim(0.5f);
                string state = _isSecretive ? "Nobody knows whether this hero has it." : isKnown ? "Learned." : _fighter != null ? "Not learned." : "Click opens the adventure skills.";
                slot.Tip = $"{Bold(node.name)}\n{node.description}\n{Muted(state)}";
                if (!_isEnemy && _fighter == null) slot.Clicked = OpenAdventureSkills;
            }
        }

        private void AddSpecialisation(RectTransform section)
        {
            BookParts.Title(section, "Specialisation", 5f);
            BookSlot slot = AddSlot(section, "SpecialisationPlace", 14f, 40f, 60f);
            slot.SetFree();
            slot.Tip = $"{Bold("Specialisation")}\nThis hero has none yet.";
            BookParts.Text(section, "SpecialisationName", 90f, 40f, SectionWidth - 104f, 60f, "None yet", 19f, BookParts.Label, TextAlignmentOptions.MidlineLeft)
                .fontStyle = FontStyles.Italic;
        }

        // --- Perks and abilities ---

        private void AddPerksPage()
        {
            const float height = PageBottom - SecondSection;
            RectTransform section = AddSection("Perks", SecondSection, height);
            List<SecondarySkillSlot> skills = GetSkills();
            int rows = Mathf.Max(5, skills.Count);
            float step = (height - 20f) / rows;
            float size = Mathf.Min(96f, step - 12f);
            for (int row = 0; row < rows; row++)
            {
                SecondarySkillSlot skill = row < skills.Count ? skills[row] : null;
                float y = 10f + row * step + (step - size) * 0.5f;
                BookSlot slot = AddSlot(section, $"Skill{row + 1}", 18f, y, size);
                if (skill != null)
                {
                    FillSkill(slot, skill);
                }
                else
                {
                    slot.SetFree();
                    slot.Tip = $"{Bold("Free place")}\nThe hero learns skills when they gain a level.";
                }
                Image arrow = BookParts.Picture(section, "Arrow", 18f + size + 12f, y + size * 0.5f - 18f, 40f, 36f, MedievalUITheme.ArrowRightChunky);
                if (skill == null) arrow.color = new Color(0.6f, 0.6f, 0.6f, 0.45f);

                List<HeroPerk> perks = skill == null ? new List<HeroPerk>() : _hero.unlockedPerks.ConvertAll(HeroPerkDatabase.GetPerk).FindAll(perk => perk != null && perk.ParentSkill == skill.type);
                for (int i = 0; i < PerksPerSkill; i++)
                {
                    bool isOpen = skill != null && (int)skill.rank > i;
                    BookSlot place = AddSlot(section, $"Perk{row + 1}_{i + 1}", SectionWidth - 18f - (PerksPerSkill - i) * (size + 6f) + 6f, y, size, isOpen || i < perks.Count ? BookArt.Slot : BookArt.ClosedSlot);
                    if (i < perks.Count)
                    {
                        place.Show(MedievalUITheme.GetPerkIcon(perks[i]), 8f);
                        place.Tip = $"{Bold(perks[i].PerkName)}\n{perks[i].Description}";
                    }
                    else if (isOpen)
                    {
                        place.SetFree();
                        place.Tip = $"{Bold("Free place")}\nAn ability of {SecondarySkillSlot.FormatSkillType(skill.type)} can be learned at the next level.";
                    }
                    else if (skill != null)
                    {
                        place.Tip = $"{Bold("Closed")}\nOpens with {(SkillRank)(i + 1)} {SecondarySkillSlot.FormatSkillType(skill.type)}.";
                    }
                }
            }
        }

        // --- Biography ---

        private void AddBiographyPage()
        {
            const float specialisationHeight = 116f;
            float height = PageBottom - SecondSection - specialisationHeight - 10f;
            RectTransform section = AddSection("Biography", SecondSection, height);
            BookParts.Title(section, MedievalUITheme.SanitizeAscii(_hero.heroName), 14f);
            TextMeshProUGUI story = BookParts.Text(section, "Story", 22f, 58f, SectionWidth - 44f, height - 74f, HeroStories.GetStory(_hero), 20f, MedievalUITheme.IvoryLight, TextAlignmentOptions.TopLeft);
            story.textWrappingMode = TextWrappingModes.Normal;
            story.fontStyle = FontStyles.Italic;
            story.lineSpacing = 12f;
            story.paragraphSpacing = 24f;
            AddSpecialisation(AddSection("Specialisation", SecondSection + height + 10f, specialisationHeight));
        }
    }
}
