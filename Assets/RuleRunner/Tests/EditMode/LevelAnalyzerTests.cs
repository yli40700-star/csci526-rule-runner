using NUnit.Framework;
using RuleRunner.Core;
using RuleRunner.Levels;

namespace RuleRunner.Tests
{
    /// <summary>Winning-combination counts from the web prototype (design doc section 6.2).</summary>
    public class LevelAnalyzerTests
    {
        // Chapter 1 has one winning deck per level, except 1-3, which teaches Ground 2 ahead and takes it either way
        // round: NOT Ground 2 ahead -> Big Jump first, or Ground 2 ahead -> Jump first (plus a few twins of those).
        [TestCase("1-1", 1)]
        [TestCase("1-2", 1)]
        [TestCase("1-3", 6)]
        [TestCase("1-4", 1)]
        [TestCase("1-5", 1)]
        [TestCase("1-6", 1)]
        public void ChapterWinningCombinationCounts(string id, int expected)
        {
            var report = LevelAnalyzer.Analyze(LevelDatabase.Get(id));
            Assert.AreEqual(expected, report.WinningCombinations);
        }

        [TestCase("1-1")]
        [TestCase("1-2")]
        [TestCase("1-3")]
        [TestCase("1-4")]
        [TestCase("1-5")]
        [TestCase("1-6")]
        public void Chapter1LeavesOneEnergyToSpare(string id)
        {
            Assert.AreEqual(1, LevelAnalyzer.Analyze(LevelDatabase.Get(id)).MaxQiLeft, "1 Energy to spare, never more");
        }

        static LevelDef Without(LevelDef l, Condition? c = null, ActionType? a = null) => new LevelDef
        {
            Id = l.Id, Map = l.Map, Start = l.Start, Dir = l.Dir, Qi = l.Qi, Slots = l.Slots,
            Conditions = l.Conditions.FindAll(x => x != c), Actions = l.Actions.FindAll(x => x != a),
        };

        [TestCase("1-1")]   // walls take a Jump: a Big Jump lands on the next wall
        [TestCase("1-2")]   // walls take a Big Jump: a pit waits behind each one
        public void WallLevelsNeedWallAhead(string id)
        {
            // The other dangers take the other jump, and NOT Ground ahead alone cannot tell them from a wall.
            var l = LevelDatabase.Get(id);
            Assert.AreEqual(0, LevelAnalyzer.Analyze(Without(l, c: Condition.Wall)).WinningCombinations);
        }

        [TestCase("1-3")]
        [TestCase("1-6")]
        public void GapLevelsNeedGround2Ahead(string id)
        {
            var l = LevelDatabase.Get(id);
            Assert.AreEqual(0, LevelAnalyzer.Analyze(Without(l, c: Condition.Ground2)).WinningCombinations);
        }

        [TestCase("1-4")]
        [TestCase("1-5")]
        [TestCase("1-6")]
        public void OrbLevelsNeedTheirOrbs(string id)
        {
            var l = Without(LevelDatabase.Get(id));
            l.Map = l.Map.Replace('o', 'g');
            Assert.AreEqual(0, LevelAnalyzer.Analyze(l).WinningCombinations, "no deck wins without the Energy orbs");
        }

        [Test]
        public void Level1_4_BigJumpEverywhereFliesOverTheOrbAndRunsOut()
        {
            var l = LevelDatabase.Get("1-4");
            var r = Simulator.Run(l, Rule.ParseList(new[] { "IF NOT ground THEN bigjump" }));
            Assert.AreEqual(Outcome.Spike, r.Outcome);
            Assert.IsTrue(r.RanOutOfQi);
        }

        [Test]
        public void Level1_5_TheOneNamedDangerIsThePit()
        {
            // Three kinds of danger, two slots: the wall (a spike waits behind it) and the double spikes need Big Jumps,
            // so the card that names a danger names the pits, the only ones a Jump clears.
            var l = LevelDatabase.Get("1-5");
            CollectionAssert.AreEqual(Rule.ParseList(new[] { "IF pit THEN jump", "IF NOT ground THEN bigjump" }),
                LevelAnalyzer.Analyze(l).BestSolution);
            // Naming both Big Jump dangers leaves no card for the pits.
            Assert.AreEqual(Outcome.Pit, Simulator.Run(l, Rule.ParseList(new[] { "IF wall THEN bigjump", "IF spike THEN bigjump" })).Outcome);
        }

