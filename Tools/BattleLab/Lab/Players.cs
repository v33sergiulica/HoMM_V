using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using HommClone.AI;

namespace BattleLab
{
    /// <summary>
    /// Chooses actions for one side. Called from many threads at once.
    /// </summary>
    public interface IBattleAi
    {
        string Name { get; }

        /// <param name="board">What the acting stack's side can see. The AI may change it.</param>
        MinimaxAction Choose(VirtualBattleState board, int activeId, int passiveTurns);
    }

    public static class Players
    {
        public const string Current = "current";

        /// <summary>
        /// The AI in Assets/Scripts for "current", otherwise the frozen version with this name. Without a time limit, the depth
        /// decides when it stops, so that results do not depend on the computer.
        /// </summary>
        /// <remarks>An AI judges creatures by its own CreatureWorth. "+armies" or "+duels" after the name makes it use what the Lab
        /// measured last instead, and "+power" the Power of the creature files. "+tuned" gives today's AI the weights that "lab tune"
        /// found, and "+delayCost:3" sets a single one.</remarks>
        public static IBattleAi Load(string name, int depth, float seconds = 1e5f)
        {
            string[] parts = name.Split('+');
            double[] power = null, weights = null;
            var others = new System.Collections.Generic.List<(FieldInfo field, float value)>();
            int at = parts[0].IndexOf('@');
            if (at >= 0)
            {
                if (!int.TryParse(parts[0].Substring(at + 1), out depth)) throw new LabException("Write the depth of one AI like current@4.");
                parts[0] = parts[0].Substring(0, at);
            }
            foreach (string part in parts.Skip(1))
            {
                int colon = part.IndexOf(':');
                if (part == "tuned")
                {
                    weights = Weights.LoadTuned();
                }
                else if (colon >= 0)
                {
                    int index = Array.IndexOf(Weights.Names, part.Substring(0, colon));
                    FieldInfo other = index < 0 ? typeof(MinimaxSettings).GetField(part.Substring(0, colon)) : null;
                    if (index < 0 && other == null || !double.TryParse(part.Substring(colon + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out double value)) throw new LabException($"\"{part}\" is not a setting and a number. The weights are: {string.Join(", ", Weights.Names)}.");
                    if (other != null)
                    {
                        others.Add((other, (float)value));
                        continue;
                    }
                    weights ??= Weights.GetCurrent();
                    weights[index] = value;
                }
                else
                {
                    power = part == "armies" ? ArmyTest.LoadArmyPower() : part == "duels" ? ArmyTest.LoadDuelPower() : part == "power" ? ArmyTest.CurrentPower : throw new LabException($"\"+{part}\" is unknown. There are +armies, +duels, +power, +tuned and +weight:number.");
                    if (power == null) throw new LabException("Run \"lab armies\" first.");
                }
            }
            if (parts[0] == Current) return LoadCurrent(depth, seconds, weights, power, name, others.ToArray());
            if (weights != null || others.Count > 0) throw new LabException("Only the current AI can get other weights.");

            var frozen = new FrozenAi(parts[0], depth, seconds);
            power ??= frozen.GetWorth == null ? null : GetPower(frozen.GetWorth);
            return power == null ? frozen : new RevaluingAi(name, frozen, power);
        }

        /// <param name="weights">In the order of Weights.Names. Null for the game's own.</param>
        public static IBattleAi LoadCurrent(int depth, float seconds, double[] weights, double[] power = null, string name = Current, (FieldInfo field, float value)[] others = null)
        {
            return new RevaluingAi(name, new CurrentAi(depth, seconds, weights, others), power ?? CurrentWorth);
        }

        /// <summary>
        /// The player sees creatures at the worth they have for the game's AI.
        /// </summary>
        public static IBattleAi Revalue(IBattleAi player) => new RevaluingAi(player.Name, player, CurrentWorth);

        private static readonly double[] CurrentWorth = GetPower(HommClone.AI.CreatureWorth.Get);

        private static double[] GetPower(Func<string, int, int> getWorth) => Creature.All.Select(c => (double)getWorth(c.Name, c.Power)).ToArray();
    }

    public sealed class CurrentAi : IBattleAi
    {
        private readonly int _depth;
        private readonly float _seconds;

        private readonly double[] _weights;
        private readonly (FieldInfo field, float value)[] _others;

        public CurrentAi(int depth, float seconds, double[] weights, (FieldInfo field, float value)[] others)
        {
            _others = others;
            _weights = weights;
            _depth = depth;
            _seconds = seconds;
        }

        public string Name => Players.Current;

        public MinimaxAction Choose(VirtualBattleState board, int activeId, int passiveTurns)
        {
            board.ReserveSlots();
            var settings = new MinimaxSettings { maxDepth = _depth, maxThinkingTimeSeconds = _seconds, passiveTurns = passiveTurns };
            if (_weights != null) Weights.Apply(_weights, settings);
            foreach (var (field, value) in _others ?? Array.Empty<(FieldInfo, float)>()) field.SetValue(settings, Convert.ChangeType(value, field.FieldType, CultureInfo.InvariantCulture));
            return MinimaxSearchEngine.FindBestAction(board, activeId, settings);
        }
    }

