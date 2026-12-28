using UnityEngine;

namespace HommClone.UI
{
    /// <summary>
    /// The round panel of the hero and creature pages: a door in the middle, arrows to the neighbours, and two more
    /// buttons below. The page decides what the lower ones do.
    /// </summary>
    public sealed class BookWheel : CommandWheel
    {
        public const float HalfSize = 154f;
        public const float PlateRadius = 122f;
        public const float DayRingRadius = 66f;
        public const float OrbitRadius = 110f;
        public const float ButtonDegrees = 35f; // Of the right buttons, up and down from the middle
        public const float SmallDiameter = 82f;
        private const float DoorDiameter = 101f;

        private DayRing _days;

        public CommandWheelButton Door { get; private set; }
        public CommandWheelButton Previous { get; private set; }
        public CommandWheelButton Next { get; private set; }
        public CommandWheelButton LowerLeft { get; private set; }
        public CommandWheelButton LowerRight { get; private set; }

        protected override float SolidShare => 0.95f;

        public static BookWheel Create(Transform parent, CommandWheelIcon lowerLeft, CommandWheelIcon lowerRight)
        {
            BookWheel wheel = Create<BookWheel>(parent, HalfSize * 2f, CommandWheelArt.RoundPlate);
            wheel._days = DayRing.Create(wheel.Rect, DayRingRadius);
            wheel.Door = wheel.AddCentreButton("DoorButton", CommandWheelIcon.Door, DoorDiameter, false);
            wheel.Previous = wheel.AddButton("PreviousButton", CommandWheelIcon.ArrowLeft, 180f - ButtonDegrees);
            wheel.Next = wheel.AddButton("NextButton", CommandWheelIcon.ArrowRight, ButtonDegrees);
            wheel.LowerLeft = wheel.AddButton("LowerLeftButton", lowerLeft, 180f + ButtonDegrees);
            wheel.LowerRight = wheel.AddButton("LowerRightButton", lowerRight, -ButtonDegrees);
            wheel.CreateTooltip();
            return wheel;
        }

        private CommandWheelButton AddButton(string buttonName, CommandWheelIcon icon, float degrees) =>
            AddButton(buttonName, icon, degrees, OrbitRadius, SmallDiameter);

        public void SetDay(int dayOfWeek) => _days.SetDay(dayOfWeek);
    }
}
