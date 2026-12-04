using NUnit.Framework;
using RuleRunner.Core;

namespace RuleRunner.Tests
{
    /// <summary>The "easy to get wrong" details from design doc section 3.5, on tiny hand-made maps.</summary>
    public class SimulatorRuleTests
    {
        static Rule R(string text) => Rule.Parse(text);

        static RunResult Run(string map, int qi, params string[] rules) =>
            Simulator.Run(map, 0, 1, qi, Rule.ParseList(rules));

        [Test]
        public void NoRulesWalksToFinish()
        {
            var r = Run("gggf", 0);
            Assert.AreEqual(Outcome.Win, r.Outcome);
            Assert.AreEqual(3, r.Steps);
        }

        [Test]
        public void JumpOverSpikeOnlyLandingMatters()
        {
            // Jump from 0 passes over the spike at 1 and lands on 2.
            Assert.AreEqual(Outcome.Win, Run("gsgf", 1, "IF spike THEN jump").Outcome);
        }

        [Test]
        public void BlockedJumpStillCostsQi()
        {
            // Landing cell is a low wall: blocked, qi spent, runner stays.
            var r = Simulator.Run("ggw", 0, 1, 1, new[] { R("IF ground THEN jump") }, maxSteps: 1);
            Assert.AreEqual(0, r.QiLeft);
            Assert.AreEqual(0, r.Frames[0].X);
            Assert.IsTrue(r.Frames[0].Blocked);
        }

        [Test]
        public void JumpCannotPassHighWallButCanPassLowWall()
        {
            Assert.AreEqual(Outcome.Win, Run("gwgf", 1, "IF wall THEN jump").Outcome);
            var r = Simulator.Run("gHgf", 0, 1, 1, new[] { R("IF wall THEN jump") }, maxSteps: 1);
            Assert.IsTrue(r.Frames[0].Blocked);
        }

        [Test]
        public void WalkingIntoWallStaysPutAndStopsEarly()
        {
            // Still a Timeout (it can never get past), but the run stops as soon as it is stuck.
            var r = Run("ggw", 0);
            Assert.AreEqual(Outcome.Timeout, r.Outcome);
            Assert.AreEqual(LoopKind.Stuck, r.Loop);
            Assert.Less(r.Steps, Vocabulary.MaxSteps);
        }

        [Test]
        public void OutsideMapIsHighWall()
        {
            var r = Simulator.Run("gg", 1, 1, 0, null, maxSteps: 3);
            Assert.AreEqual(1, r.Frames[r.Frames.Count - 1].X);
            Assert.AreEqual(Outcome.Timeout, r.Outcome);
        }

        [Test]
        public void StandingOnTrapIsSafeEnteringRaisedTrapKills()
        {
            // t=0: walk 0->1 (T at 1, trapUp(0) true) -> dies.
            Assert.AreEqual(Outcome.Trap, Run("gTgf", 0).Outcome);
            // Start ON the trap at t=0: trap is up but we did not enter it.
            var r = Simulator.Run("gTgf", 1, 1, 0, null);
            Assert.AreEqual(Outcome.Win, r.Outcome);
        }

        [Test]
        public void TrapUsesStepTimeBeforeIncrement()
        {
            // Walk 0->1 at t=0, 1->2 at t=1 (trap up -> die).
            Assert.AreEqual(Outcome.Trap, Run("ggTf", 0).Outcome);
            // Walk 0->1, 1->2, 2->3 at t=2 (trap down -> safe).
            Assert.AreEqual(Outcome.Win, Run("gggTf", 0).Outcome);
        }

        [Test]
        public void WaitCostsOneQiAndHoldsUntilTrapDrops()
        {
            // t=0 trap up: Wait fires (1 qi). t=1 still up: hold, no cost, no card checked.
            // t=2 trap down: walk onto it safely.
            var r = Simulator.Run("gTgf", 0, 1, 1, new[] { R("IF trap THEN wait") });
            Assert.AreEqual(Outcome.Win, r.Outcome);
            Assert.AreEqual(0, r.QiLeft);
            Assert.AreEqual(0, r.Frames[0].FiredRule);
            Assert.AreEqual(0, r.Frames[1].HoldingRule);
            Assert.AreEqual(-1, r.Frames[1].FiredRule);
            Assert.AreEqual(1, r.Hits[0]);
            Assert.AreEqual(1, r.Frames[2].X);
        }

        [Test]
        public void WaitWithoutTrapAheadIsASingleStep()
        {
            var r = Simulator.Run("gggf", 0, 1, 5, new[] { R("IF ground THEN wait") }, maxSteps: 3);
            Assert.AreEqual(2, r.QiLeft, "each step pays again: no trap means no hold");
            Assert.AreEqual(-1, r.Frames[1].HoldingRule);
        }

