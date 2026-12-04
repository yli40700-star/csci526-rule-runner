using System.Linq;
using NUnit.Framework;
using RuleRunner.Core;
using RuleRunner.Levels;

namespace RuleRunner.Tests
{
    /// <summary>
    /// Cards only appear in the level that first needs them (in the chapters; the tutorial teaches its own subset first),
    /// and each new card's demo plays cleanly.
    /// </summary>
    public class CardIntroductionTests
    {
        static string FirstLevelWith(System.Func<LevelDef, bool> has) =>
            LevelDatabase.All.Where(l => l.Playable && !l.Tutorial).First(has).Id;

        // Chapter 1 starts with walls alone (and Pit ahead from the tutorial), brings Ground 2 tiles ahead in 1-2, and offers
        // Ground ahead again only in its final level; spikes wait for chapter 2.
        [TestCase(Condition.Pit, "1-1")]
        [TestCase(Condition.Ground, "1-5")]
        [TestCase(Condition.Spike, "2-1")]
        [TestCase(Condition.Wall, "1-1")]
        [TestCase(Condition.Ground2, "1-2")]
        public void ConditionFirstAppears(Condition c, string level) =>
            Assert.AreEqual(level, FirstLevelWith(l => l.Conditions.Contains(c)));

        [TestCase(ActionType.Jump, "1-1")]
        [TestCase(ActionType.BigJump, "1-1")]
        [TestCase(ActionType.Turn, "2-2")]   // with its intro card, in a level that teaches only Turn
        [TestCase(ActionType.Walk, "2-3")]
        public void ActionFirstAppears(ActionType a, string level) =>
            Assert.AreEqual(level, FirstLevelWith(l => l.Actions.Contains(a)));

        [Test]
        public void TrapsAndWaitAreNotOffered()
        {
            Assert.IsFalse(LevelDatabase.All.Any(l => l.Conditions.Contains(Condition.Trap) || l.Actions.Contains(ActionType.Wait)));
        }

        [Test]
        public void Chapter1TeachesEachNewThingUntilItIsCleared()
        {
            // Five levels: low walls (1-1), Ground 2 tiles ahead (1-2) and the Energy orb (1-4) arrive with intro cards that
            // open until the level is cleared; 1-3 (walls and gaps together) and the final 1-5 bring nothing new and open
            // straight into play.
            var chapter = LevelDatabase.All.Where(l => l.Chapter == 1).ToList();
            CollectionAssert.AreEqual(new[] { "1-1", "1-2", "1-3", "1-4", "1-5" }, chapter.Select(l => l.Id).ToArray());
            var teaching = new[] { "1-1", "1-2", "1-4" };
            foreach (var l in chapter)
            {
                bool teaches = teaching.Contains(l.Id);
                Assert.AreEqual(teaches, l.HasIntro, l.Id);
                if (teaches) Assert.IsTrue(l.IntroUntilCleared && l.Guide.NewItems.Count > 0, l.Id);
            }
            Assert.AreEqual("1-4", LevelDatabase.All.First(l => l.Map.Contains(Vocabulary.Orb)).Id, "the orb arrives with its intro card");
        }

        [Test]
        public void NotIsTaughtInTheTutorialBeforeChapter1()
        {
            // T2 has the NOT button from the start, as in the chapters.
            Assert.AreEqual("T2", LevelDatabase.All.First(l => l.NotOptions.Count > 0 || l.AllowNot).Id);
            Assert.AreEqual("T2", LevelDatabase.All.First(l => l.AllowNot).Id);
            Assert.AreEqual("1-1", FirstLevelWith(l => l.AllowNot));
        }

        [Test]
        public void EveryLevelAfterT1HasTheNotButton()
        {
            // Once T2 has taught it, the NOT button stays on every card, in the chapters and in the lessons and guides that
            // the tutorial screen plays (it reads AllowNot too). Only T1 comes before it.
            var withoutNot = LevelDatabase.All.Where(l => !l.AllowNot).Select(l => l.Id).ToList();
            CollectionAssert.AreEqual(new[] { "T1" }, withoutNot);
        }

