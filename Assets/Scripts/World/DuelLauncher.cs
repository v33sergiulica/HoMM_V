using System.Collections.Generic;
using HommClone.Creatures;
using HommClone.Heroes;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HommClone.World
{
    public enum DuelKind
    {
        AgainstComputer,
        SamePc,
        Online
    }

    /// <summary>
    /// Starts the battle of a duel from the catalog and remembers it, to fight it again or to go back to where it was chosen.
    /// </summary>
    public static class DuelLauncher
    {
        private const string BattleScene = "SampleScene";

        public static DuelKind Kind { get; private set; }
        public static int DuelIndex { get; private set; }

        /// <summary>
        /// Whether Player 1 leads the army that the catalog gives to the enemy.
        /// </summary>
        public static bool IsSwapped { get; private set; }

        /// <summary>
        /// Set when a battle is left for the page where its duel was chosen.
        /// </summary>
        public static bool ReturnsToLobby { get; set; }

        public static void Repeat() => Launch(Kind, DuelIndex, IsSwapped);

        /// <param name="seed">The dice of the battle, the same for both players online. 0 for random ones.</param>
        public static void Launch(DuelKind kind, int duelIndex, bool isSwapped, int seed = 0)
        {
            Kind = kind;
            DuelIndex = duelIndex;
            IsSwapped = isSwapped;
            ReturnsToLobby = false;

            GameDataManager data = GameDataManager.GetOrCreateInstance();
            data.gameMode = GameDataManager.GameMode.QuickDuel;
            data.battleLaunchMode = GameDataManager.BattleLaunchMode.QuickDuel;
            data.activeChallengeId = "";
            data.activeChallengeCurrencySpent = 0;
            data.activeChallengeCurrencyName = "Gold";
            data.activeChallengeBudget = 0;
            data.openChallengesOnMainMenuReturn = false;
            data.pendingBattleMonsterPosition = new Vector2Int(-1, -1);
            data.ClearPendingSiege();
            data.ClearPendingBattleRngSeed();
            data.isPvPBattle = true;
            data.isReturningFromBattle = false;
            data.battleWon = false;
            data.activePlayerIndex = 1;

            QuickDuel duel = QuickDuelCatalog.Duels[duelIndex];
            List<CreatureData> creatures = SaveSystem.GetAllCreatures();
            data.player1Hero = CreateHero(isSwapped ? duel.enemy : duel.player, creatures);
            data.player2Hero = CreateHero(isSwapped ? duel.player : duel.enemy, creatures);
            data.pendingBattleEnemyArmy.Clear();
            foreach (ArmySlot slot in data.player2Hero.army) data.pendingBattleEnemyArmy.Add(new ArmySlot(slot.creatureData, slot.count));
            if (seed != 0) data.SetPendingBattleRngSeed(seed);

            Debug.Log($"[DuelLauncher] {kind}: {duel.name}{(isSwapped ? ", sides swapped" : "")}.");
            SceneManager.LoadScene(BattleScene);
        }

        private static HeroData CreateHero(QuickDuelSide side, List<CreatureData> creatures)
        {
            HeroData hero = side.CreateHero();
            hero.army = side.CreateArmy(creatures);
            if (hero.army.Count == 0) AddStandInArmy(hero, creatures);
            return hero;
        }

        /// <summary>
        /// Troops of the hero's faction, should none of the listed creatures exist.
        /// </summary>
        private static void AddStandInArmy(HeroData hero, List<CreatureData> creatures)
        {
            List<CreatureData> own = creatures.FindAll(creature => creature != null && creature.FactionType == hero.faction);
            foreach (CreatureData creature in own.Count > 0 ? own : creatures)
            {
                if (creature == null) continue;
                hero.army.Add(new ArmySlot(creature, Mathf.Max(4, 20 / Mathf.Max(1, creature.Tier))));
                if (hero.army.Count == 3) return;
            }
        }
    }
}
