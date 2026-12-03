using System;
using System.Collections.Generic;
using System.Linq;
using RuleRunner.Core;
using UnityEngine;

namespace RuleRunner.Levels
{
    /// <summary>
    /// Loads Resources/levels.json into Core LevelDefs.
    /// Level designers only edit the JSON; field names match design doc section 4.
    /// </summary>
    public static class LevelDatabase
    {
        public const string ResourcePath = "levels";

        [Serializable]
        class LevelFile { public LevelJson[] levels; }

        [Serializable]
        class LevelJson
        {
            public string id;
            public int chapter;
            public string title;
            public string hint;
            public bool draft;
            public bool noIntro;            // no intro card and no "?" button
            public bool introUntilCleared;  // the intro card opens each time until the level is cleared
            public string map;
            public string lower;        // two-floor levels: the floor under map (see LevelDef.Lower)
            public int start;
            public int dir = 1;
            public int qi;
            public int slots;
            public string[] conditions;
            public string[] actions;
            public bool noNot;          // true before NOT is introduced
            public bool allowAnd;       // true when cards can test two conditions with AND
            public bool tutorial;       // no-text tutorial level (see LevelDef.Tutorial)
            public bool hideQi;
            public bool demoFirst;
            public bool lockConditions;
            public string[] notOptions;
            public string[] startCards;
            public string[] blink;
            public bool blinkOneByOne;
            public string[] solution;
            public int solutionQiLeft;
            public string[] previousSolution;
            public string previousExpected;

            // One-line guidance (see Core.LevelGuide).
            public string concept;
            public string[] hints;
            public string[] deathPit;
            public string[] deathSpike;
            public string[] deathTrap;
            public string[] deathTimeout;
            public string qiLine;
            public string previousLine;
            public DemoJson[] newItems;
        }

        [Serializable]
        class DemoJson
        {
            public string title;
            public string line;
            public string map;
            public string lower;
            public int start;
            public int dir;
            public int qi;
            public string[] rules;
            public int steps;
            public bool expectFailure;
            public bool showCard;
        }

        static List<LevelDef> cache;

        public static IReadOnlyList<LevelDef> All
        {
            get
            {
                if (cache == null) cache = Load();
                return cache;
            }
        }

        public static LevelDef Get(string id) => All.FirstOrDefault(l => l.Id == id);

        /// <summary>Next level in list order that is playable, or null.</summary>
        public static LevelDef Next(LevelDef level)
        {
            var list = All;
            int i = IndexOf(level);
            for (int j = i + 1; j < list.Count; j++)
                if (list[j].Playable) return list[j];
            return null;
        }

        /// <summary>
        /// The level the level list marks NEXT: the first playable level after the furthest one cleared, so a player
        /// who skipped the tutorial is sent on, not back to T1. With nothing cleared, or everything after the furthest
        /// clear done, the first playable level not cleared yet. Null when every level is cleared.
        /// </summary>
        public static LevelDef NextToPlay(System.Func<string, bool> isCleared)
        {
            var playable = All.Where(l => l.Playable).ToList();
            int furthest = playable.FindLastIndex(l => isCleared(l.Id));
            return playable.Skip(furthest + 1).FirstOrDefault(l => !isCleared(l.Id))
                ?? playable.FirstOrDefault(l => !isCleared(l.Id));
        }

        /// <summary>Position of the level in levels.json, or -1.</summary>
        public static int IndexOf(LevelDef level)
        {
            var list = All;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Id == level.Id) return i;
            return -1;
        }

        /// <summary>Forces the JSON to be read again (used by editor tools after editing).</summary>
        public static void Reload() => cache = null;

        static List<LevelDef> Load()
        {
            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null) throw new InvalidOperationException("Missing Resources/" + ResourcePath + ".json");
            return Parse(asset.text);
        }

        public static List<LevelDef> Parse(string json)
        {
            var file = JsonUtility.FromJson<LevelFile>(json);
            return file.levels.Select(ToDef).ToList();
        }

        static LevelDef ToDef(LevelJson j) => new LevelDef
        {
            Id = j.id,
            Chapter = j.chapter,
            Title = j.title,
            Hint = j.hint,
            Playable = !j.draft,
            NoIntro = j.noIntro,
            IntroUntilCleared = j.introUntilCleared,
            Map = j.map,
            Lower = string.IsNullOrEmpty(j.lower) ? null : j.lower,
            Start = j.start,
            Dir = j.dir == 0 ? 1 : j.dir,
            Qi = j.qi,
            Slots = j.slots,
            Conditions = (j.conditions ?? new string[0]).Select(Vocabulary.ParseCondition).ToList(),
            Actions = (j.actions ?? new string[0]).Select(Vocabulary.ParseAction).ToList(),
            AllowNot = !j.noNot,
            AllowAnd = j.allowAnd,
            Tutorial = j.tutorial,
            HideQi = j.hideQi,
            DemoFirst = j.demoFirst,
            LockConditions = j.lockConditions,
            NotOptions = (j.notOptions ?? new string[0]).Select(Vocabulary.ParseCondition).ToList(),
            StartCards = Rule.ParseList(j.startCards),
            Blink = (j.blink ?? new string[0]).ToList(),
            BlinkOneByOne = j.blinkOneByOne,
            Solution = Rule.ParseList(j.solution),
            SolutionQiLeft = j.solutionQiLeft,
            PreviousSolution = Rule.ParseList(j.previousSolution),
            PreviousExpected = string.IsNullOrEmpty(j.previousExpected)
                ? Outcome.Win
                : Vocabulary.ParseOutcome(j.previousExpected),
            Guide = ToGuide(j),
        };

        static LevelGuide ToGuide(LevelJson j)
        {
            var g = new LevelGuide
            {
                Concept = j.concept ?? "",
                Hints = (j.hints ?? new string[0]).ToList(),
                QiLine = j.qiLine ?? "",
                PreviousLine = j.previousLine ?? "",
                NewItems = (j.newItems ?? new DemoJson[0]).Select(n => new DemoSpec
                {
                    Title = n.title ?? "",
                    Line = n.line ?? "",
                    Map = string.IsNullOrEmpty(n.map) ? "ggg" : n.map,
                    Lower = string.IsNullOrEmpty(n.lower) ? null : n.lower,
                    Start = n.start,
                    Dir = n.dir == 0 ? 1 : n.dir,
                    Qi = n.qi,
                    Rules = Rule.ParseList(n.rules),
                    Steps = n.steps <= 0 ? 4 : n.steps,
                    ExpectFailure = n.expectFailure,
                    ShowCard = n.showCard,
                }).ToList(),
            };
            void Add(Outcome o, string[] lines)
            {
                if (lines != null && lines.Length > 0) g.DeathLines[o] = lines.ToList();
            }
            Add(Outcome.Pit, j.deathPit);
            Add(Outcome.Spike, j.deathSpike);
            Add(Outcome.Trap, j.deathTrap);
            Add(Outcome.Timeout, j.deathTimeout);
            return g;
        }
    }
}