    /// <summary>
    /// An AI that is told another power for each creature. Of the rules only Enraged uses power, and the referee keeps
    /// the real one, so nothing but the judgement changes.
    /// </summary>
    public sealed class RevaluingAi : IBattleAi
    {
        private readonly IBattleAi _player;
        private readonly System.Collections.Generic.Dictionary<Creature, double> _factors;

        public RevaluingAi(string name, IBattleAi player, double[] power)
        {
            Name = name;
            _player = player;
            _factors = Creature.All.Select((c, i) => (c, factor: power[i] / c.Power)).ToDictionary(c => c.c, c => c.factor);
        }

        public string Name { get; }

        public MinimaxAction Choose(VirtualBattleState board, int activeId, int passiveTurns)
        {
            foreach (VirtualStackState stack in board.stacks) Revalue(stack);
            foreach (VirtualStackState hero in board.heroes)
            {
                if (hero.spells == null || !hero.spells.Any(s => s.conjured?.creatureType is Creature)) continue;
                hero.spells = hero.spells.Select(spell => // Copies, as the real battle uses the same spells
                {
                    if (!(spell.conjured?.creatureType is Creature)) return spell;
                    VirtualSpell own = SpellFactory.Copy(spell);
                    own.conjured = spell.conjured.Clone();
                    Revalue(own.conjured);
                    return own;
                }).ToArray();
            }
            return _player.Choose(board, activeId, passiveTurns);
        }

        private void Revalue(VirtualStackState stack)
        {
            if (stack.creatureType is Creature kind) stack.aiValuePerUnit = Math.Max(1, (int)Math.Round(stack.aiValuePerUnit * _factors[kind]));
        }
    }

    /// <summary>
    /// An older AI together with the rules it knew, from Versions/name.dll. Today's board is translated for it: what it has no
    /// field for, it does not know about.
    /// </summary>
    public sealed class FrozenAi : IBattleAi
    {
        private readonly int _depth;
        private readonly float _seconds;
        private readonly Translator _translator = new Translator();
        private readonly Type _boardType, _settingsType;
        private readonly Func<object, int, object, object> _findBestAction;
        private readonly Action<object> _reserveSlots;
        private readonly bool _knowsUnseen;

        /// <summary>
        /// What it thinks creatures are worth. Null for versions that went by Power.
        /// </summary>
        public Func<string, int, int> GetWorth { get; }

        public FrozenAi(string name, int depth, float seconds)
        {
            Name = name;
            _depth = depth;
            _seconds = seconds;
            string file = Path.Combine(Folders.Versions, name + ".dll");
            if (!File.Exists(file)) throw new LabException($"There is no frozen version \"{name}\". Run \"lab versions\" for a list.");

            Assembly assembly = new AssemblyLoadContext(name).LoadFromAssemblyPath(file);
            _boardType = assembly.GetType("HommClone.AI.VirtualBattleState", true);
            _settingsType = assembly.GetType("HommClone.AI.MinimaxSettings", true);
            _knowsUnseen = assembly.GetType("HommClone.AI.VirtualStackState", true).GetField("isUnseen") != null;
            _findBestAction = Translator.CompileSearch(assembly.GetType("HommClone.AI.MinimaxSearchEngine", true).GetMethod("FindBestAction"));
            MethodInfo reserve = _boardType.GetMethod("ReserveSlots");
            MethodInfo worth = assembly.GetType("HommClone.AI.CreatureWorth")?.GetMethod("Get");
            if (worth != null) GetWorth = worth.CreateDelegate<Func<string, int, int>>();
            if (reserve != null) _reserveSlots = Translator.CompileCall(reserve);
        }

        public string Name { get; }

        public MinimaxAction Choose(VirtualBattleState board, int activeId, int passiveTurns)
        {
            if (!_knowsUnseen) board.stacks.RemoveAll(s => s.IsOffBoard && s.id != activeId);
            object translated = _translator.Translate(board, _boardType);
            _reserveSlots?.Invoke(translated);
            var settings = new MinimaxSettings { maxDepth = _depth, maxThinkingTimeSeconds = _seconds, passiveTurns = passiveTurns };
            object action = _findBestAction(translated, activeId, CreateSettings(settings));
            return (MinimaxAction)_translator.Translate(action, typeof(MinimaxAction));
        }

        // Only what the Lab decides: every other setting stays as it was in that version
        private object CreateSettings(MinimaxSettings source)
        {
            object settings = Activator.CreateInstance(_settingsType);
            foreach (string name in new[] { nameof(source.maxDepth), nameof(source.maxThinkingTimeSeconds), nameof(source.passiveTurns) })
            {
                _settingsType.GetField(name)?.SetValue(settings, typeof(MinimaxSettings).GetField(name).GetValue(source));
            }
            return settings;
        }
    }
}