        [Test]
        public void LevelWithoutNotNeverOffersANotCard()
        {
            foreach (var level in LevelDatabase.All.Where(l => !l.AllowNot))
                Assert.IsFalse(LevelAnalyzer.CardPool(level).Any(r => r.Negate && !level.NotOptions.Contains(r.Condition)), level.Id);
        }

        [Test]
        public void AndIsTaughtByTheGuideAndChapter2HasNoOtherIntros()
        {
            Assert.AreEqual("2-0", LevelDatabase.All.First(l => l.AllowAnd).Id, "the AND guide comes first");
            Assert.AreEqual("2-1", FirstLevelWith(l => l.AllowAnd));
            Assert.IsFalse(LevelDatabase.Get("2-1").HasIntro);
            Assert.IsFalse(LevelDatabase.Get("2-3").HasIntro);
            Assert.IsFalse(LevelDatabase.Get("2-4").HasIntro);
            var turn = LevelDatabase.Get("2-2");
            Assert.IsTrue(turn.HasIntro && turn.IntroUntilCleared, "2-2 introduces Turn until it is cleared");
            Assert.AreEqual(1, turn.Guide.NewItems.Count);
        }

        [Test]
        public void IntroCardsShowOneNewThingWithAShortLine()
        {
            // Chapter intro cards look like the tutorial popups: one new thing, a "NEW: ..." title and one short line.
            var withIntro = LevelDatabase.All.Where(l => !l.Tutorial && l.HasIntro).Select(l => l.Id).ToArray();
            CollectionAssert.AreEqual(new[] { "1-1", "1-2", "1-4", "2-2", "3-1", "3-3" }, withIntro);
            foreach (var id in withIntro)
            {
                var items = LevelDatabase.Get(id).Guide.NewItems;
                Assert.AreEqual(1, items.Count, id + ": one new thing per card");
                StringAssert.StartsWith("NEW: ", items[0].Title, id);
                Assert.AreEqual(items[0].Title.ToUpperInvariant(), items[0].Title, id + ": title in capitals");
                Assert.LessOrEqual(items[0].Line.Split(' ').Length, 8, id + ": one short line");
                Assert.IsTrue(!items[0].ShowCard || items[0].Rules.Count > 0, id + ": a card to show");
            }
            var withCard = withIntro.Where(id => LevelDatabase.Get(id).Guide.NewItems[0].ShowCard).ToArray();
            CollectionAssert.AreEqual(new[] { "1-1", "1-2", "2-2" }, withCard, "the new cards; the rest are new tiles");
        }

        [Test]
        public void LevelWithoutAndNeverOffersAnAndCard()
        {
            foreach (var level in LevelDatabase.All.Where(l => !l.AllowAnd))
                Assert.IsFalse(LevelAnalyzer.CardPool(level).Any(r => r.And), level.Id);
        }

        [Test]
        public void EveryNewDemoRunsWithoutDying()
        {
            bool Offered(LevelDef level, Condition c) => level.Conditions.Contains(c) || c == Condition.Ground;
            foreach (var level in LevelDatabase.All)
                foreach (var d in level.Guide.NewItems)
                {
                    var r = Simulator.Run(d.Map, d.Start, d.Dir, d.Qi, d.Rules, true, d.Steps, d.Lower);
                    bool ok = r.Outcome == Outcome.Win || r.Outcome == Outcome.Timeout;
                    Assert.AreEqual(!d.ExpectFailure, ok, level.Id + " demo '" + d.Title + "' ends with " + r.Outcome);
                    Assert.IsTrue(d.Rules.All(rule => Offered(level, rule.Condition) && (!rule.And || Offered(level, rule.Condition2))),
                        level.Id + " demo uses a condition the level does not offer");
                    Assert.IsTrue(level.AllowAnd || d.Rules.All(rule => !rule.And), level.Id + " demo uses AND before it is introduced");
                }
        }
    }
}
