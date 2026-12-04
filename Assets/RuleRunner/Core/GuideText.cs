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
            // A card that could not pay explains the run first, also when the runner then walked into a wall and got stuck
            // there: the wall is not what went wrong.
            if (result.RanOutOfQi && !string.IsNullOrEmpty(g.QiLine))
                return g.QiLine;
            // A run stopped early because it would repeat forever says why. Every such run is a timeout, so on a level
            // with its own timeout lines the two take turns: the general reason first, then the level's own hint.
            string loop = LoopLine(level, result);
            if (loop.Length > 0)
            {
                if (failCount % 2 == 0 || !g.DeathLines.TryGetValue(Outcome.Timeout, out var own) || own.Count == 0)
                    return loop;
                return own[(failCount / 2) % own.Count];
            }

            // What a Ground 2 tiles ahead card saw at the fall, every other failed run so the level's own lines still come up.
            string sight = SightLine(rules, result);
            if (sight.Length > 0 && failCount % 2 == 0) return sight;

            if (g.DeathLines.TryGetValue(result.Outcome, out var lines) && lines.Count > 0)
                return lines[failCount % lines.Count];
            if (result.RanOutOfQi) return "You ran out of Energy before you ran out of course.";
            return Fallback.TryGetValue(result.Outcome, out var fb) ? fb[failCount % fb.Length] : "";
        }

        public const string SightQuietLine = "Ground 2 tiles ahead was false there (no ground to land on), so its card stayed quiet.";
        public const string SightEarlyLine = "Ground 2 tiles ahead was true there: a Jump would have landed. The Big Jump went too far.";

        /// <summary>
        /// A fall that a plain Ground 2 tiles ahead card (no NOT, no AND) explains, with what the card saw there, or "".
        /// Either the card was false where the player wanted it to act, and the runner walked in; or it was true, with
        /// ground to land on, and its Big Jump carried the runner past that ground.
        /// </summary>
        public static string SightLine(IList<Rule> rules, RunResult result)
        {
            if (rules == null || result.Frames.Count == 0) return "";
            if (result.Outcome != Outcome.Pit && result.Outcome != Outcome.Spike) return "";
            bool Plain(Rule r) => !r.And && r.Condition == Condition.Ground2 && !r.Negate;
            var last = result.Frames[result.Frames.Count - 1];
            if (last.FiredRule >= 0)
            {
                var fired = rules[last.FiredRule];
                return Plain(fired) && fired.Action == ActionType.BigJump ? SightEarlyLine : "";
            }
            bool walked = last.StarvedRule < 0 && last.HoldingRule < 0;
            return walked && !last.GroundTwoAhead && rules.Any(Plain) ? SightQuietLine : "";
        }

        /// <summary>
        /// The Hint button's label for hint number next (from 1) of total. The last step gives the whole answer, so it
        /// says so: playtesters did not know the button would go that far. It puts the solution's cards in the slots, in
        /// the chapters and in the tutorial.
        /// </summary>
        public static string HintLabel(int next, int total) => next >= total ? "Apply solution" : "Hint " + next + "/" + total;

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
