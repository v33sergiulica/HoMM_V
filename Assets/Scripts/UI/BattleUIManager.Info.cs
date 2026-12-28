using System.Collections.Generic;
using HommClone.Creatures;
using HommClone.Turns;
using HommClone.World;
using UnityEngine;

namespace HommClone.UI
{
    /// <summary>
    /// The pages of creatures and heroes in battle, the same as on the map but with their present values.
    /// </summary>
    public partial class BattleUIManager
    {
        /// <summary>
        /// Whether the fight has begun, as opposed to the placing of the troops.
        /// </summary>
        public static bool IsFighting
        {
            get
            {
                var setup = FindFirstObjectByType<BattleSetupManager>();
                return setup == null || setup.CurrentState == BattleSetupManager.SetupState.Combat;
            }
        }

        /// <summary>
        /// The player who looks at the screen. While two players place their troops on one computer, it is the one whose turn it is.
        /// </summary>
        public static int Viewer
        {
            get
            {
                var net = Network.GameNetManager.Instance;
                bool isOnline = net != null && net.IsConnected;
                var setup = FindFirstObjectByType<BattleSetupManager>();
                return !isOnline && setup != null && setup.CurrentState == BattleSetupManager.SetupState.Player2Deployment ? 2 : CreatureStack.Viewer;
            }
        }

        /// <summary>
        /// Every stack of a player that the viewer may see, from one side of the battlefield to the other.
        /// </summary>
        public static List<TroopEntry> CollectTroops(int playerIndex)
        {
            var stacks = new List<CreatureStack>(FindObjectsByType<CreatureStack>(FindObjectsSortMode.None));
            stacks.RemoveAll(stack => stack.IsDead || stack.Data == null || stack.PlayerIndex != playerIndex || stack.IsHiddenFromViewer);
            stacks.Sort((a, b) => a.GridPosition.y != b.GridPosition.y ? a.GridPosition.y.CompareTo(b.GridPosition.y) : a.GridPosition.x.CompareTo(b.GridPosition.x));
            string note = playerIndex == Viewer ? null : $"<color={MedievalUITheme.HexCrimson}>Enemy</color>";
            var troops = new List<TroopEntry>();
            foreach (CreatureStack stack in stacks)
            {
                troops.Add(new TroopEntry { Place = troops.Count, Creature = stack.Data, Count = stack.Count.ToString(), Note = note, Stack = stack });
            }
            return troops;
        }

        public void ShowUnitInfoPanel(CreatureStack stack)
        {
            if (stack == null || stack.Data == null) return;
            List<TroopEntry> troops = CollectTroops(stack.PlayerIndex);
            int index = troops.FindIndex(troop => troop.Stack == stack);
            if (index < 0) return;
            HideForPage();
            CreatureInfoUI.GetOrCreateInstance().Show(troops, index, null);
        }

        public void ShowHeroInfoPanel(Heroes.Hero hero)
        {
            if (hero == null || hero.Data == null) return;
            HideForPage();
            var heroes = new List<Heroes.Hero>(FindObjectsByType<Heroes.Hero>(FindObjectsSortMode.None));
            heroes.Sort((a, b) => a.PlayerIndex.CompareTo(b.PlayerIndex));
            HeroCharacterSheetUI.GetOrCreateInstance().ShowInBattle(heroes, hero);
        }

        private void HideForPage()
        {
            HideSpellBook();
            HideHoverTooltip();
            CloseInfoPages();
        }

        private static void CloseInfoPages()
        {
            if (CreatureInfoUI.Instance != null) CreatureInfoUI.Instance.HideWindow();
            if (HeroCharacterSheetUI.Instance != null) HeroCharacterSheetUI.Instance.HideWindow();
        }
    }
}
