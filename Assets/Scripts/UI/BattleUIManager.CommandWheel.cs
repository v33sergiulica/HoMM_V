using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using HommClone.Creatures;
using HommClone.Interaction;
using HommClone.Turns;

namespace HommClone.UI
{
    /// <summary>
    /// What the command wheel does: when each command is possible, its tooltip, and the Flee and Settings dialogs.
    /// </summary>
    public partial class BattleUIManager
    {
        private BattleCommandWheel _wheel;
        private AI.BattleAIManager _aiManager;
        private GameObject _dialog;
        private bool _isPlayersTurn;   // The player at this screen decides what the active unit does
        private bool _canCast;         // The active unit has a spellbook
        private bool _canUseAbility;
        private bool _isAutoCombatPossible;

        /// <summary>
        /// Whether a window covers the battlefield, so that clicks and keys are not meant for it.
        /// </summary>
        public bool IsModalOpen => IsSpellBookOpen || _dialog != null || BookScreen.IsAnyOpen;

        /// <summary>
        /// True while the pointer is on the button that uses the active stack's ability.
        /// </summary>
        public bool IsAbilityButtonHovered => _canUseAbility && !_canCast && _wheel != null && _wheel.Special.IsHovered;

        private CreatureStack ActiveCreature => _turnManager != null ? _turnManager.ActiveUnit as CreatureStack : null;

        private void BuildCommandWheel(Transform parent)
        {
            _wheel = BattleCommandWheel.Create(parent);
            _wheel.Describe = DescribeCommand;
            _wheel.Defend.Clicked += () => EndTurnWith(Network.NetBattleActionType.Defend);
            _wheel.Wait.Clicked += () => EndTurnWith(Network.NetBattleActionType.Wait);
            _wheel.Special.Clicked += UseSpecialCommand;
            _wheel.Flee.Clicked += ShowFleeDialog;
            _wheel.AutoCombat.Clicked += ToggleAutoCombat;
            _wheel.Settings.Clicked += ShowSettingsDialog;
        }

        /// <summary>
        /// Works out what the active unit can do. Called whenever the turn or the state of a unit changes.
        /// </summary>
        private void RefreshCommands(ITimelineParticipant active, bool isPlayersTurn, bool canCast)
        {
            var creature = active as CreatureStack;
            if (creature != null && creature.ActsOnItsOwn) isPlayersTurn = false;
            _isPlayersTurn = isPlayersTurn;
            _canCast = canCast;
            _canUseAbility = isPlayersTurn && creature != null && creature.CanUseAbility();

            if (_aiManager == null) _aiManager = FindFirstObjectByType<AI.BattleAIManager>();
            _isAutoCombatPossible = active != null && _aiManager != null && _aiManager.IsAutoCombatAllowed();
            if (!isPlayersTurn) CloseFleeDialog();

            if (_wheel == null) return;
            bool hasAbility = creature != null && creature.Ability != ActivatedAbility.None;
            _wheel.Special.SetIcon(hasAbility && !canCast ? CommandWheelIcon.Ability : CommandWheelIcon.Book);
            _wheel.Special.SetBadge(isPlayersTurn && hasAbility && creature.AbilityUsesLeft != CombatRules.UnlimitedUses ? creature.AbilityUsesLeft.ToString() : null);
            UpdateCommandStates();
            _wheel.RefreshTooltip();
        }

        private void LateUpdate()
        {
            if (_wheel != null && _wheel.isActiveAndEnabled) UpdateCommandStates();
        }

        private void UpdateCommandStates()
        {
            BattleInteractionManager interaction = BattleInteractionManager.Instance;
            bool canAct = _isPlayersTurn && (interaction == null || !interaction.IsBusy);
            _wheel.Defend.SetUsable(canAct);
            _wheel.Wait.SetUsable(canAct);
            _wheel.Special.SetUsable(canAct && (_canCast || _canUseAbility));
            _wheel.Special.SetGlowing(interaction != null && (interaction.IsAbilityTargetingMode || interaction.IsSpellTargetingMode));
            _wheel.Flee.SetUsable(canAct);
            _wheel.AutoCombat.SetUsable(_isAutoCombatPossible);
            _wheel.AutoCombat.SetGlowing(_isAutoCombatPossible && _aiManager.IsAutoCombatEnabled);
        }

        // --- Commands ---

        private static void CancelTargeting()
        {
            BattleInteractionManager interaction = BattleInteractionManager.Instance;
            if (interaction == null) return;
            if (interaction.IsSpellTargetingMode) interaction.CancelSpellTargeting();
            if (interaction.IsAbilityTargetingMode) interaction.CancelAbilityTargeting();
        }

        private void EndTurnWith(Network.NetBattleActionType action)
        {
            CancelTargeting();
            if (_turnManager == null) return;
            var net = Network.GameNetManager.Instance;
            if (net != null && net.IsConnected) net.BroadcastBattleAction(new Network.NetBattleActionData { actionType = action });
            if (action == Network.NetBattleActionType.Wait) _turnManager.ExecuteWait();
            else _turnManager.ExecuteDefend();
        }