        [Test]
        public void OrbAddsQiCanExceedStartAndBecomesGround()
        {
            var r = Simulator.Run("gogf", 0, 1, 1, null);
            Assert.AreEqual(Outcome.Win, r.Outcome);
            Assert.AreEqual(3, r.QiLeft);
            Assert.IsTrue(r.Frames[0].CollectedOrb);
        }

        [Test]
        public void NotEnoughQiFallsBackToWalkAndStopsChecking()
        {
            // Rule 1 holds but costs 1 with 0 qi: walk, and rule 2 is not consulted.
            var r = Run("gpgf", 0, "IF pit THEN jump", "IF NOT ground THEN wait");
            Assert.AreEqual(Outcome.Pit, r.Outcome);
            Assert.IsTrue(r.RanOutOfQi);
            Assert.AreEqual(0, r.Frames[0].StarvedRule);
            Assert.AreEqual(-1, r.Frames[0].FiredRule);
        }

        [Test]
        public void OnlyFirstTrueRuleFiresAndHitsAreCounted()
        {
            var r = Run("gpgpgf", 5, "IF pit THEN jump", "IF NOT ground THEN bigjump");
            Assert.AreEqual(Outcome.Win, r.Outcome);
            CollectionAssert.AreEqual(new[] { 2, 0 }, r.Hits);
            Assert.AreEqual(3, r.QiLeft);
        }

        [Test]
        public void TurnFlipsDirectionWithoutMoving()
        {
            var r = Simulator.Run("fggH", 1, 1, 1, new[] { R("IF wall THEN turn") });
            Assert.AreEqual(Outcome.Win, r.Outcome);
            Assert.AreEqual(2, r.Frames[1].X);
            Assert.AreEqual(-1, r.Frames[1].Dir);
        }

        [Test]
        public void NegationAndGround2()
        {
            Assert.IsTrue(Simulator.Test("gpg".ToCharArray(), Condition.Ground2, 0, 1, 0));
            Assert.IsFalse(Simulator.Test("gpp".ToCharArray(), Condition.Ground2, 0, 1, 0));
            Assert.IsTrue(Simulator.Test("gp".ToCharArray(), Condition.Wall, 1, 1, 0), "edge of map is a wall");
        }

        [Test]
        public void RuleParseRoundTrip()
        {
            foreach (var text in new[] { "IF pit THEN jump", "IF NOT ground2 THEN bigjump", "IF trap THEN wait" })
                Assert.AreEqual(text, R(text).ToIdString());
            Assert.AreEqual("IF NOT Ground ahead THEN Jump", R("IF NOT ground THEN jump").ToDisplayString());
        }

        [Test]
        public void AndCardNeedsBothConditions()
        {
            var card = R("IF pit AND ground2 THEN jump");
            Assert.IsTrue(Simulator.Holds("gpg".ToCharArray(), card, 0, 1, 0));
            Assert.IsFalse(Simulator.Holds("gpp".ToCharArray(), card, 0, 1, 0), "second condition is false");
            Assert.IsFalse(Simulator.Holds("ggg".ToCharArray(), card, 0, 1, 0), "first condition is false");
        }

        [Test]
        public void AndCardNegatesEachSideOnItsOwn()
        {
            var card = R("IF pit AND NOT ground2 THEN bigjump");
            Assert.IsTrue(Simulator.Holds("gpp".ToCharArray(), card, 0, 1, 0));
            Assert.IsFalse(Simulator.Holds("gpg".ToCharArray(), card, 0, 1, 0));

            var both = R("IF NOT ground AND NOT ground2 THEN bigjump");
            Assert.IsTrue(Simulator.Holds("gsp".ToCharArray(), both, 0, 1, 0));
            Assert.IsFalse(Simulator.Holds("gsg".ToCharArray(), both, 0, 1, 0));
        }

        [Test]
        public void AndCardCostsOneExtraQi()
        {
            Assert.AreEqual(1, R("IF pit THEN jump").Cost);
            Assert.AreEqual(2, R("IF pit AND ground2 THEN jump").Cost);
            Assert.AreEqual(4, R("IF pit AND NOT ground2 THEN bigjump").Cost);
            Assert.AreEqual(1, R("IF ground AND ground2 THEN walk").Cost, "even Walk costs 1 on an AND card");

            var r = Run("gpgf", 2, "IF pit AND ground2 THEN jump");
            Assert.AreEqual(Outcome.Win, r.Outcome);
            Assert.AreEqual(0, r.QiLeft);
        }

        [Test]
        public void AndCardWithoutEnoughQiFallsBackToWalk()
        {
            // The jump costs 1 but the AND card 2: with 1 qi it is starved and the runner walks into the pit.
            var r = Run("gpgf", 1, "IF pit AND ground2 THEN jump");
            Assert.AreEqual(Outcome.Pit, r.Outcome);
            Assert.IsTrue(r.RanOutOfQi);
            Assert.AreEqual(0, r.Frames[0].StarvedRule);
            Assert.AreEqual(1, r.QiLeft);
        }

