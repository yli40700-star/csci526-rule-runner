using System.Collections.Generic;
using System.Linq;

namespace RuleRunner.Core
{
    /// <summary>Picks the one-line message shown after a failed run.</summary>
    public static class GuideText
    {
        static readonly Dictionary<Outcome, string[]> Fallback = new Dictionary<Outcome, string[]>
        {
            { Outcome.Pit, new[] { "The ground ended before your plan did." } },
            { Outcome.Spike, new[] { "Something sharp was waiting where you landed." } },
            { Outcome.Trap, new[] { "It was up. You were early." } },
            { Outcome.Timeout, new[] { "It's still out there, doing exactly what you told it." } },
        };

        /// <param name="failCount">How many failed runs on this level so far (0 for the first), used to rotate lines.</param>
        public static string DeathLine(LevelDef level, IList<Rule> rules, RunResult result, int failCount)
        {
            if (result.Won) return "";
            var g = level.Guide ?? new LevelGuide();

            if (!string.IsNullOrEmpty(g.PreviousLine) && SameRules(rules, level.PreviousSolution))
                return g.PreviousLine;
            // A run stopped early because it would repeat forever says why, before any other line.
            string loop = LoopLine(level, result);
            if (loop.Length > 0) return loop;
            if (result.RanOutOfQi && !string.IsNullOrEmpty(g.QiLine))
                return g.QiLine;

            if (g.DeathLines.TryGetValue(result.Outcome, out var lines) && lines.Count > 0)
                return lines[failCount % lines.Count];
            if (result.RanOutOfQi) return "You ran out of Energy before you ran out of course.";
            return Fallback.TryGetValue(result.Outcome, out var fb) ? fb[failCount % fb.Length] : "";
        }

        /// <summary>What a looping run is doing ("" when it did not loop).</summary>
        public static string LoopLine(LevelDef level, RunResult result)
        {
            if (result.Loop == LoopKind.BackAndForth)
                return "Back and forth forever. Does a Turn card fire at the wrong wall?";
            if (result.Loop != LoopKind.Stuck) return "";
            if (!StuckAtHighWall(level, result)) return "Stuck at a wall. A Jump clears a low wall, but can't land on one.";
            return result.RanOutOfQi
                ? "Stuck at a high wall, out of Energy to Turn. Was it spent too early?"
                : "Stuck at a high wall. Nothing jumps it: Turn faces the other way.";
        }

        /// <summary>True when a stuck run is stuck at a high wall (or the map's edge), false for a low wall.</summary>
        public static bool StuckAtHighWall(LevelDef level, RunResult result)
        {
            if (!result.HasStuckTile || result.StuckAt < 0) return true;   // off the map: the edge is a high wall
            string row = result.StuckFloor == 1 && !string.IsNullOrEmpty(level?.Lower) ? level.Lower : level?.Map;
            return row == null || result.StuckAt >= row.Length || row[result.StuckAt] != Vocabulary.LowWall;
        }

        public static bool SameRules(IList<Rule> a, IList<Rule> b) =>
            a != null && b != null && a.Count == b.Count && a.SequenceEqual(b);
    }
}
