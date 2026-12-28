using UnityEngine;

namespace HommClone.UI
{
    /// <summary>
    /// The hexagonal command panel of the adventure map. The ring around the hourglass has one light for every day of
    /// the week. WorldMapManager decides what the buttons do and when they can be used.
    /// </summary>
    public sealed class WorldCommandWheel : CommandWheel
    {
        public const float HalfSize = 164f;
        public const float PlateApothem = 111f;
        public const float DayRingRadius = 64f;
        public const float OrbitRadius = 114f;
        public const float SmallDiameter = 86f;
        private const float CentreDiameter = 97f;

        private DayRing _days;

        public CommandWheelButton EndTurn { get; private set; }
        public CommandWheelButton Hero { get; private set; }
        public CommandWheelButton Kingdom { get; private set; }
        public CommandWheelButton Town { get; private set; }
        public CommandWheelButton Menu { get; private set; }
        public CommandWheelButton Skills { get; private set; }
        public CommandWheelButton Move { get; private set; }

        protected override float SolidShare => 0.86f;

        public static WorldCommandWheel Create(Transform parent)
        {
            WorldCommandWheel wheel = Create<WorldCommandWheel>(parent, HalfSize * 2f, CommandWheelArt.HexPlate);
            wheel._days = DayRing.Create(wheel.Rect, DayRingRadius);
            wheel.EndTurn = wheel.AddCentreButton("EndTurnButton", CommandWheelIcon.Hourglass, CentreDiameter, false);
            wheel.Hero = wheel.AddButton("HeroButton", CommandWheelIcon.Helmet, 120f);
            wheel.Kingdom = wheel.AddButton("KingdomButton", CommandWheelIcon.Map, 60f);
            wheel.Town = wheel.AddButton("TownButton", CommandWheelIcon.Castle, 0f);
            wheel.Menu = wheel.AddButton("MenuButton", CommandWheelIcon.Gears, -60f);
            wheel.Skills = wheel.AddButton("SkillsButton", CommandWheelIcon.Book, -120f);
            wheel.Move = wheel.AddButton("MoveButton", CommandWheelIcon.Horse, 180f);
            wheel.CreateTooltip();
            return wheel;
        }

        private CommandWheelButton AddButton(string buttonName, CommandWheelIcon icon, float degrees) =>
            AddButton(buttonName, icon, degrees, OrbitRadius, SmallDiameter);

        public void SetDay(int dayOfWeek) => _days.SetDay(dayOfWeek);
    }
}