        [Test]
        public void AndCardParseRoundTripAndSideOrder()
        {
            foreach (var text in new[] { "IF pit AND ground2 THEN jump", "IF NOT ground AND NOT ground2 THEN bigjump" })
                Assert.AreEqual(text, R(text).ToIdString());
            Assert.AreEqual("IF Pit ahead AND NOT Ground 2 tiles ahead THEN Big Jump",
                R("IF pit AND NOT ground2 THEN bigjump").ToDisplayString());

            // Both sides must hold, so A AND B is the same card as B AND A.
            Assert.AreEqual(R("IF pit AND NOT ground2 THEN jump"), R("IF NOT ground2 AND pit THEN jump"));
            Assert.AreEqual(R("IF pit AND NOT ground2 THEN jump").GetHashCode(),
                R("IF NOT ground2 AND pit THEN jump").GetHashCode());
            Assert.AreNotEqual(R("IF pit THEN jump"), R("IF pit AND ground2 THEN jump"));
            Assert.AreEqual(R("IF pit AND ground2 THEN jump"), R("IF pit AND ground2 THEN jump").Clone());
        }

        [TestCase("IF pit AND THEN jump")]
        [TestCase("IF pit AND NOT THEN jump")]
        [TestCase("IF pit AND ground2 jump")]
        public void AndCardParseRejectsBrokenText(string text)
        {
            Assert.Throws<System.FormatException>(() => R(text));
        }

        // ---------- runs that would repeat forever stop early (still Timeout) ----------

        [Test]
        public void WalkingIntoALowWallStopsAtOnceAsStuck()
        {
            var r = Run("gwgf", 0);
            Assert.AreEqual(Outcome.Timeout, r.Outcome);
            Assert.AreEqual(LoopKind.Stuck, r.Loop);
            Assert.AreEqual(1, r.StuckAt);
            Assert.Less(r.Steps, 5);
        }

        [Test]
        public void AJumpThatWouldLandOnAWallIsStuckAtThatWall()
        {
            // 1-1's trap: "IF ground THEN jump" from tile 0 aims at the wall on tile 2. Once the Energy is gone it walks
            // into nothing, so the X goes on the wall it could not land on.
            var r = Run("ggwgf", 3, "IF ground THEN jump");
            Assert.AreEqual(Outcome.Timeout, r.Outcome);
            Assert.AreEqual(LoopKind.Stuck, r.Loop);
            Assert.AreEqual(2, r.StuckAt);
        }

        [Test]
        public void TheMapEdgeIsAHighWallOffTheMap()
        {
            var r = Run("ggg", 0);
            Assert.AreEqual(LoopKind.Stuck, r.Loop);
            Assert.IsTrue(r.HasStuckTile);
            Assert.AreEqual(3, r.StuckAt, "the right edge, drawn just past the last tile");
            Assert.IsTrue(GuideText.StuckAtHighWall(new LevelDef { Map = "ggg" }, r));
        }

        [Test]
        public void ARunStoppedEarlySaysWhyNotOutOfTime()
        {
            // The failed-run card and the run log both use this text, so they say the same thing.
            var stuck = Run("ggg", 0);
            Assert.AreEqual(Outcome.Timeout, stuck.Outcome);
            Assert.AreEqual("Stuck at a wall", Vocabulary.Describe(stuck));
            Assert.AreEqual("Out of time", Vocabulary.Describe(stuck.Outcome), "the outcome alone still reads as a timeout");
            Assert.AreEqual("Fell into a pit", Vocabulary.Describe(Run("gpf", 0)));
        }

        [Test]
        public void TheLeftEdgeIsTileMinusOne()
        {
            var r = Simulator.Run("gggf", 1, -1, 0, new System.Collections.Generic.List<Rule>());   // facing left, walks into the left edge
            Assert.AreEqual(LoopKind.Stuck, r.Loop);
            Assert.AreEqual(-1, r.StuckAt);
            Assert.IsTrue(r.HasStuckTile);
        }

        [Test]
        public void TurningAtEveryWallEndsStuckOnceTheEnergyIsGone()
        {
            // Each Turn costs 1, so bouncing between the low wall and the edge never repeats a state until the
            // Energy is spent (2-2's timeouts); then the Turn card cannot pay and the runner is stuck at a wall.
            var r = Run("gggwgf", 5, "IF wall THEN turn");
            Assert.AreEqual(Outcome.Timeout, r.Outcome);
            Assert.AreEqual(LoopKind.Stuck, r.Loop);
            Assert.IsTrue(r.RanOutOfQi);
            Assert.AreEqual(0, r.QiLeft);
        }

        [Test]
        public void WaitingForATrapIsNotALoop()
        {
            // Holding on a Wait card stays in place for a few steps, then walks on: no early stop.
            var r = Run("gTgf", 1, "IF trap THEN wait");
            Assert.AreEqual(Outcome.Win, r.Outcome);
            Assert.AreEqual(LoopKind.None, r.Loop);
        }
    }
}
