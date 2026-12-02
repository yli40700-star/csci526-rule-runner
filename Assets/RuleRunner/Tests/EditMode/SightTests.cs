using System.Linq;
using NUnit.Framework;
using RuleRunner.Core;
using RuleRunner.Levels;

namespace RuleRunner.Tests
{
    /// <summary>
    /// The frame on the tile Ground 2 ahead looks at: every step records what was there, and 1-3's intro card shows
    /// the card true and false before the level asks for NOT.
    /// </summary>
    public class SightTests
    {
        static RunResult Run(string map, int qi, params string[] rules) =>
            Simulator.Run(map, 0, 1, qi, Rule.ParseList(rules));

        [Test]
        public void EveryStepRecordsWhatGroundTwoAheadSaw()
        {
            // From 0 it sees the ground past the narrow gap, from 2 the second pit of the wide gap, from 5 the flag.
            var r = Run("gpgppggf", 9, "IF NOT ground2 THEN bigjump", "IF NOT ground THEN jump");
            CollectionAssert.AreEqual(new[] { 0, 2, 5 }, r.Frames.Take(3).Select(f => f.XBefore).ToArray());
            CollectionAssert.AreEqual(new[] { true, false, true }, r.Frames.Take(3).Select(f => f.GroundTwoAhead).ToArray());
        }

        [Test]
        public void ItIsRecordedWithoutAGroundTwoCard()
        {
            var r = Run("ggpf", 0);
            Assert.IsFalse(r.Frames[0].GroundTwoAhead, "the pit");
            Assert.IsTrue(r.Frames[1].GroundTwoAhead, "the flag");
        }

        [Test]
        public void PastTheMapEdgeThereIsNoGround()
        {
            var r = Run("gg", 0);
            Assert.IsFalse(r.Frames[0].GroundTwoAhead);
        }

        [Test]
        public void ACrackedTileThatGaveWayIsNoGround()
        {
            // The runner starts on the cracked tile, leaves it, turns at the edge and looks back at the hole.
            var r = Simulator.Run("ggcgg", 2, 1, 1, Rule.ParseList(new[] { "IF wall THEN turn" }));
            var back = r.Frames.First(f => f.XBefore == 4 && f.DirBefore == -1);
            Assert.IsFalse(back.GroundTwoAhead);
        }

        [Test]
        public void TheFrameStopsAtTheEdgeWall()
        {
            // One wall stands next to each end of the map; a row that ends in a high wall has none after it.
            Assert.IsTrue(Vocabulary.OnMapOrEdgeWall("ggf", 3));
            Assert.IsTrue(Vocabulary.OnMapOrEdgeWall("ggf", -1));
            Assert.IsFalse(Vocabulary.OnMapOrEdgeWall("ggf", 4));
            Assert.IsFalse(Vocabulary.OnMapOrEdgeWall("ggf", -2));
            Assert.IsTrue(Vocabulary.OnMapOrEdgeWall("HggH", 3));
            Assert.IsFalse(Vocabulary.OnMapOrEdgeWall("HggH", 4));
            Assert.IsFalse(Vocabulary.OnMapOrEdgeWall("HggH", -1));
            Assert.IsFalse(Vocabulary.OnMapOrEdgeWall(null, 0), "no lower floor");
        }

        [Test]
        public void ACardUsesAConditionOnEitherSide()
        {
            Assert.IsTrue(Rule.Parse("IF NOT ground2 THEN bigjump").Uses(Condition.Ground2));
            Assert.IsTrue(Rule.Parse("IF pit AND NOT ground2 THEN bigjump").Uses(Condition.Ground2));
            Assert.IsTrue(Rule.Parse("IF ground2 AND pit THEN jump").Uses(Condition.Ground2));
            Assert.IsFalse(Rule.Parse("IF pit THEN jump").Uses(Condition.Ground2));
            Assert.IsFalse(Rule.Parse("IF pit THEN jump").Uses(Condition.Ground), "the unused second side of a plain card");
        }

        [Test]
        public void ABigJumpFromATrueGroundTwoCardSaysItWentTooFar()
        {
            // The card most players tried first on 1-3: without NOT it is true at the start, where a Jump would land,
            // and its Big Jump comes down in the next pit.
            var level = LevelDatabase.Get("1-3");
            var rules = Rule.ParseList(new[] { "IF ground2 THEN bigjump", "IF NOT ground THEN jump" });
            var result = Simulator.Run(level, rules);
            Assert.AreEqual(Outcome.Pit, result.Outcome);
            Assert.IsTrue(result.Frames.Last().GroundTwoAhead);
            Assert.AreEqual(GuideText.SightEarlyLine, GuideText.DeathLine(level, rules, result, 0));
            // The next failed run gets the level's own line again.
            Assert.AreEqual(level.Guide.DeathLines[Outcome.Pit][1], GuideText.DeathLine(level, rules, result, 1));
        }

        [Test]
        public void AWalkIntoAPitNextToAFalseGroundTwoCardSaysItStayedQuiet()
        {
            var level = LevelDatabase.Get("1-3");
            var rules = Rule.ParseList(new[] { "IF ground2 THEN jump" });
            var result = Simulator.Run(level, rules);
            Assert.AreEqual(Outcome.Pit, result.Outcome);
            Assert.IsFalse(result.Frames.Last().GroundTwoAhead);
            Assert.AreEqual(GuideText.SightQuietLine, GuideText.DeathLine(level, rules, result, 0));
        }

        [Test]
        public void TheLinesAreOnlyForAPlainCardWithoutNot()
        {
            var level = LevelDatabase.Get("1-3");
            // With NOT the card is true at the wide gap; this run falls at the narrow one instead.
            var negated = Rule.ParseList(new[] { "IF NOT ground2 THEN bigjump" });
            Assert.IsEmpty(GuideText.SightLine(negated, Simulator.Run(level, negated)));
            // No Ground 2 ahead card at all.
            var none = Rule.ParseList(new[] { "IF wall THEN jump" });
            Assert.IsEmpty(GuideText.SightLine(none, Simulator.Run(level, none)));
            // A winning run has nothing to explain.
            Assert.IsEmpty(GuideText.SightLine(level.Solution, Simulator.Run(level, level.Solution)));
        }

        [Test]
        public void TheIntroShowsGroundTwoAheadFalseThenTrue()
        {
            // First panel, no NOT: nothing to land on from the first tile (the card stays quiet), ground from the next.
            var demo = LevelDatabase.Get("1-3").Guide.NewItems[0];
            Assert.IsTrue(demo.Rules.All(r => r.Uses(Condition.Ground2) && !r.Negate));
            var r1 = Simulator.Run(demo.Map, demo.Start, demo.Dir, demo.Qi, demo.Rules, true, demo.Steps, demo.Lower);
            Assert.IsFalse(r1.Frames[0].GroundTwoAhead);
            Assert.AreEqual(-1, r1.Frames[0].FiredRule);
            Assert.IsTrue(r1.Frames[1].GroundTwoAhead);
            Assert.AreEqual(ActionType.Jump, r1.Frames[1].Action);
        }

        [Test]
        public void TheIntroThenShowsNotAtAWideGap()
        {
            var demo = LevelDatabase.Get("1-3").Guide.NewItems[1];
            var r = Simulator.Run(demo.Map, demo.Start, demo.Dir, demo.Qi, demo.Rules, true, demo.Steps, demo.Lower);
            Assert.IsFalse(r.Frames[0].GroundTwoAhead);
            Assert.AreEqual(ActionType.BigJump, r.Frames[0].Action);
        }
    }
}
