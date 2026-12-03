using System.Linq;
using NUnit.Framework;
using RuleRunner.Core;
using RuleRunner.Levels;

namespace RuleRunner.Tests
{
    /// <summary>Winning-combination counts from the web prototype (design doc section 6.2).</summary>
    public class LevelAnalyzerTests
    {
        // Chapter 1 has five levels. 1-1 (walls only, one card) has a single winning deck; the others take their two
        // cards either way round where the order does not matter, or a twin of one card (Ground 2 ahead -> Jump), four each.
        [TestCase("1-1", 1)]
        [TestCase("1-2", 4)]
        [TestCase("1-3", 4)]
        [TestCase("1-4", 4)]
        [TestCase("1-5", 4)]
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
        public void Chapter1LeavesOneEnergyToSpare(string id)
        {
            Assert.AreEqual(1, LevelAnalyzer.Analyze(LevelDatabase.Get(id)).MaxQiLeft, "1 Energy to spare, never more");
        }

        static LevelDef Without(LevelDef l, Condition? c = null, ActionType? a = null) => new LevelDef
        {
            Id = l.Id, Map = l.Map, Start = l.Start, Dir = l.Dir, Qi = l.Qi, Slots = l.Slots,
            Conditions = l.Conditions.FindAll(x => x != c), Actions = l.Actions.FindAll(x => x != a),
        };

        [TestCase("1-1")]   // walls only: Pit ahead never fires
        public void WallLevelsNeedWallAhead(string id)
        {
            var l = LevelDatabase.Get(id);
            Assert.AreEqual(0, LevelAnalyzer.Analyze(Without(l, c: Condition.Wall)).WinningCombinations);
        }

        [TestCase("1-2")]   // gaps one and two tiles wide
        [TestCase("1-3")]   // a wall with ground behind it and one with a pit behind it
        [TestCase("1-5")]
        public void GapLevelsNeedGround2Ahead(string id)
        {
            var l = LevelDatabase.Get(id);
            Assert.AreEqual(0, LevelAnalyzer.Analyze(Without(l, c: Condition.Ground2)).WinningCombinations);
        }

        [TestCase("1-4")]
        [TestCase("1-5")]
        public void OrbLevelsNeedTheirOrbs(string id)
        {
            var l = Without(LevelDatabase.Get(id));
            l.Map = l.Map.Replace('o', 'g');
            Assert.AreEqual(0, LevelAnalyzer.Analyze(l).WinningCombinations, "no deck wins without the Energy orbs");
        }

        [Test]
        public void Level1_1_BigJumpsOverTheWallsRunOutOfEnergy()
        {
            // A Big Jump clears a low wall too, but at 3 Energy a time the second wall finds the runner with 1 left.
            var r = Simulator.Run(LevelDatabase.Get("1-1"), Rule.ParseList(new[] { "IF wall THEN bigjump" }));
            Assert.IsFalse(r.Won);
            Assert.IsTrue(r.RanOutOfQi);
        }

        [Test]
        public void Level1_2_OneJumpForEveryGapFallsIn()
        {
            // A Jump falls short of a wide gap; a Big Jump overshoots a narrow one into the wide gap after it.
            var l = LevelDatabase.Get("1-2");
            Assert.AreEqual(Outcome.Pit, Simulator.Run(l, Rule.ParseList(new[] { "IF pit THEN jump" })).Outcome);
            Assert.AreEqual(Outcome.Pit, Simulator.Run(l, Rule.ParseList(new[] { "IF pit THEN bigjump" })).Outcome);
        }

        [Test]
        public void Level1_3_TheBigJumpCardComesFirst()
        {
            // The second wall has a pit behind it: read first, Wall ahead -> Jump lands in that pit.
            var l = LevelDatabase.Get("1-3");
            Assert.AreEqual(Outcome.Pit,
                Simulator.Run(l, Rule.ParseList(new[] { "IF wall THEN jump", "IF NOT ground2 THEN bigjump" })).Outcome);
            Assert.IsTrue(Simulator.Run(l, Rule.ParseList(new[] { "IF NOT ground2 THEN bigjump", "IF wall THEN jump" })).Won);
        }

        [Test]
        public void Level1_4_TakingOffEarlyFliesOverTheOrb()
        {
            // 1-3's cards Big Jump from the first tile (the wall is two tiles ahead), over the orb, and reach the wide gap
            // with no Energy left.
            var l = LevelDatabase.Get("1-4");
            var r = Simulator.Run(l, Rule.ParseList(new[] { "IF NOT ground2 THEN bigjump", "IF wall THEN jump" }));
            Assert.AreEqual(Outcome.Pit, r.Outcome);
            Assert.IsTrue(r.RanOutOfQi);
            Assert.IsFalse(r.Frames.Any(f => f.CollectedOrb));
            // Walking onto the orb, then a Jump over the wall, leaves enough for the Big Jump.
            var win = Simulator.Run(l, l.Solution);
            Assert.IsTrue(win.Won);
            Assert.AreEqual(1, win.Frames.Count(f => f.CollectedOrb));
        }

        [Test]
        public void Level1_5_TheFinalTakesBothOrbs()
        {
            var l = LevelDatabase.Get("1-5");
            var r = Simulator.Run(l, l.Solution);
            Assert.IsTrue(r.Won);
            Assert.AreEqual(2, r.Frames.Count(f => f.CollectedOrb));
            // 1-4's cards Jump the second wall into the pit behind it.
            Assert.AreEqual(Outcome.Pit, Simulator.Run(l, Rule.ParseList(new[] { "IF wall THEN jump", "IF pit THEN bigjump" })).Outcome);
        }

        [Test]
        public void AndCardsJoinThePoolOnlyWhenAllowed()
        {
            // 2-1: 5 conditions x {IF, IF NOT} x 2 actions (Jump, Big Jump) = 20 single cards;
            // 10 pairs of different conditions x 4 NOT combinations x 2 actions = 80 AND cards.
            var level = LevelDatabase.Get("2-1");
            Assert.AreEqual(100, LevelAnalyzer.CardPool(level).Count);
            Assert.AreEqual(20, LevelAnalyzer.CardPool(level, includeAnd: false).Count);
            Assert.AreEqual(16, LevelAnalyzer.CardPool(LevelDatabase.Get("1-5")).Count, "no AND before chapter 2");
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
