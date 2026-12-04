using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RuleRunner.Core;
using RuleRunner.Levels;

namespace RuleRunner.Tests
{
    /// <summary>Design doc section 6.1: every level's reference solution and design intent.</summary>
    public class LevelSolutionTests
    {
        static IEnumerable<string> PlayableLevelIds() =>
            LevelDatabase.All.Where(l => l.Playable).Select(l => l.Id);

        [TestCaseSource(nameof(PlayableLevelIds))]
        public void ReferenceSolutionWinsWithExpectedQi(string id)
        {
            var level = LevelDatabase.Get(id);
            var result = Simulator.Run(level, level.Solution);
            Assert.AreEqual(Outcome.Win, result.Outcome, "Reference solution should clear " + id);
            Assert.AreEqual(level.SolutionQiLeft, result.QiLeft, "Qi left after clearing " + id);
        }

        [TestCaseSource(nameof(PlayableLevelIds))]
        public void PreviousSolutionBehavesAsDesigned(string id)
        {
            var level = LevelDatabase.Get(id);
            var result = Simulator.Run(level, level.PreviousSolution);
            Assert.AreEqual(level.PreviousExpected, result.Outcome,
                "Previous solution [" + Rule.JoinIds(level.PreviousSolution) + "] on " + id);
        }

        // Explicit table from the design doc, so a JSON edit cannot silently change the intent.
        [TestCase("1-1", "timeout")]   // T4's card looks for pits: the runner walks into the first wall
        [TestCase("1-2", "pit")]       // 1-1's card looks for walls: there are none, and the runner walks into the first gap
        [TestCase("1-3", "timeout")]   // 1-2's cards have nothing for a wall with ground behind it
        [TestCase("1-4", "pit")]       // 1-3's cards see the orb as ground two ahead and walk into the narrow gap
        [TestCase("1-5", "timeout")]   // 1-4's cards take both orbs but have nothing for the last wall
        [TestCase("2-0", "pit")]
        [TestCase("2-1", "timeout")]
        [TestCase("2-2", "timeout")]   // 2-1's cards try to jump the edge
        [TestCase("2-3", "pit")]       // 2-2's cards Jump the wide gap
        [TestCase("2-4", "pit")]
        [TestCase("3-1", "timeout")]   // 2-4's cards
        [TestCase("3-2", "pit")]   // Turn Around's cards
        [TestCase("3-3", "pit")]   // Make Your Own Pit's cards
        [TestCase("3-4", "timeout")]   // Double Back's cards
        [TestCase("3-5", "pit")]   // Trapdoor's cards
        [TestCase("3-6", "timeout")]   // Up or Down's cards
        [TestCase("3-7", "spike")]   // Two Floors's cards
        [TestCase("3-8", "spike")]   // Stay Broke's cards
        [TestCase("3-9", "spike")]   // Leave One Standing's cards
        public void PreviousExpectedMatchesDesignDoc(string id, string expected)
        {
            Assert.AreEqual(Vocabulary.ParseOutcome(expected), LevelDatabase.Get(id).PreviousExpected);
        }

        [TestCase("1-1", 1)]   // chapter 1 leaves 1 Energy to spare as well
        [TestCase("1-2", 1)]
        [TestCase("1-3", 1)]
        [TestCase("1-4", 1)]
        [TestCase("1-5", 1)]
        [TestCase("2-0", 0)]
        [TestCase("2-1", 1)]   // chapter 2 leaves 1 Energy to spare
        [TestCase("2-2", 1)]
        [TestCase("2-3", 1)]
        [TestCase("2-4", 1)]
        [TestCase("3-1", 0)]
        [TestCase("3-2", 0)]
        [TestCase("3-3", 0)]
        [TestCase("3-4", 0)]
        [TestCase("3-5", 1)]
        [TestCase("3-6", 0)]
        [TestCase("3-7", 0)]
        [TestCase("3-8", 0)]
        [TestCase("3-9", 2)]
        public void SolutionQiMatchesDesignDoc(string id, int qiLeft)
        {
            Assert.AreEqual(qiLeft, LevelDatabase.Get(id).SolutionQiLeft);
        }
    }
}
