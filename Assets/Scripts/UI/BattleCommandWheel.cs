using UnityEngine;

namespace HommClone.UI
{
    /// <summary>
    /// The command panel of the battle screen. BattleUIManager decides what the buttons do and when they can be used.
    /// </summary>
    public sealed class BattleCommandWheel : CommandWheel
    {
        public const float HalfSize = 164f;
        public const float RingRadius = 134f;
        private const float OrbitRadius = 122f;
        private const float LargeDiameter = 168f;
        private const float SmallDiameter = 84f;

        public CommandWheelButton Defend { get; private set; }
        public CommandWheelButton Wait { get; private set; }
        public CommandWheelButton Special { get; private set; } // Spells, an activated ability, or both
        public CommandWheelButton Flee { get; private set; }
        public CommandWheelButton AutoCombat { get; private set; }
        public CommandWheelButton Settings { get; private set; }

        protected override float SolidShare => RingRadius / HalfSize;

        public static BattleCommandWheel Create(Transform parent)
        {
            BattleCommandWheel wheel = Create<BattleCommandWheel>(parent, HalfSize * 2f, CommandWheelArt.Ring);
            wheel.Defend = wheel.AddCentreButton("DefendButton", CommandWheelIcon.Shield, LargeDiameter, true);
            wheel.Wait = wheel.AddButton("WaitButton", CommandWheelIcon.Hourglass, 90f);
            wheel.Special = wheel.AddButton("SpellsButton", CommandWheelIcon.Book, 150f);
            wheel.Flee = wheel.AddButton("FleeButton", CommandWheelIcon.Flag, 210f);
            wheel.AutoCombat = wheel.AddButton("AutoCombatButton", CommandWheelIcon.Swords, 30f);
            wheel.Settings = wheel.AddButton("SettingsButton", CommandWheelIcon.Gears, -30f);
            wheel.CreateTooltip();
            return wheel;
        }

        private CommandWheelButton AddButton(string buttonName, CommandWheelIcon icon, float degrees) =>
            AddButton(buttonName, icon, degrees, OrbitRadius, SmallDiameter);
    }
}