        [Test]
        public void Level1_6_NotGround2TakesOffATileEarly()
        {
            // 1-3's cards fire NOT Ground 2 ahead on the very first tile, two tiles before the wide gap, and land in it.
            var l = LevelDatabase.Get("1-6");
            var r = Simulator.Run(l, Rule.ParseList(new[] { "IF NOT ground2 THEN bigjump", "IF NOT ground THEN jump" }));
            Assert.AreEqual(Outcome.Pit, r.Outcome);
            Assert.AreEqual(1, r.Steps);
            Assert.AreEqual(0, r.Frames[0].XBefore);
            // Ground 2 ahead without NOT is only true where a Jump lands on ground, so the Big Jump waits for the edge.
            Assert.IsTrue(Simulator.Run(l, l.Solution).Won);
        }

        [Test]
        public void AndCardsJoinThePoolOnlyWhenAllowed()
        {
            // 2-1: 5 conditions x {IF, IF NOT} x 2 actions (Jump, Big Jump) = 20 single cards;
            // 10 pairs of different conditions x 4 NOT combinations x 2 actions = 80 AND cards.
            var level = LevelDatabase.Get("2-1");
            Assert.AreEqual(100, LevelAnalyzer.CardPool(level).Count);
            Assert.AreEqual(20, LevelAnalyzer.CardPool(level, includeAnd: false).Count);
            Assert.AreEqual(20, LevelAnalyzer.CardPool(LevelDatabase.Get("1-6")).Count, "no AND before chapter 2");
        }

        // Every condition and action except traps and Wait is offered; 2-2 and 2-3 are ~8M combinations each.
        [TestCase("2-1", 2)]
        [TestCase("2-2", 116)]  // Turn only: no AND needed, so many decks win
        [TestCase("2-3", 22)]
        [TestCase("2-4", 58)]
        public void Chapter2WinningCombinationCounts(string id, int expected)
        {
            var report = LevelAnalyzer.Analyze(LevelDatabase.Get(id));
            Assert.AreEqual(expected, report.WinningCombinations);
            Assert.AreEqual(1, report.MaxQiLeft, "1 Energy to spare, never more");
        }

        [TestCase("2-1")]
        [TestCase("2-3")]
        [TestCase("2-4")]
        public void Chapter2NeedsAnd(string id)
        {
            Assert.AreEqual(0, LevelAnalyzer.Analyze(LevelDatabase.Get(id), includeAnd: false).WinningCombinations);
        }

        [Test]
        public void Level2_2_TeachesTurnWithoutAnd()
        {
            // 2-2 only teaches Turn and the edge: plain cards are enough, and the Turn card has to come before a
            // "NOT Ground ahead" jump, which would otherwise fire at the edge.
            var level = LevelDatabase.Get("2-2");
            Assert.Greater(LevelAnalyzer.Analyze(level, includeAnd: false).WinningCombinations, 0);
            var jumpFirst = Simulator.Run(level, Rule.ParseList(new[] { "IF NOT ground THEN jump", "IF wall THEN turn" }));
            Assert.AreEqual(Outcome.Timeout, jumpFirst.Outcome);
            Assert.IsTrue(Simulator.Run(level, Rule.ParseList(new[] { "IF wall THEN turn", "IF NOT ground THEN jump" })).Won);
        }

        [Test]
        public void Level2_1_NeedsAndEvenWithAThirdSlot()
        {
            // 2-1 no longer offers Walk or Turn (Turn is introduced in 2-2), so no third card can stand in for AND.
            var level = LevelDatabase.Get("2-1");
            Assert.AreEqual(2, level.Slots);
            Assert.AreEqual(0, LevelAnalyzer.Analyze(level, slots: 3, includeAnd: false).WinningCombinations);
        }
    }
}
