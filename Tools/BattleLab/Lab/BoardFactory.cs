using System;
using System.Collections.Generic;
using System.Linq;
using HommClone.AI;
using HommClone.Creatures;
using HommClone.Spells;
using UnityEngine;

namespace BattleLab
{
    /// <summary>
    /// Sets up battles. The same seed always gives the same board.
    /// </summary>
    public static class BoardFactory
    {
        private const int DeploymentRows = 3;

        /// <summary>
        /// One stack against another, on a board with a few obstacles that is the same for both sides.
        /// </summary>
        public static VirtualBattleState CreateDuel(Creature first, int firstCount, Creature second, int secondCount, int seed)
        {
            var random = new Random(seed);
            VirtualBattleState board = CreateEmpty(random);
            var tile = new Vector2Int(random.Next(Referee.Width - 1), random.Next(DeploymentRows));
            board.stacks.Add(PlaceFor(board, first.CreateStack(1, 1, firstCount, tile, false)));
            board.stacks.Add(PlaceFor(board, second.CreateStack(2, 2, secondCount, tile, false)));
            AddGround(board);
            return board;
        }

        /// <summary>
        /// Two armies. Swapped, each has the same place as before, seen from the other side.
        /// </summary>
        public static VirtualBattleState CreateArmyBattle(Army first, Army second, bool isSwapped, int seed, bool isBalanced, bool hasHeroes)
        {
            var random = new Random(seed);
            VirtualBattleState board = CreateEmpty(random);
            board.usesMorale = !isBalanced; // It changes the initiative there instead
            VirtualStackState hero = hasHeroes ? CreateHero(random, 0) : null;
            foreach (Army army in new[] { first, second })
            {
                int player = army == first != isSwapped ? 1 : 2;
                while (!TryPlace(board, army, player, random, isBalanced)) board.stacks.RemoveAll(s => s.playerIndex == player);
                if (hero == null) continue;
                VirtualStackState leader = hero.Clone(); // The same one for both
                leader.id = 100 + player;
                leader.playerIndex = leader.homePlayer = player;
                board.heroes.Add(leader);
            }
            board.stacks.Sort((a, b) => a.id.CompareTo(b.id));
            board.heroes.Sort((a, b) => a.id.CompareTo(b.id));
            AddGround(board);
            return board;
        }

        private static bool TryPlace(VirtualBattleState board, Army army, int player, Random random, bool isBalanced)
        {
            for (int i = 0; i < army.Kinds.Length; i++)
            {
                VirtualStackState stack = Creature.All[army.Kinds[i]].CreateStack(player * 10 + i, player, army.Counts[i], default, isBalanced);
                int tries = 0;
                do
                {
                    if (++tries > 100) return false;
                    stack.gridPosition = new Vector2Int(random.Next(Referee.Width - 1), random.Next(DeploymentRows));
                    PlaceFor(board, stack);
                }
                while (!IsFree(board, stack));
                board.stacks.Add(stack);
            }
            return true;
        }

        /// <summary>
        /// Two identical random armies with identical random heroes, one or both of which may be missing.
        /// </summary>
        public static VirtualBattleState CreateMirrorMatch(int seed, int stacksPerSide)
        {
            var random = new Random(seed);
            VirtualBattleState board = CreateEmpty(random);
            int id = 1;
            while (board.stacks.Count < stacksPerSide * 2)
            {
                Creature kind = PickCreature(random);
                int count = Math.Max(1, (int)(kind.Growth * (1 + random.NextDouble() * 3)));
                var tile = new Vector2Int(random.Next(Referee.Width - 1), random.Next(DeploymentRows));
                VirtualStackState stack = kind.CreateStack(id, 1, count, tile, false);
                if (!IsFree(board, stack)) continue;
                stack.moraleBeforeAura = random.Next(7) - 3;
                VirtualStackState twin = stack.Clone();
                twin.id = id + 1;
                twin.playerIndex = twin.homePlayer = 2;
                board.stacks.Add(stack);
                board.stacks.Add(PlaceFor(board, twin));
                id += 2;
            }

            if (random.Next(4) > 0)
            {
                VirtualStackState hero = CreateHero(random, id);
                VirtualStackState twin = hero.Clone();
                twin.id = id + 1;
                twin.playerIndex = twin.homePlayer = 2;
                board.heroes.Add(hero);
                board.heroes.Add(twin);
            }
            AddGround(board);
            return board;
        }

