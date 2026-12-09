using NUnit.Framework;
using HommClone.World.TurnLogic;

namespace HommClone.Tests.EditMode
{
    public class TurnEconomyRulesTests
    {
        [Test]
        public void AdvanceCalendar_SingleDay_IncrementsWithinFirstWeek()
        {
            CalendarState state = TurnEconomyRules.AdvanceCalendar(1);

            Assert.AreEqual(2, state.Day);
            Assert.AreEqual(1, state.Week);
            Assert.AreEqual(1, state.Month);
            Assert.IsFalse(state.IsNewWeek);
        }

        [Test]
        public void AdvanceCalendar_Day7ToDay8_RollsOverToWeek2()
        {
            CalendarState state = TurnEconomyRules.AdvanceCalendar(7);

            Assert.AreEqual(8, state.Day);
            Assert.AreEqual(2, state.Week);
            Assert.AreEqual(1, state.Month);
            Assert.IsTrue(state.IsNewWeek);
        }

        [Test]
        public void AdvanceCalendar_Day28ToDay29_RollsOverToMonth2AndNewWeek()
        {
            CalendarState state = TurnEconomyRules.AdvanceCalendar(28);

            Assert.AreEqual(29, state.Day);
            Assert.AreEqual(5, state.Week);
            Assert.AreEqual(2, state.Month);
            Assert.IsTrue(state.IsNewWeek);
        }

        [Test]
        public void CalculateDailyIncome_SplitsMinesAndTownsByOwner_IgnoresNeutral()
        {
            var mines = new[]
            {
                new MineIncomeSource(1, TurnResourceKind.Gold, 1000),
                new MineIncomeSource(1, TurnResourceKind.Wood, 2),
                new MineIncomeSource(2, TurnResourceKind.Ore, 3),
                new MineIncomeSource(2, TurnResourceKind.Gems, 1),
                new MineIncomeSource(0, TurnResourceKind.Gold, 5000)
            };

            var towns = new[]
            {
                new TownIncomeSource(1, 500),
                new TownIncomeSource(2, 1000),
                new TownIncomeSource(0, 2000)
            };

            TurnEconomyRules.CalculateDailyIncome(mines, towns, out ResourceAmounts p1, out ResourceAmounts p2);

            Assert.AreEqual(1500, p1.Gold);
            Assert.AreEqual(2, p1.Wood);
            Assert.AreEqual(0, p1.Ore);
            Assert.AreEqual(0, p1.Gems);

            Assert.AreEqual(1000, p2.Gold);
            Assert.AreEqual(0, p2.Wood);
            Assert.AreEqual(3, p2.Ore);
            Assert.AreEqual(1, p2.Gems);
        }

        [Test]
        public void AdvanceDayOnce_AppliesDailyIncomeExactlyOnce_NoDoubleIncome()
        {
            var p1 = new ResourceAmounts(2500, 20, 20, 5);
            var p2 = new ResourceAmounts(2500, 20, 20, 5);

            var mines = new[]
            {
                new MineIncomeSource(1, TurnResourceKind.Wood, 2),
                new MineIncomeSource(2, TurnResourceKind.Ore, 2)
            };
            var towns = new[]
            {
                new TownIncomeSource(1, 500),
                new TownIncomeSource(2, 1000)
            };

            DayAdvanceResult result = TurnEconomyRules.AdvanceDayOnce(1, ref p1, ref p2, mines, towns);

            Assert.AreEqual(2, result.Calendar.Day);
            Assert.AreEqual(3000, p1.Gold);
            Assert.AreEqual(22, p1.Wood);
            Assert.AreEqual(20, p1.Ore);
            Assert.AreEqual(5, p1.Gems);

            Assert.AreEqual(3500, p2.Gold);
            Assert.AreEqual(20, p2.Wood);
            Assert.AreEqual(22, p2.Ore);
            Assert.AreEqual(5, p2.Gems);
        }

        [Test]
        public void AdvanceDayOnce_AcrossFullWeek_AccumulatesExactIncomeAndFlagsDay8()
        {
            var p1 = new ResourceAmounts(1000, 0, 0, 0);
            var p2 = new ResourceAmounts(1000, 0, 0, 0);
            var mines = new[] { new MineIncomeSource(1, TurnResourceKind.Gems, 1) };
            var towns = new[] { new TownIncomeSource(1, 500), new TownIncomeSource(2, 250) };

            int currentDay = 1;
            int newWeekTriggers = 0;

            for (int step = 0; step < 7; step++)
            {
                DayAdvanceResult res = TurnEconomyRules.AdvanceDayOnce(currentDay, ref p1, ref p2, mines, towns);
                currentDay = res.Calendar.Day;
                if (res.Calendar.IsNewWeek)
                {
                    newWeekTriggers++;
                    Assert.AreEqual(8, currentDay);
                    Assert.AreEqual(2, res.Calendar.Week);
                }
            }

            Assert.AreEqual(8, currentDay);
            Assert.AreEqual(1, newWeekTriggers);
            Assert.AreEqual(1000 + 7 * 500, p1.Gold);
            Assert.AreEqual(7, p1.Gems);
            Assert.AreEqual(1000 + 7 * 250, p2.Gold);
        }
    }
}
