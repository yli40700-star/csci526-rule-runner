using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RuleRunner.Core;
using RuleRunner.Levels;

namespace RuleRunner.Tests
{
    /// <summary>One-line guidance: every level has it, and the right line is picked after a failure.</summary>
    public class GuideTextTests
    {
        static IEnumerable<string> PlayableLevelIds() =>
            LevelDatabase.All.Where(l => l.Playable && !l.Tutorial).Select(l => l.Id); // tutorial levels teach without these lines

        [TestCaseSource(nameof(PlayableLevelIds))]
        public void EveryLevelHasIntroConceptAndThreeHints(string id)
        {
            var level = LevelDatabase.Get(id);
            Assert.IsNotEmpty(level.Hint, "intro line");
            // The concept diagram is drawn only on an intro card without new items.
            if (level.HasIntro && level.Guide.NewItems.Count == 0) Assert.IsNotEmpty(level.Guide.Concept, "intro diagram");
            Assert.AreEqual(3, level.Guide.Hints.Count, "three hints, vaguest first");
            Assert.IsTrue(level.Guide.Hints.All(h => !string.IsNullOrWhiteSpace(h)));
        }

        [TestCaseSource(nameof(PlayableLevelIds))]
        public void PreviousSolutionFailureGetsALine(string id)
        {
            var level = LevelDatabase.Get(id);
            var result = Simulator.Run(level, level.PreviousSolution);
            if (result.Won) Assert.Pass("previous solution is meant to win here");
            Assert.IsNotEmpty(GuideText.DeathLine(level, level.PreviousSolution, result, 0));
        }

        [Test]
        public void TheLastHintIsCalledApplySolution()
        {
            Assert.AreEqual("Hint 1/3", GuideText.HintLabel(1, 3));
            Assert.AreEqual("Hint 2/3", GuideText.HintLabel(2, 3));
            Assert.AreEqual("Apply solution", GuideText.HintLabel(3, 3));
            Assert.AreEqual("Apply solution", GuideText.HintLabel(1, 1), "a level with one hint");
        }

        [TestCaseSource(nameof(PlayableLevelIds))]
        public void ApplySolutionPutsInCardsThatClearTheLevel(string id)
        {
            // The Hint button's last step puts level.Solution in the slots: it has to fit and to win.
            var level = LevelDatabase.Get(id);
            if (level.Guide.Hints.Count == 0) Assert.Pass("no hints");
            Assert.That(level.Solution.Count, Is.InRange(1, level.Slots), "solution cards fit the slots");
            Assert.IsTrue(Simulator.Run(level, level.Solution).Won, "solution clears " + id);
        }

        [TestCase("1-1")]
        [TestCase("1-2")]
        [TestCase("1-3")]
        [TestCase("1-4")]
        [TestCase("1-5")]
        public void PreviousSolutionLineIsUsedInChapter1(string id)
        {
            // Every chapter 1 level answers the cards that cleared the level before it with its own line.
            var level = LevelDatabase.Get(id);
            var result = Simulator.Run(level, level.PreviousSolution);
            Assert.IsNotEmpty(level.Guide.PreviousLine, id);
            Assert.AreEqual(level.Guide.PreviousLine, GuideText.DeathLine(level, level.PreviousSolution, result, 0));
        }

        [Test]
        public void EmptyLoadoutOnLevel1_1GetsALine()
        {
            var level = LevelDatabase.Get("1-1");
            var none = new List<Rule>();
            Assert.IsNotEmpty(GuideText.DeathLine(level, none, Simulator.Run(level, none), 0));
        }

        [Test]
        public void StarvedRunUsesQiLine()
        {
            // Big Jump over everything in 2-1: the Energy is gone before the double pit.
            var level = LevelDatabase.Get("2-1");
            var rules = Rule.ParseList(new[] { "IF NOT ground THEN bigjump" });
            var result = Simulator.Run(level, rules);
            Assert.IsTrue(result.RanOutOfQi);
            Assert.AreEqual(level.Guide.QiLine, GuideText.DeathLine(level, rules, result, 0));
        }

