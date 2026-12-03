using System;

namespace RuleRunner.Core
{
    /// <summary>Conditions a rule card can test. All are relative to the runner's facing direction.</summary>
    public enum Condition { Ground, Pit, Spike, Wall, Ground2, Trap }

    /// <summary>Actions a rule card can trigger.</summary>
    public enum ActionType { Walk, Jump, BigJump, Turn, Wait }

    /// <summary>How a run ended. Running only appears on intermediate frames.</summary>
    public enum Outcome { Running, Win, Pit, Spike, Trap, Timeout }

    /// <summary>Map characters and the ID / display / cost tables from the design doc (section 3).</summary>
    public static class Vocabulary
    {
        public const char Ground = 'g';
        public const char Pit = 'p';
        public const char Spike = 's';
        public const char LowWall = 'w';
        public const char HighWall = 'H';
        public const char Trap = 'T';
        public const char Orb = 'o';
        public const char Finish = 'f';
        /// <summary>
        /// Cracked ground (chapter 3): standable, but once the runner leaves it (walk or jump) it falls away
        /// and becomes a pit for the rest of the run.
        /// </summary>
        public const char Crumble = 'c';

        public const int OrbQi = 2;
        public const int MaxSteps = 90;
        /// <summary>An AND card costs this much more than its action each time it fires.</summary>
        public const int AndExtraQi = 1;

        public static bool IsStandable(char c) => c == Ground || c == Orb || c == Finish || c == Trap || c == Crumble;
        public static bool IsWall(char c) => c == LowWall || c == HighWall;

        /// <summary>
        /// True for a tile of the row, and for the one edge wall that stands next to each end of it. An end that is a
        /// high wall already has no extra wall next to it (as MapView draws them). Further out there is nothing to show.
        /// </summary>
        public static bool OnMapOrEdgeWall(string row, int x)
        {
            if (string.IsNullOrEmpty(row)) return false;
            int first = row[0] != HighWall ? -1 : 0;
            int last = row[row.Length - 1] != HighWall ? row.Length : row.Length - 1;
            return x >= first && x <= last;
        }

        /// <summary>
        /// Traps are up for 2 steps, then down for 2 steps.
        /// A Wait card costs 1 qi once and holds the runner until the trap ahead is down.
        /// </summary>
        public static bool TrapUp(int t) => (t % 4) < 2;

        public static int Cost(ActionType a)
        {
            switch (a)
            {
                case ActionType.Walk: return 0;
                case ActionType.Jump: return 1;
                case ActionType.BigJump: return 3;
                case ActionType.Turn: return 1;
                case ActionType.Wait: return 1;
                default: throw new ArgumentOutOfRangeException(nameof(a));
            }
        }

        public static string Id(Condition c)
        {
            switch (c)
            {
                case Condition.Ground: return "ground";
                case Condition.Pit: return "pit";
                case Condition.Spike: return "spike";
                case Condition.Wall: return "wall";
                case Condition.Ground2: return "ground2";
                case Condition.Trap: return "trap";
                default: throw new ArgumentOutOfRangeException(nameof(c));
            }
        }

        public static string Id(ActionType a)
        {
            switch (a)
            {
                case ActionType.Walk: return "walk";
                case ActionType.Jump: return "jump";
                case ActionType.BigJump: return "bigjump";
                case ActionType.Turn: return "turn";
                case ActionType.Wait: return "wait";
                default: throw new ArgumentOutOfRangeException(nameof(a));
            }
        }

        public static string Id(Outcome o)
        {
            switch (o)
            {
                case Outcome.Running: return "running";
                case Outcome.Win: return "win";
                case Outcome.Pit: return "pit";
                case Outcome.Spike: return "spike";
                case Outcome.Trap: return "trap";
                case Outcome.Timeout: return "timeout";
                default: throw new ArgumentOutOfRangeException(nameof(o));
            }
        }

        public static string Display(Condition c)
        {
            switch (c)
            {
                case Condition.Ground: return "Ground ahead";
                case Condition.Pit: return "Pit ahead";
                case Condition.Spike: return "Spike ahead";
                case Condition.Wall: return "Wall ahead";
                case Condition.Ground2: return "Ground 2 ahead";
                case Condition.Trap: return "Trap up ahead";
                default: throw new ArgumentOutOfRangeException(nameof(c));
            }
        }

        public static string Display(ActionType a)
        {
            switch (a)
            {
                case ActionType.Walk: return "Walk";
                case ActionType.Jump: return "Jump";
                case ActionType.BigJump: return "Big Jump";
                case ActionType.Turn: return "Turn";
                case ActionType.Wait: return "Wait";
                default: throw new ArgumentOutOfRangeException(nameof(a));
            }
        }

        /// <summary>Short failure text shown in the result popup.</summary>
        public static string Describe(Outcome o)
        {
            switch (o)
            {
                case Outcome.Win: return "Level clear!";
                case Outcome.Pit: return "Fell into a pit";
                case Outcome.Spike: return "Hit a spike";
                case Outcome.Trap: return "Hit a raised trap";
                case Outcome.Timeout: return "Out of time";
                default: return "";
            }
        }

        /// <summary>
        /// How a run ended, for the failed-run card and the run log alike: a run stopped early because it would repeat
        /// forever says why (stuck at a wall, back and forth) instead of the plain "Out of time" of its outcome.
        /// </summary>
        public static string Describe(RunResult r) =>
            r.Loop == LoopKind.Stuck ? "Stuck at a wall"
            : r.Loop == LoopKind.BackAndForth ? "Going back and forth"
            : Describe(r.Outcome);

        public static Condition ParseCondition(string id)
        {
            foreach (Condition c in Enum.GetValues(typeof(Condition)))
                if (Id(c) == id) return c;
            throw new FormatException("Unknown condition id: " + id);
        }

        public static ActionType ParseAction(string id)
        {
            foreach (ActionType a in Enum.GetValues(typeof(ActionType)))
                if (Id(a) == id) return a;
            throw new FormatException("Unknown action id: " + id);
        }

        public static Outcome ParseOutcome(string id)
        {
            foreach (Outcome o in Enum.GetValues(typeof(Outcome)))
                if (Id(o) == id) return o;
            throw new FormatException("Unknown outcome id: " + id);
        }
    }
}