        private static VirtualBattleState CreateEmpty(Random random)
        {
            var board = new VirtualBattleState { gridWidth = Referee.Width, gridHeight = Referee.Height, obstacles = new bool[Referee.Width, Referee.Height], usesMorale = true };
            for (int i = 0; i < 4; i++)
            {
                int x = random.Next(Referee.Width), y = 4 + random.Next(2);
                board.obstacles[x, y] = true;
                board.obstacles[x, Referee.Height - 1 - y] = true;
            }
            return board;
        }

        // The second player's place is the first player's, seen in a mirror
        private static VirtualStackState PlaceFor(VirtualBattleState board, VirtualStackState stack)
        {
            if (stack.playerIndex == 2) stack.gridPosition = new Vector2Int(stack.gridPosition.x, Referee.Height - (stack.isLarge ? 2 : 1) - stack.gridPosition.y);
            return stack;
        }

        // Casters and immune creatures are few but make the hardest battles, so they come up more often
        private static Creature PickCreature(Random random)
        {
            double roll = random.NextDouble();
            Creature[] group = roll < 0.3 ? Creature.Casters : roll < 0.4 ? Creature.Immune : Creature.Others;
            return group[random.Next(group.Length)];
        }

        private static VirtualStackState CreateHero(Random random, int id)
        {
            bool hasPerks = random.Next(3) == 0;
            var spells = new List<VirtualSpell>();
            foreach (SpellId spell in SpellFactory.All)
            {
                if (random.Next(3) > 0) continue;
                var mastery = (SpellMastery)random.Next(4);
                spells.Add(SpellFactory.Create(spell, mastery, false, hasPerks));
                if (SpellFactory.HasMassVersion(spell) && random.Next(2) == 0) spells.Add(SpellFactory.Create(spell, mastery, false, hasPerks, true));
            }
            int knowledge = 1 + random.Next(10);
            return new VirtualStackState
            {
                id = id,
                name = "Hero",
                isHero = true,
                playerIndex = 1,
                homePlayer = 1,
                count = 1,
                initialCount = 1,
                currentHealth = 1,
                maxHealth = 1,
                attack = 1 + random.Next(15),
                heroSpellPower = random.Next(12),
                casterLevel = 1 + random.Next(20),
                knowledge = knowledge,
                initiative = 10,
                initiativeBeforeEffects = 10,
                spells = spells.ToArray(),
                maxMana = knowledge * 10,
                currentMana = knowledge * 10
            };
        }

        private static void AddGround(VirtualBattleState board)
        {
            IEnumerable<VirtualSpell> spells = board.stacks.Concat(board.heroes).Where(s => s.spells != null).SelectMany(s => s.spells);
            if (board.stacks.Any(s => s.abilities.Has(CombatAbility.LiquidFlame)) || spells.Any(s => s.shape == SpellShape.Wall)) board.fire = new FireGround(Referee.Width, Referee.Height);
            if (board.stacks.Any(s => s.ability == ActivatedAbility.Stormcaller)) board.clouds = new ThunderClouds();
            if (spells.Any(s => s.kind == SpellEffectKind.Trap)) board.mines = new MineField(Referee.Width, Referee.Height);
        }

        /// <summary>
        /// Works out what each Summoning spell calls. The spells of a hero are its own, so each is done once.
        /// </summary>
        public static void PrepareSummons(VirtualBattleState board)
        {
            foreach (VirtualStackState hero in board.heroes)
            {
                if (hero.spells.All(s => s.kind != SpellEffectKind.Summoning || s.conjured != null && s.conjured.playerIndex == hero.playerIndex)) continue;
                hero.spells = hero.spells.Select(spell =>
                {
                    if (spell.kind != SpellEffectKind.Summoning) return spell;
                    VirtualSpell own = SpellFactory.Copy(spell);
                    own.conjured = SpellFactory.CreateConjured(hero, spell);
                    return own;
                }).ToArray();
            }
        }

        public static bool IsFree(VirtualBattleState board, VirtualStackState stack)
        {
            if (!board.IsFootprintClearOfObstacles(stack.gridPosition.x, stack.gridPosition.y, stack.isLarge)) return false;
            return board.stacks.All(other => other.IsDead || other.id == stack.id || CombatRules.GetFootprintDistance(stack.gridPosition, stack.isLarge, other.gridPosition, other.isLarge) > 0);
        }
    }
}