        /// <summary>
        /// A caster's spellbook also lists its ability. A stack that only has an ability uses it right away.
        /// </summary>
        private void UseSpecialCommand()
        {
            BattleInteractionManager interaction = BattleInteractionManager.Instance;
            if (interaction != null && (interaction.IsSpellTargetingMode || interaction.IsAbilityTargetingMode)) CancelTargeting();
            else if (_canCast) ToggleSpellBook();
            else if (interaction != null) interaction.StartAbility();
        }

        private void ToggleAutoCombat()
        {
            if (_aiManager == null || !_aiManager.IsAutoCombatAllowed()) return;
            CancelTargeting();
            _aiManager.SetAutoCombatForPlayer1(!_aiManager.IsAutoCombatEnabled);
        }

        // --- Tooltips ---

        private string DescribeCommand(CommandWheelButton button)
        {
            if (button == _wheel.Special) return DescribeSpecialCommand();
            if (button == _wheel.Settings) return FormatCommand("Settings", "Music and sound volume.");
            if (button == _wheel.AutoCombat)
            {
                if (!_isAutoCombatPossible) return FormatCommand("Auto-Combat", "Lets the computer lead your army.", "Not available in this battle");
                return FormatCommand(_aiManager.IsAutoCombatEnabled ? "Auto-Combat: On" : "Auto-Combat: Off",
                    _aiManager.IsAutoCombatEnabled ? "The computer leads your army. Click to take over again." : "Lets the computer lead your army.");
            }

            string problem = _isPlayersTurn ? null : "Not your turn";
            if (button == _wheel.Flee) return FormatCommand("Flee", "Gives up this battle, which counts as a defeat.", problem);
            bool isHero = _turnManager != null && _turnManager.ActiveUnit is Heroes.Hero;
            if (button == _wheel.Wait) return FormatCommand("Wait", $"Lets the {(isHero ? "hero" : "stack")} act later, after half a turn.", problem);
            return isHero
                ? FormatCommand("Defend", "Ends the hero's turn without an action.", problem)
                : FormatCommand("Defend", "Ends the turn and raises Defense until the next one.", problem);
        }

        private static string FormatCommand(string title, string description, string problem = null)
        {
            string text = $"<color={MedievalUITheme.HexGold}><b>{title}</b></color>\n{description}";
            return string.IsNullOrEmpty(problem) ? text : $"{text}\n<color={MedievalUITheme.HexCrimson}>{problem}</color>";
        }

        private string DescribeSpecialCommand()
        {
            CreatureStack creature = ActiveCreature;
            var text = new StringBuilder();
            if (_canCast)
            {
                ITimelineParticipant caster = _turnManager.ActiveUnit;
                int mana = caster is Heroes.Hero hero ? hero.CurrentMana : creature.CurrentMana;
                int maxMana = caster is Heroes.Hero sameHero ? sameHero.MaxMana : creature.MaxMana;
                text.Append(FormatCommand("Spellbook", $"Mana: <color={MedievalUITheme.HexAzure}><b>{mana}/{maxMana}</b></color>"));
            }
            if (creature != null && creature.Ability != ActivatedAbility.None)
            {
                if (text.Length > 0) text.Append('\n');
                text.Append(DescribeAbility(creature));
            }
            if (text.Length == 0) return FormatCommand("Spells / Special Ability", "The active unit has neither.");
            if (!_isPlayersTurn) text.Append($"\n<color={MedievalUITheme.HexCrimson}>Not your turn</color>");
            return text.ToString();
        }

        private static string DescribeAbility(CreatureStack creature)
        {
            string problem = creature.GetAbilityProblem();
            // Without a target to choose, what will happen is already known
            string header = problem == null && CombatRules.GetAbilityTarget(creature.Ability) == AbilityTarget.Nothing
                ? BattleInteractionManager.DescribeAbility(creature, creature.PreviewAbility(null, creature.GridPosition))
                : $"<color={MedievalUITheme.HexGold}><b>{creature.AbilityName}</b></color>";
            string text = $"{header}\n{MedievalUITheme.SanitizeAscii(creature.Data.ActivatedAbilitySource.Description)}";
            if (creature.AbilityUsesLeft != CombatRules.UnlimitedUses) text += $"\nUses left: <b>{creature.AbilityUsesLeft}</b>";
            return problem == null ? text : $"{text}\n<color={MedievalUITheme.HexCrimson}>{problem}</color>";
        }

        // --- Dialogs ---

        private bool _isFleeDialog;

        private void ShowFleeDialog()
        {
            if (!_isPlayersTurn) return;
            Transform panel = OpenDialog("Flee from the battle?", 460f, 210f);
            _isFleeDialog = true;
            var gameData = World.GameDataManager.Instance;
            bool isDuel = gameData != null && gameData.battleLaunchMode != World.GameDataManager.BattleLaunchMode.Adventure;
            AddDialogText(panel, isDuel
                ? "The battle ends at once and counts as a defeat."
                : "The battle ends at once and counts as a defeat. The hero escapes with the creatures that are still alive.", new Vector2(0f, 8f), new Vector2(400f, 70f), TextAlignmentOptions.Center);
            AddDialogButton(panel, "FLEE", new Vector2(-95f, -68f), true, () =>
            {
                CloseDialog();
                if (BattleInteractionManager.Instance != null) BattleInteractionManager.Instance.Flee();
            });
            AddDialogButton(panel, "FIGHT ON", new Vector2(95f, -68f), false, CloseDialog);
        }

