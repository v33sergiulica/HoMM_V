using System.Collections.Generic;

namespace HommClone.World.TurnLogic
{
    public enum TurnResourceKind
    {
        Gold,
        Wood,
        Ore,
        Gems
    }

    public struct ResourceAmounts
    {
        public int Gold;
        public int Wood;
        public int Ore;
        public int Gems;

        public ResourceAmounts(int gold, int wood, int ore, int gems)
        {
            Gold = gold;
            Wood = wood;
            Ore = ore;
            Gems = gems;
        }

        public void Add(TurnResourceKind kind, int amount)
        {
            switch (kind)
            {
                case TurnResourceKind.Gold: Gold += amount; break;
                case TurnResourceKind.Wood: Wood += amount; break;
                case TurnResourceKind.Ore: Ore += amount; break;
                case TurnResourceKind.Gems: Gems += amount; break;
            }
        }

        public void Add(ResourceAmounts delta)
        {
            Gold += delta.Gold;
            Wood += delta.Wood;
            Ore += delta.Ore;
            Gems += delta.Gems;
        }
    }

    public readonly struct MineIncomeSource
    {
        public readonly int OwnerPlayerIndex;
        public readonly TurnResourceKind Resource;
        public readonly int Income;

        public MineIncomeSource(int ownerPlayerIndex, TurnResourceKind resource, int income)
        {
            OwnerPlayerIndex = ownerPlayerIndex;
            Resource = resource;
            Income = income;
        }
    }

    public readonly struct TownIncomeSource
    {
        public readonly int OwnerPlayerIndex;
        public readonly int DailyGoldIncome;

        public TownIncomeSource(int ownerPlayerIndex, int dailyGoldIncome)
        {
            OwnerPlayerIndex = ownerPlayerIndex;
            DailyGoldIncome = dailyGoldIncome;
        }
    }

    public readonly struct CalendarState
    {
        public readonly int Day;
        public readonly int Week;
        public readonly int Month;
        public readonly bool IsNewWeek;

        public CalendarState(int day, int week, int month, bool isNewWeek)
        {
            Day = day;
            Week = week;
            Month = month;
            IsNewWeek = isNewWeek;
        }
    }

    public readonly struct DayAdvanceResult
    {
        public readonly CalendarState Calendar;
        public readonly ResourceAmounts Player1Income;
        public readonly ResourceAmounts Player2Income;

        public DayAdvanceResult(CalendarState calendar, ResourceAmounts player1Income, ResourceAmounts player2Income)
        {
            Calendar = calendar;
            Player1Income = player1Income;
            Player2Income = player2Income;
        }
    }

    public static class TurnEconomyRules
    {
        public const int DaysPerWeek = 7;
        public const int DaysPerMonth = 28;

        /// <summary>
        /// 1 to 7; days are counted from 1 and never start over.
        /// </summary>
        public static int GetDayOfWeek(int currentDay) => currentDay < 1 ? 1 : (currentDay - 1) % DaysPerWeek + 1;

        public static CalendarState AdvanceCalendar(int currentDay)
        {
            int safeDay = currentDay < 0 ? 0 : currentDay;
            int nextDay = safeDay + 1;
            int week = ((nextDay - 1) / DaysPerWeek) + 1;
            int month = ((nextDay - 1) / DaysPerMonth) + 1;
            bool isNewWeek = GetDayOfWeek(nextDay) == 1;
            return new CalendarState(nextDay, week, month, isNewWeek);
        }

        public static void CalculateDailyIncome(
            IEnumerable<MineIncomeSource> mines,
            IEnumerable<TownIncomeSource> towns,
            out ResourceAmounts player1Income,
            out ResourceAmounts player2Income)
        {
            player1Income = default;
            player2Income = default;

            if (mines != null)
            {
                foreach (var mine in mines)
                {
                    if (mine.Income <= 0) continue;
                    if (mine.OwnerPlayerIndex == 1)
                    {
                        player1Income.Add(mine.Resource, mine.Income);
                    }
                    else if (mine.OwnerPlayerIndex == 2)
                    {
                        player2Income.Add(mine.Resource, mine.Income);
                    }
                }
            }

            if (towns != null)
            {
                foreach (var town in towns)
                {
                    if (town.DailyGoldIncome <= 0) continue;
                    if (town.OwnerPlayerIndex == 1)
                    {
                        player1Income.Gold += town.DailyGoldIncome;
                    }
                    else if (town.OwnerPlayerIndex == 2)
                    {
                        player2Income.Gold += town.DailyGoldIncome;
                    }
                }
            }
        }

        public static DayAdvanceResult AdvanceDayOnce(
            int currentDay,
            ref ResourceAmounts player1Resources,
            ref ResourceAmounts player2Resources,
            IEnumerable<MineIncomeSource> mines,
            IEnumerable<TownIncomeSource> towns)
        {
            CalendarState nextCalendar = AdvanceCalendar(currentDay);
            CalculateDailyIncome(mines, towns, out ResourceAmounts p1Income, out ResourceAmounts p2Income);
            player1Resources.Add(p1Income);
            player2Resources.Add(p2Income);
            return new DayAdvanceResult(nextCalendar, p1Income, p2Income);
        }
    }
}