        [Test]
        public void StuckOutOfEnergyUsesQiLine()
        {
            // 1-1 with Big Jumps: at the second wall 1 Energy is left, the card cannot pay, and the runner walks into the
            // wall and stays there. The line is about the Energy, every time, not about the wall.
            var level = LevelDatabase.Get("1-1");
            var rules = Rule.ParseList(new[] { "IF wall THEN bigjump" });
            var result = Simulator.Run(level, rules);
            Assert.AreEqual(Outcome.Timeout, result.Outcome);
            Assert.IsTrue(result.RanOutOfQi);
            Assert.AreEqual(level.Guide.QiLine, GuideText.DeathLine(level, rules, result, 0));
            Assert.AreEqual(level.Guide.QiLine, GuideText.DeathLine(level, rules, result, 1));
        }

        [Test]
        public void LinesRotateWithFailCount()
        {
            // 1-2 has two lines for a fall; one Jump for every gap falls into the first wide one.
            var level = LevelDatabase.Get("1-2");
            var rules = Rule.ParseList(new[] { "IF pit THEN jump" });
            var result = Simulator.Run(level, rules);
            Assert.AreEqual(Outcome.Pit, result.Outcome);
            var first = GuideText.DeathLine(level, rules, result, 0);
            var second = GuideText.DeathLine(level, rules, result, 1);
            Assert.AreNotEqual(first, second);
            Assert.AreEqual(first, GuideText.DeathLine(level, rules, result, 2));
        }

        [Test]
        public void StuckRunTakesTurnsWithTheLevelsOwnTimeoutLines()
        {
            // Every timeout now stops early as a loop. The general reason comes first, then the level's own lines.
            var level = LevelDatabase.Get("3-3");
            var none = new List<Rule>();
            var result = Simulator.Run(level, none);
            Assert.AreEqual(Outcome.Timeout, result.Outcome);
            Assert.AreNotEqual(LoopKind.None, result.Loop);
            var own = level.Guide.DeathLines[Outcome.Timeout];
            Assert.AreEqual(GuideText.LoopLine(level, result), GuideText.DeathLine(level, none, result, 0));
            Assert.AreEqual(own[0], GuideText.DeathLine(level, none, result, 1));
            Assert.AreEqual(GuideText.LoopLine(level, result), GuideText.DeathLine(level, none, result, 2));
            Assert.AreEqual(own[1 % own.Count], GuideText.DeathLine(level, none, result, 3));
        }

        [Test]
        public void StuckRunWithoutOwnTimeoutLinesKeepsTheLoopLine()
        {
            var level = new LevelDef { Id = "x", Map = "gwgf", Qi = 0 };
            var none = new List<Rule>();
            var result = Simulator.Run(level, none);
            Assert.AreEqual(GuideText.LoopLine(level, result), GuideText.DeathLine(level, none, result, 1));
        }

        [Test]
        public void NextLevelFollowsTheFurthestClear()
        {
            Assert.AreEqual("T1", LevelDatabase.NextToPlay(id => false).Id, "nothing cleared yet");
            Assert.AreEqual("1-2", LevelDatabase.NextToPlay(id => id == "1-1").Id, "tutorial skipped, 1-1 cleared");
            Assert.AreEqual("T3", LevelDatabase.NextToPlay(id => id == "T1" || id == "T2").Id);
            var last = LevelDatabase.All.Last(l => l.Playable).Id;
            Assert.AreEqual("T1", LevelDatabase.NextToPlay(id => id == last).Id, "nothing after the last level: back to the first gap");
            Assert.IsNull(LevelDatabase.NextToPlay(id => true), "everything cleared");
        }

        [Test]
        public void WinHasNoLine()
        {
            var level = LevelDatabase.Get("1-1");
            var result = Simulator.Run(level, level.Solution);
            Assert.AreEqual("", GuideText.DeathLine(level, level.Solution, result, 0));
        }
    }
}