        private void ShowSettingsDialog()
        {
            Transform panel = OpenDialog("Settings", 520f, 310f);
            AddVolumeSlider(panel, "Overall volume", 62f, AudioListener.volume, value => AudioListener.volume = value);
            Audio.AudioManager audioManager = Audio.AudioManager.Instance;
            if (audioManager != null)
            {
                AddVolumeSlider(panel, "Music", 10f, audioManager.MusicVolume, audioManager.SetMusicVolume);
                AddVolumeSlider(panel, "Sound effects", -42f, audioManager.SFXVolume, audioManager.SetSFXVolume);
            }
            AddDialogButton(panel, "BACK", new Vector2(0f, -112f), false, CloseDialog);
        }

        private void CloseFleeDialog()
        {
            if (_isFleeDialog) CloseDialog();
        }

        private void CloseDialog()
        {
            _isFleeDialog = false;
            if (_dialog != null) Destroy(_dialog);
            _dialog = null;
        }

        /// <summary>
        /// Closes the open dialog with Escape. Returns whether one was open.
        /// </summary>
        private bool HandleDialogKeys()
        {
            if (_dialog == null) return false;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                CloseDialog();
                MedievalUITheme.ConsumeEscapeThisFrame();
            }
            return true;
        }

        private Transform OpenDialog(string title, float width, float height)
        {
            CloseDialog();
            CancelTargeting();
            HideHoverTooltip();

            _dialog = new GameObject("BattleDialog", typeof(RectTransform), typeof(Image));
            _dialog.transform.SetParent(_canvasObj.transform, false);
            StretchFull(_dialog.GetComponent<RectTransform>());
            _dialog.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.52f); // Also catches clicks

            RectTransform panel = CreateDialogRect(_dialog.transform, "Panel", Vector2.zero, new Vector2(width, height));
            MedievalUITheme.ApplyIronPanel(panel.gameObject.AddComponent<Image>());
            TextMeshProUGUI titleText = AddDialogText(panel, title, new Vector2(0f, height * 0.5f - 36f), new Vector2(width - 40f, 36f), TextAlignmentOptions.Center);
            titleText.fontSize = 23f;
            titleText.fontStyle = FontStyles.Bold;
            titleText.color = MedievalUITheme.GoldHighlight;
            return panel;
        }

        private static RectTransform CreateDialogRect(Transform parent, string objectName, Vector2 position, Vector2 size)
        {
            RectTransform rect = BattleCommandWheel.CreateRect(parent, objectName, position, 0f);
            rect.sizeDelta = size;
            return rect;
        }

        private static TextMeshProUGUI AddDialogText(Transform parent, string content, Vector2 position, Vector2 size, TextAlignmentOptions alignment)
        {
            var text = CreateDialogRect(parent, "Text", position, size).gameObject.AddComponent<TextMeshProUGUI>();
            text.text = content;
            text.fontSize = 17f;
            text.color = MedievalUITheme.IvoryLight;
            text.alignment = alignment;
            text.raycastTarget = false;
            return text;
        }

        private static void AddDialogButton(Transform parent, string label, Vector2 position, bool isDestructive, UnityEngine.Events.UnityAction onClick)
        {
            RectTransform rect = CreateDialogRect(parent, label, position, new Vector2(160f, 44f));
            rect.gameObject.AddComponent<Image>();
            var button = rect.gameObject.AddComponent<Button>();
            button.onClick.AddListener(onClick);
            TextMeshProUGUI text = AddDialogText(rect, label, Vector2.zero, rect.sizeDelta, TextAlignmentOptions.Center);
            MedievalUITheme.ApplyIronButton(button, text, primaryAccent: !isDestructive, destructiveAccent: isDestructive);
        }

        private static void AddVolumeSlider(Transform parent, string label, float y, float volume, UnityEngine.Events.UnityAction<float> onChanged)
        {
            AddDialogText(parent, label, new Vector2(-165f, y), new Vector2(150f, 30f), TextAlignmentOptions.MidlineLeft);
            RectTransform rect = CreateDialogRect(parent, label + "Slider", new Vector2(40f, y), new Vector2(230f, 22f));
            rect.gameObject.AddComponent<Image>();
            var slider = rect.gameObject.AddComponent<Slider>();
            MedievalUITheme.StyleParchmentSlider(slider);
            TextMeshProUGUI percent = AddDialogText(parent, $"{volume:P0}", new Vector2(205f, y), new Vector2(70f, 30f), TextAlignmentOptions.MidlineRight);
            slider.value = volume;
            slider.onValueChanged.AddListener(value =>
            {
                percent.text = $"{value:P0}";
                onChanged(value);
            });
        }
    }
}
