using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using RuleRunner.Levels;
using RuleRunner.UI;
using RuleRunner.View;
using UnityEngine;
using UnityEngine.UI;

namespace RuleRunner.App
{
    /// <summary>
    /// The tutorial (T1-T4), a direct port of docs/proto/tutorial.html: same layout, stages, card reading,
    /// empty cards, picker, ghost loop, blinking, hints, intros and Next button. The AND guide (2-0) plays here too,
    /// a port of the guide in docs/proto/chapter2.html: AND cards get a second IF row (Ground 2 tiles ahead) and cost 1 more.
    /// It is laid out in the chapter screen's frame (see Layout): same header, map scale, loadout and card design as the
    /// chapters, with Next and the list of lessons where the chapters have RUN and the run log. Coordinates are canvas units
    /// (top-left origin, y down). Only the Energy costs differ from the prototype: Big Jump costs 3 here, as in the
    /// chapters, so T4 gives 4 Energy instead of 3.
    /// It is also the title screen (docs/proto title.html): in title mode the header and the bottom are hidden, the map
    /// moves down under RULE RUNNER, and T1's demo (a title-only stage) loops at chapter speed. START slides the tutorial back
    /// in and goes on with T1, which starts with the card breaking; Skip tutorial starts chapter 1.
    /// </summary>
    public class TutorialScreen : MonoBehaviour
    {
        // ---------- data (STAGES in the prototype) ----------

        sealed class CardData
        {
            public string If, Then;
            public bool Not;
            /// <summary>AND card: a second condition (If2: "ground2"), negated when Not2.</summary>
            public bool And, Not2;
            public string If2;
            public CardData Copy() => new CardData { If = If, Not = Not, Then = Then, And = And, If2 = If2, Not2 = Not2 };
            public bool Complete => If != null && Then != null && (!And || If2 != null);
        }

        sealed class Stage
        {
            public string Id, Map, Hint, NewAction, PulseOpt;
            public CardData[] Cards, BreakFrom;
            public string[] Ifs, If2s, Thens, Blink, Hints;
            /// <summary>The cards the Hint button's last step puts in (Apply solution), as the chapters do.</summary>
            public CardData[] Solution;
            public bool Watch, NotIntro, LockIf, Locked, Reorder, NewOrder, NewEnergy, NoBlink, NewAnd, AndChip, NewTiles;
            /// <summary>
            /// The NOT button, on both rows of an AND card: shown whenever the level data allows NOT (every lesson after T1),
            /// as in the chapters, so no lesson can lose it by leaving out a flag. Locked lessons show it fixed, like their IF.
            /// </summary>
            public bool NotChip => LevelDatabase.Get(Id)?.AllowNot ?? false;
            /// <summary>The tutorial lessons (T1, T2, T3, T4): quicker steps and a quicker card check (see Ms). Not the title demo or 2-0.</summary>
            public bool Fast;
            /// <summary>Plays only as the title screen's demo; the tutorial itself skips it (no dot, never opened by T1).</summary>
            public bool TitleOnly;
            public int? Energy;
        }

        static CardData Cd(string i, string t, bool n = false) => new CardData { If = i, Then = t, Not = n };
        static CardData CdAnd(string i, string i2, bool n2, string t) => new CardData { If = i, Then = t, And = true, If2 = i2, Not2 = n2 };
        static readonly string[] BaseIfs = { "ground", "pit", "spike" };

        /// <summary>Tutorial level id per stage: stage 0 is T1's watch part, stage 1 its fix part; the last two are 2-0's.</summary>
        static readonly string[] StageLevel = { "T1", "T1", "T2", "T3", "T4", "2-0", "2-0" };
        const int TitleStage = 0;   // the T1 demo the title screen loops

        /// <summary>Stages that play as one lesson (dots, Next): the tutorial (T1, T2, T3, T4), and the AND guide on its own.</summary>
        static string Group(int i) => StageLevel[i].StartsWith("T") ? "T" : StageLevel[i];

        static readonly Stage[] Stages =
        {
            // T1's demo now lives on the title screen, which loops it; T1 itself starts with the card breaking.
            new Stage { Id = "T1", Map = "gggpgggpggf", Cards = new[] { Cd("pit", "jump") }, Watch = true, TitleOnly = true },
            new Stage { Id = "T1", Map = "gggpggpggf", Cards = new[] { Cd(null, null) }, BreakFrom = new[] { Cd("pit", "jump") },
                Ifs = new[] { "ground", "pit" }, Thens = new[] { "jump" }, NewTiles = true, Fast = true },
            // T2 has the NOT button from the start, as every later level does (no "NOT Ground ahead" option that turns into a
            // button later). The NOT intro opens with the lesson; after the first fall a "These are NOT Ground!" label points
            // at each danger.
            new Stage { Id = "T2", Map = "ggpggsggpggf", Cards = new[] { Cd("pit", "jump") }, Ifs = BaseIfs, Thens = new[] { "jump" },
                NotIntro = true, Fast = true, PulseOpt = "ground", Blink = new[] { "if", "not" },
                Hint = "Sometimes there is more than one kind of danger. Maybe we need a different way of thinking.",
                Solution = new[] { Cd("ground", "jump", true) },
                Hints = new[] { "Pits and spikes are both NOT Ground.", "Pick Ground ahead for the IF, then tap NOT on the card.",
                    "IF NOT Ground ahead THEN Jump." } },
            // The old T3 (Big Jump) is gone and the later lessons moved up: Big Jump first shows up here as a ready-made card, and T3 only teaches the order.
            // Both cards are locked; the one thing to do is move the Pit card to the front. T4 then teaches its cost.
            new Stage { Id = "T3", Map = "ggsgsggppggf", Cards = new[] { Cd("ground", "jump", true), Cd("pit", "bigjump") }, Locked = true, Reorder = true, Fast = true,
                NewOrder = true, Thens = new[] { "jump", "bigjump" }, Hint = "Order matters.",
                Solution = new[] { Cd("pit", "bigjump"), Cd("ground", "jump", true) },
                Hints = new[] { "At the pit, watch the pointer: which card does it stop at?", "The Pit card is never read: card 1 acts first.",
                    "Move the Pit card to the front, so it is read first." } },
            // T4 teaches Energy and nothing else: one card, its IF and NOT fixed, no order to think about. Its Big Jump
            // spends 3 of the 4 Energy at the first pit and cannot pay at the second; every pit is narrow, and a Jump (1 each)
            // clears all three.
            new Stage { Id = "T4", Map = "ggpggpggpggf", Energy = 4, NewEnergy = true, Fast = true, LockIf = true, NoBlink = true, Ifs = BaseIfs,
                Thens = new[] { "jump", "bigjump" }, Cards = new[] { Cd("pit", "bigjump") },
                Hint = "A Big Jump costs 3 Energy, a Jump costs 1. Does every pit need a Big Jump?",
                Solution = new[] { Cd("pit", "jump") },
                Hints = new[] { "Watch the Energy: how much does the first jump take, and how much is left at the next pit?",
                    "Every pit here is one tile wide. A Jump clears it for 1 Energy; a Big Jump costs 3.",
                    "Tap THEN on the card and pick Jump." } },
            // 2-0, the AND guide: watch an AND card at work, then the AND is taken off and the player puts it back.
            new Stage { Id = "2-0", Map = "gggpgggppgggpgggf", Energy = 6, Watch = true, NewAnd = true, AndChip = true,
                Cards = new[] { CdAnd("pit", "ground2", true, "bigjump"), Cd("pit", "jump") },
                Hint = "Card 1 checks two things. It acts only when BOTH are true." },
            new Stage { Id = "2-0", Map = "gggpgggppgggpgggf", Energy = 6, AndChip = true,
                BreakFrom = new[] { CdAnd("pit", "ground2", true, "bigjump"), Cd("pit", "jump") },
                Cards = new[] { Cd("pit", "bigjump"), Cd("pit", "jump") },
                // The AND row has its own NOT button, as on the chapters' cards: its picker offers Ground 2 tiles ahead, not a
                // "NOT Ground 2 tiles ahead" option that would turn into a button in 2-1.
                Ifs = BaseIfs, If2s = new[] { "ground2" }, Thens = new[] { "jump", "bigjump" }, PulseOpt = "ground2",
                Blink = new[] { "and", "if2", "not2" }, Hint = "A Big Jump costs 3. Is every pit that wide?",
                Solution = new[] { CdAnd("pit", "ground2", true, "bigjump"), Cd("pit", "jump") },
                Hints = new[] { "Watch the Energy: it is gone before the last pit.", "Tap + AND on card 1, pick Ground 2 tiles ahead, then tap its NOT.",
                    "IF Pit ahead AND NOT Ground 2 tiles ahead THEN Big Jump, then IF Pit ahead THEN Jump." } },
        };

        static readonly Dictionary<string, string> Name = new Dictionary<string, string>
        {
            { "ground", "Ground ahead" }, { "pit", "Pit ahead" }, { "spike", "Spike ahead" }, { "notground", "NOT Ground ahead" },
            { "ground2", "Ground 2 tiles ahead" }, { "notground2", "NOT Ground 2 tiles ahead" },
            { "jump", "Jump" }, { "bigjump", "Big Jump" },
        };
        static readonly Dictionary<string, int> Dist = new Dictionary<string, int> { { "walk", 1 }, { "jump", 2 }, { "bigjump", 3 } };
        static readonly Dictionary<string, int> Cost = new Dictionary<string, int> { { "jump", 1 }, { "bigjump", 3 } };
        static string CondName(string cond, bool neg) => cond == "notground" ? Name["notground"] : (neg ? "NOT " : "") + Name[cond];
        /// <summary>Energy a card spends when it acts: its action, plus 1 for an AND card.</summary>
        static int CostOf(CardData c) => Cost[c.Then] + (c.And ? 1 : 0);
        /// <summary>The picker key of a card's second condition ("ground2" or "notground2").</summary>
        static string If2Key(CardData c) => c.If2 == null ? null : c.Not2 ? "not" + c.If2 : c.If2;

        // ---------- colors (C and the CSS variables) ----------

        static Color H(int rgb, float a = 1f) => Theme.Hex(rgb, a);
        static readonly Color CGround = H(0x8a93a3), CGroundDark = H(0x5c6473), CPit = H(0x0d1016), CSpike = H(0xe04f4f), CWall = H(0x3d4555),
            CFinish = H(0x5cc96b), CRunner = H(0xf5d03b), CEye = H(0x1d232e), CGold = H(0xf5c542), CNot = H(0xff6b4a), CNotName = H(0xffb3a3), CLine = H(0x3a4459),
            CJump = H(0x4c8dff), CBigJump = H(0x9b6bff), CBg = H(0x141922), CSurface = H(0x1e2531), CSurface2 = H(0x283041), CRaised = H(0x343e53),
            CText = H(0xeef1f5), CDim = H(0x8d97aa), CFaint = H(0x5d677a), CAccent = H(0x43b86a), CQi = H(0x4fd6e8), CStage = H(0x1d232e),
            CRed = H(0xe04f4f);
        static Color ActColor(string a) => a == "jump" ? CJump : a == "bigjump" ? CBigJump : CLine;

        // ---------- layout ----------
        // The tutorial uses the chapter screen's frame (GameScreen), in canvas units and unscaled, so going on from T4 to
        // 1-1 changes nothing on screen but the level: header 64 high; the map area under it; at the bottom (300 high) the
        // loadout on the left and, where the chapters have RUN and the run log, a tutorial panel with Next and the lessons.
        // The map canvas keeps the prototype's units (a tile is T = 52) and is scaled (S) so that a tile is exactly as big
        // as in the chapters' camera view; W, Hh and GY (canvas size and ground line) follow from the screen size.
        const float T = 52f;
        const float HeaderH = 64f, BottomH = 300f, SideW = 364f, Pad = 12f;
        /// <summary>Card size in the loadout, as in the chapters (RuleCardView.CardSize); an AND card is 96 taller.</summary>
        const float CardW = 156f, CardH = 226f, AndExtraH = 96f, FootH = 26f;
        const float RunnerPanelW = 138f;
        float AppW = 1280f, AppH = 720f, StageW = 1280f, StageH = 356f;
        float W = 760f, Hh = 440f, GY = 370f;
        float S = 1f;
        /// <summary>Scale of the cards over the runner (they get what room there is above its head).</summary>
        float headScale = 0.85f;
        /// <summary>Scale of the loadout cards (1, except for the AND guide's taller cards).</summary>
        float cardScale = 1f;

        // ---------- state (S and R in the prototype) ----------

        public event Action Back;
        /// <summary>The Next button after a lesson's last stage (the level id of that stage: "T4" or "2-0").</summary>
        public event Action<string> Finished;
        /// <summary>The player cleared a tutorial level (its id, e.g. "T2").</summary>
        public event Action<string> Cleared;
        /// <summary>A stage started (level id).</summary>
        public event Action<string> StageStarted;
        /// <summary>A player run ended: level id, the complete cards as rule ids, won.</summary>
        public event Action<string, List<string>, bool, int> RunEnded;
        /// <summary>The title screen's "Skip tutorial" button (straight into chapter 1).</summary>
        public event Action SkipRequested;

        int stage;
        string map = "";
        List<CardData> cards = new List<CardData>();
        bool ghost, slow, won;
        int? energy;
        int hintsShown;
        (int tile, bool lit)? beam;
        int? hl, hl2, mark;
        readonly HashSet<string> pulse = new HashSet<string>(), done = new HashSet<string>();
        float rx, ry, rfall, rrot, ralpha = 1f;
        int token;
        Stage St => Stages[stage];

        // ---------- UI ----------

        CanvasGroup bubbleGroup;
        RectTransform app, stageRt, canvasRt, panel, loadoutRow, bubble, reader, mapLayer, fx;
        Image runnerImg, runnerEye;
        RectTransform hlImg, hlGlow, hl2Img;
        RectTransform runnerRt;
        readonly List<Image> beamDashes = new List<Image>();
        Image markA, markB;
        Text lvlText, titleText, hintText, hintBtnText, bannerText, nudgeText, energyLabel, energyValue;
        RectTransform hintBtn, banner, nudge, energyBox, energyPips, dotsRt, nextBtn;
        Image nextIcon, nextBg, energyGlow;
        Text energySpent, nextText, nextNote, lessonsTitle, lessonsNext;
        RectTransform runnerPanel, sideTop, sideLog, bottomRt, canvasTop;
        // Energy you can watch go (T4 on): the pips in the runner panel, and the receipts stamped on the ground where a
        // jump paid ("-3") or where a card could not pay ("needs 3"). The receipts last until the next run starts.
        readonly List<RectTransform> energyPipRts = new List<RectTransform>();
        RectTransform receiptLayer, pipLayer;
        readonly List<(int tile, RectTransform rt)> receipts = new List<(int tile, RectTransform rt)>();
        bool nextReady;
        float nudgeX;
        readonly List<CardView> headViews = new List<CardView>(), bigViews = new List<CardView>();
        RectTransform pickerRoot, pickerGrid, introRoot, notIntroRoot;
        Text pickTitle, introTitle, introText;
        RectTransform introLeft, introRight;
        Text introEq;
        RectTransform introArrow;
        RectTransform niCardHolder, finger;
        bool panelOff;
        Coroutine niCycle;
        Action niDone;
        // T3's intro: two cards, and a finger taps a move arrow so they swap (playtesters missed the arrows).
        RectTransform orderIntroRoot, oiHolder;
        Coroutine oiCycle;
        Action oiDone;
        // T2: the map marks the dangers (after the first fall); any stage: the banner shows the Energy warning.
        bool groundTags, starveShown;

        // Title mode: the header and the bottom fade out, the map area moves down under RULE RUNNER, START and Skip tutorial
        // sit under it. titleT is how far the layout is in title mode (1) or in the tutorial (0).
        RectTransform topBar, titleRoot, heading, startBtn, skipBtn;
        CanvasGroup appGroup, topGroup, panelGroup, titleGroup;
        bool title;
        float titleT, titleStageY;

        Action introOk;

        sealed class Particle { public RectTransform Rt; public Image Img; public float X, Y, Vx, Vy, Life; }
        readonly List<Particle> parts = new List<Particle>();

        // ---------- building ----------

        public static TutorialScreen Create(RectTransform canvas)
        {
            var root = UIKit.Fill(canvas, "Tutorial");
            root.gameObject.AddComponent<Image>().color = CBg;
            var t = root.gameObject.AddComponent<TutorialScreen>();
            t.Build(root);
            root.gameObject.SetActive(false);
            return t;
        }

        static RectTransform N(Transform p, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(p, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        static Image Img(RectTransform rt, Color c, float radius = 0f, Sprite sprite = null)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            if (sprite != null) img.sprite = sprite;
            else if (radius > 0f) UIKit.Round(img, radius);
            return img;
        }

        static Image Box(Transform p, string name, float x, float y, float w, float h, Color c, float radius = 0f) =>
            Img(N(p, name, x, y, w, h), c, radius);

        /// <summary>A rounded border of the given thickness (the outline sprite's ring is 2.5 units at multiplier 1).</summary>
        static Image Ring(Transform p, string name, float x, float y, float w, float h, Color c, float thick)
        {
            var img = Img(N(p, name, x, y, w, h), c);
            img.sprite = UISprites.Outline;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 2.5f / Mathf.Max(0.5f, thick);
            return img;
        }

        /// <summary>A square-cornered frame of four bars (canvas strokeRect).</summary>
        static RectTransform Frame(Transform p, string name, float thick, Color c)
        {
            var rt = N(p, name, 0, 0, 10, 10);
            (Vector2 min, Vector2 max, Vector2 omin, Vector2 omax)[] sides =
            {
                (new Vector2(0, 1), new Vector2(1, 1), new Vector2(-thick / 2, -thick / 2), new Vector2(thick / 2, thick / 2)),
                (new Vector2(0, 0), new Vector2(1, 0), new Vector2(-thick / 2, -thick / 2), new Vector2(thick / 2, thick / 2)),
                (new Vector2(0, 0), new Vector2(0, 1), new Vector2(-thick / 2, thick / 2), new Vector2(thick / 2, -thick / 2)),
                (new Vector2(1, 0), new Vector2(1, 1), new Vector2(-thick / 2, thick / 2), new Vector2(thick / 2, -thick / 2)),
            };
            foreach (var (min, max, omin, omax) in sides)
                Img(UIKit.Rect(rt, "Side", min, max, omin, omax), c);
            return rt;
        }

        /// <summary>A border that fills its parent.</summary>
        static Image FillRing(Transform p, Color c, float thick)
        {
            var img = Ring(p, "Border", 0, 0, 0, 0, c, thick);
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return img;
        }

        static Text Txt(Transform p, string name, float x, float y, float w, float h, string s, int size, Color c,
            TextAnchor a = TextAnchor.MiddleLeft, bool bold = false)
        {
            var rt = N(p, name, x, y, w, h);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = UIKit.Font;
            t.text = s;
            t.fontSize = size;
            t.color = c;
            t.alignment = a;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = true;
            return t;
        }

        static Button Btn(RectTransform rt, Action onClick)
        {
            var g = rt.GetComponent<Graphic>();
            if (g == null) { g = rt.gameObject.AddComponent<Image>(); g.color = new Color(1, 1, 1, 0f); }
            g.raycastTarget = true;
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = g;
            var colors = b.colors;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.selectedColor = Color.white;
            b.colors = colors;
            b.onClick.AddListener(() => onClick());
            return b;
        }

        /// <summary>A dashed rounded-ish rectangle border made of short bars (CSS "2px dashed").</summary>
        static RectTransform Dashed(Transform p, string name, float x, float y, float w, float h, Color c, float thick = 2f)
        {
            var rt = N(p, name, x, y, w, h);
            const float dash = 5f, gap = 4f;
            for (float d = 6f; d < w - 6f; d += dash + gap)
            {
                float len = Mathf.Min(dash, w - 6f - d);
                Box(rt, "D", d, 0, len, thick, c);
                Box(rt, "D", d, h - thick, len, thick, c);
            }
            for (float d = 6f; d < h - 6f; d += dash + gap)
            {
                float len = Mathf.Min(dash, h - 6f - d);
                Box(rt, "D", 0, d, thick, len, c);
                Box(rt, "D", w - thick, d, thick, len, c);
            }
            return rt;
        }

        void Build(RectTransform root)
        {
            // The page is the whole canvas, unscaled; Layout sizes it and places everything.
            app = N(root, "App", 0, 0, AppW, AppH);
            appGroup = app.gameObject.AddComponent<CanvasGroup>();

            // Header, as in the chapters (GameScreen.BuildHeader): < Levels, the level chip, title and hint line, Hint.
            var top = topBar = N(app, "Top", 0, 0, AppW, HeaderH);
            topGroup = top.gameObject.AddComponent<CanvasGroup>();
            Img(top, CSurface);
            UIKit.Panel(top, "Edge", CLine, Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 1));
            var levels = UIKit.Button(top, "Levels", "<  Levels", 17, CRaised, () => { StopAll(); Back?.Invoke(); }, 10f);
            Anchor(levels.transform, new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(112, 40), new Vector2(0, 0.5f));
            var chip = UIKit.Box(top, "Chip", CGold, 12f, new Vector2(0, 0.5f), new Vector2(0, 0.5f));
            Anchor(chip.transform, new Vector2(0, 0.5f), new Vector2(142, 0), new Vector2(64, 40), new Vector2(0, 0.5f));
            lvlText = UIKit.Label(chip.transform, "Text", "T1", 20, TextAnchor.MiddleCenter, CBg, FontStyle.Bold);
            titleText = UIKit.Label(UIKit.Rect(top, "Title", new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(222, -2), new Vector2(-200, -6)),
                "Text", "", 24, TextAnchor.LowerLeft, CText, FontStyle.Bold);
            hintText = UIKit.Label(UIKit.Rect(top, "Hint", new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(222, 2), new Vector2(-200, 0)),
                "Text", "", 15, TextAnchor.UpperLeft, CDim, FontStyle.Italic);
            var hint = UIKit.Button(top, "HintBtn", "Hint 1/3", 16, CGold, OnHint, 10f);
            hintBtn = (RectTransform)hint.transform;
            Anchor(hintBtn, new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(GameScreen.HintButtonWidth, 40), new Vector2(1, 0.5f));
            hintBtnText = UIKit.ButtonText(hint);
            hintBtnText.color = CBg;
            hintBtn.gameObject.SetActive(false);

            // The map area: the stage canvas (map, highlights, beam), the cards over the runner's head, then the runner and
            // the effects, which pass in front of those cards when it jumps.
            stageRt = N(app, "Stage", 0, HeaderH, StageW, StageH);
            Img(stageRt, CStage);
            stageRt.gameObject.AddComponent<RectMask2D>();
            canvasRt = N(stageRt, "Canvas", 0, 0, W, Hh);
            mapLayer = N(canvasRt, "Map", 0, 0, W, Hh);
            hlGlow = Frame(canvasRt, "HlGlow", 10f, CGold.WithAlpha(0.22f));
            hlImg = Frame(canvasRt, "Hl", 4f, CGold);
            hl2Img = Frame(canvasRt, "Hl2", 4f, CQi);
            for (int i = 0; i < 60; i++)
            {
                var d = Box(canvasRt, "Beam", 0, 0, 5, 2, Color.white);
                d.rectTransform.pivot = new Vector2(0f, 0.5f);
                beamDashes.Add(d);
            }
            markA = Box(canvasRt, "MarkA", 0, 0, 6, 40, CSpike, 3f);
            markB = Box(canvasRt, "MarkB", 0, 0, 6, 40, CSpike, 3f);
            markA.rectTransform.pivot = markB.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            bubble = N(stageRt, "Bubble", 0, 0, 10, 10);
            bubble.pivot = new Vector2(0.5f, 0f);
            bubbleGroup = bubble.gameObject.AddComponent<CanvasGroup>();
            bubbleGroup.blocksRaycasts = false;
            reader = N(bubble, "Reader", 0, 0, 18, 9);
            reader.pivot = new Vector2(0.5f, 1f);
            Img(reader, Color.white, 0, UISprites.Triangle);

            canvasTop = N(stageRt, "CanvasTop", 0, 0, W, Hh);
            receiptLayer = N(canvasTop, "Receipts", 0, 0, W, Hh);
            runnerRt = N(canvasTop, "Runner", 0, 0, 34, 34);
            runnerRt.pivot = new Vector2(0.5f, 0f);
            runnerImg = Img(runnerRt, CRunner);
            runnerEye = Box(runnerRt, "Eye", 22, 6, 6, 8, CEye);
            fx = N(canvasTop, "Fx", 0, 0, W, Hh);

            banner = N(stageRt, "Banner", 0, 12, 300, 36);
            banner.anchorMin = banner.anchorMax = new Vector2(0.5f, 1f);
            banner.pivot = new Vector2(0.5f, 1f);
            Img(banner, CBg.WithAlpha(0.9f), 10f);
            FillRing(banner, CGold, 1f);
            bannerText = Txt(banner, "T", 14, 0, 0, 36, "", 14, CGold, TextAnchor.MiddleCenter);
            nudge = N(stageRt, "Nudge", 0, 6, 160, 18);
            nudgeText = Txt(nudge, "T", 0, 0, 146, 18, "Stuck? Try a hint", 13, CGold, TextAnchor.MiddleRight, true);
            Arrow(nudge, "Up", 148, 2, 13, CGold, 90);

            // The bottom, as in the chapters: the loadout tray on the left (runner and Energy, then the cards) and, where the
            // chapters have RUN and the run log, Next and the list of lessons. One group, so they fade together.
            bottomRt = N(app, "Bottom", 0, 0, AppW, AppH);
            panelGroup = bottomRt.gameObject.AddComponent<CanvasGroup>();
            panel = N(bottomRt, "Panel", Pad, AppH - BottomH + 8, AppW - SideW - 2 * Pad, BottomH - 8 - Pad);
            UIKit.DropShadow(Img(panel, CSurface, 16f), 4f, 0.35f);
            loadoutTitle = Txt(panel, "Title", 18, 8, 200, 26, "LOADOUT", 15, CGold, TextAnchor.MiddleLeft, true);
            BuildRunnerPanel(panel);
            loadoutRow = N(panel, "Loadout", 14 + RunnerPanelW + 12, 40, 4 * (CardW + 12), CardH);
            BuildSide(bottomRt);

            BuildTitle();
            TitleLayout(0f);

            // Spent Energy pips fly over the page but under the picker and the intro cards (which open over a running ghost).
            pipLayer = UIKit.Fill(root, "SpentPips");
            BuildPicker(root);
            BuildIntro(root);
            BuildNotIntro(root);
            BuildOrderIntro(root);
        }

        Text loadoutTitle;

        /// <summary>Anchors a rect to a point of its parent with a fixed size (GameScreen.Place).</summary>
        static void Anchor(Transform t, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            var rt = (RectTransform)t;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
        }

        /// <summary>The runner panel at the start of the loadout, as in the chapters (LoadoutPanel): portrait, then Energy.</summary>
        void BuildRunnerPanel(RectTransform parent)
        {
            const float w = RunnerPanelW;
            runnerPanel = N(parent, "Runner", 14, 40, w, CardH);
            Img(runnerPanel, CSurface2, 14f);
            Txt(runnerPanel, "Label", 0, 10, w, 18, "RUNNER", 13, CDim, TextAnchor.MiddleCenter, true);
            Img(N(runnerPanel, "Glow", w / 2 - 42, 66 - 42, 84, 84), CRunner.WithAlpha(0.12f), 0, UISprites.Circle);
            Box(runnerPanel, "Body", w / 2 - 23, 66 - 23, 46, 46, CRunner, 8f);
            Box(runnerPanel, "Eye", w / 2 + 10 - 4, 62 - 6, 8, 12, CEye, 2f);
            Box(runnerPanel, "Divider", 14, 121, w - 28, 1, CLine);

            // The Energy block (from T4 on): what is left, one pip per Energy; it lights up when Energy is spent.
            const float bw = w - 12, bh = 102;
            energyBox = N(runnerPanel, "Energy", 6, 124, bw, bh);
            energyBox.pivot = new Vector2(0.5f, 0.75f);
            energyBox.anchoredPosition = new Vector2(6 + bw / 2, -(124 + bh * 0.25f));
            energyGlow = Img(N(energyBox, "Glow", 0, 0, bw, bh), CQi.WithAlpha(0f), 10f);
            energyLabel = Txt(energyBox, "Label", 0, 4, bw, 16, "ENERGY", 12, CDim, TextAnchor.MiddleCenter, true);
            energyValue = Txt(energyBox, "Value", 0, 21, bw, 24, "", 22, CQi, TextAnchor.MiddleCenter, true);
            energySpent = Txt(energyBox, "Spent", bw - 34, 21, 32, 24, "", 15, CQi, TextAnchor.MiddleRight, true);
            energyPips = N(energyBox, "Pips", 4, 52, bw - 8, 46);
            energyBox.gameObject.SetActive(false);
        }

        /// <summary>The tutorial panel where the chapters have RUN and the run log: Next, then the lessons and what follows.</summary>
        void BuildSide(RectTransform parent)
        {
            float w = SideW - Pad;
            sideTop = N(parent, "SideTop", AppW - SideW, AppH - BottomH + 8, w, 112);
            UIKit.DropShadow(Img(sideTop, CSurface, 16f), 4f, 0.35f);
            nextBtn = N(sideTop, "Next", 12, 12, w - 24, 52);
            nextBtn.pivot = new Vector2(0.5f, 0.5f);   // it pulses from its middle
            nextBtn.anchoredPosition = new Vector2(12 + (w - 24) / 2, -(12 + 26));
            nextBg = Img(nextBtn, CRaised, 12f);
            UIKit.DropShadow(nextBg, 3f, 0.4f);
            nextText = Txt(nextBtn, "T", 0, 0, w - 24, 52, "NEXT", 24, CFaint, TextAnchor.MiddleCenter, true);
            nextIcon = Img(N(nextBtn, "Icon", 0, 0, 16, 14), CFaint, 0, UISprites.Triangle);
            nextIcon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            nextIcon.rectTransform.anchoredPosition = new Vector2((w - 24) / 2 + 52, -26);
            nextIcon.rectTransform.localRotation = Quaternion.Euler(0, 0, -90);
            Btn(nextBtn, OnNext);
            nextNote = Txt(sideTop, "Note", 14, 70, w - 28, 32, "", 14, CDim, TextAnchor.MiddleCenter);
            nextNote.horizontalOverflow = HorizontalWrapMode.Wrap;

            float logY = AppH - BottomH + 8 + 112 + 10;
            sideLog = N(parent, "Lessons", AppW - SideW, logY, w, AppH - Pad - logY);
            UIKit.DropShadow(Img(sideLog, CSurface, 16f), 4f, 0.35f);
            lessonsTitle = Txt(sideLog, "Title", 14, 8, w - 28, 20, "TUTORIAL", 13, CDim, TextAnchor.MiddleLeft, true);
            dotsRt = N(sideLog, "List", 14, 32, w - 28, 104);
            lessonsNext = Txt(sideLog, "Then", 14, 0, w - 28, 18, "", 13, CDim, TextAnchor.MiddleLeft, true);
        }

        void OnNext()
        {
            if (!nextReady) return;
            PlayStage(stage + 1 < Stages.Length && Group(stage + 1) == Group(stage) ? stage + 1 : stage, true);
        }

        /// <summary>Next is grey until the lesson is cleared, then green (and it pulses, see Update).</summary>
        void SetNext(bool ready)
        {
            nextReady = ready;
            nextBg.color = ready ? CAccent : CRaised;
            nextText.color = nextIcon.color = ready ? CBg : CFaint;
            nextBtn.localScale = Vector3.one;
            nextNote.color = ready ? CAccent : CDim;
            // After the last lesson, say what Next leads to: the tutorial goes straight on into chapter 1.
            bool last = stage + 1 >= Stages.Length || Group(stage + 1) != Group(stage);
            string done = !last ? "Cleared!" : Group(stage) == "T" ? "Tutorial complete! Chapter 1 is next." : "Guide complete! Chapter 2 goes on.";
            nextNote.text = ready ? done : St.Watch ? "Watch the cards at work." : "Fix the cards. The runner keeps trying.";
        }

        // ---------- layout ----------

        Vector2 laidOut;
        string laidOutMap;

        /// <summary>
        /// Sizes the page to the canvas and places everything in the chapter screen's frame. The map's scale follows the
        /// chapters' camera (CameraFitter): the map plus the edge walls fit the map view (the screen less the header, the
        /// bottom and the legend row, GameController.MapViewportHeight), and the ground line sits 1.3 tiles above its bottom.
        /// Runs when the canvas size or the map changes.
        /// </summary>
        void Layout(bool force = false)
        {
            var size = ((RectTransform)transform).rect.size;
            if (size.x <= 0f || size.y <= 0f) return;
            if (!force && size == laidOut && laidOutMap == map) return;
            laidOut = size;
            laidOutMap = map;
            float oldOff = OffX;

            AppW = size.x;
            AppH = size.y;
            app.anchorMin = app.anchorMax = app.pivot = new Vector2(0f, 1f);
            app.sizeDelta = new Vector2(AppW, AppH);
            app.localScale = Vector3.one;
            app.anchoredPosition = Vector2.zero;

            topBar.sizeDelta = new Vector2(AppW, HeaderH);
            StageW = AppW;
            StageH = AppH - HeaderH - BottomH;
            stageRt.sizeDelta = new Vector2(StageW, StageH);

            int len = map.Length > 0 ? map.Length : 11;
            float view = AppH * (1f - (HeaderH + BottomH + 34f) / 720f);
            float tile = Mathf.Min(view / (MapView.HighWallHeight + 1.6f), AppW / (len + 2.6f));
            S = tile / T;
            W = StageW / S;
            Hh = StageH / S;
            GY = (view - 1.3f * tile) / S;
            foreach (var rt in new[] { canvasRt, canvasTop })
            {
                rt.sizeDelta = new Vector2(W, Hh);
                rt.localScale = Vector3.one * S;
            }
            mapLayer.sizeDelta = fx.sizeDelta = receiptLayer.sizeDelta = new Vector2(W, Hh);
            rx += OffX - oldOff;
            if (map.Length > 0) BuildMap();

            // The cards over the runner get the room between the top of the map area and the runner's head.
            float headroom = (GY - 34f) * S - 12f - 6f;
            float headH = (St.AndChip || St.Cards.Any(c => c.And) ? CardH - FootH + AndExtraH : CardH - FootH) + 16f;
            headScale = Mathf.Clamp(headroom / headH, 0.45f, 0.9f);
            bubble.localScale = Vector3.one * headScale;

            // The hint nudge points up at the Hint button (its center is 14 + half its width in from the right edge).
            nudgeX = AppW - 14f - GameScreen.HintButtonWidth / 2f - 154.5f;
            nudge.anchoredPosition = new Vector2(nudgeX, -6);

            bottomRt.sizeDelta = new Vector2(AppW, AppH);
            Place(panel, Pad, AppH - BottomH + 8, AppW - SideW - 2 * Pad, BottomH - 8 - Pad);
            float sideW = SideW - Pad, logY = AppH - BottomH + 8 + 112 + 10;
            Place(sideTop, AppW - SideW, AppH - BottomH + 8, sideW, 112);
            Place(sideLog, AppW - SideW, logY, sideW, AppH - Pad - logY);
            lessonsNext.rectTransform.anchoredPosition = new Vector2(14, -(AppH - Pad - logY - 26));

            // Title mode: RULE RUNNER, then the map area, then START and Skip tutorial.
            titleRoot.sizeDelta = new Vector2(AppW, AppH);
            Place(heading, 0, 30, AppW, 92);
            titleStageY = Mathf.Clamp(140f, HeaderH, AppH - StageH - 22f - 50f - 12f - 42f - 16f);
            float by = titleStageY + StageH + 22f;
            startBtn.anchoredPosition = new Vector2((AppW - 190) / 2, -by);
            skipBtn.anchoredPosition = new Vector2((AppW - 190) / 2, -(by + 50 + 12));
            TitleLayout(titleT);
        }

        // ---------- title screen ----------

        void BuildTitle()
        {
            titleRoot = N(app, "Title", 0, 0, AppW, AppH);
            titleGroup = titleRoot.gameObject.AddComponent<CanvasGroup>();

            // RULE RUNNER with the little runner jumping over a spike, as on the level list.
            heading = N(titleRoot, "Heading", 0, 30, AppW, 92);
            var headingText = UIKit.Label(heading, "Text", "RULE RUNNER", 60, TextAnchor.MiddleCenter, CGold, FontStyle.Bold);
            UIKit.DropShadow(headingText, 4f, 0.6f);
            var deco = UIKit.Centered(heading, "Deco", new Vector2(-276, 4), new Vector2(90, 70));
            UIKit.Shape(deco, "Ground", UISprites.Rounded, CGround, new Vector2(0, -26), new Vector2(84, 8));
            UIKit.Shape(deco, "Spike", UISprites.Triangle, CSpike, new Vector2(4, -14), new Vector2(18, 16));
            UIKit.Shape(deco, "Runner", UISprites.Rounded, CRunner, new Vector2(-6, 18), new Vector2(22, 22));
            for (int i = 0; i < 4; i++)
                UIKit.Shape(deco, "Dot", UISprites.Circle, new Color(1, 1, 1, 0.5f),
                    new Vector2(-38 + i * 9, -16 + 28 * Mathf.Sin(i / 4f * Mathf.PI * 0.8f)), new Vector2(4, 4));

            // START is the big one; Skip tutorial (straight into chapter 1) sits under it.
            var start = startBtn = N(titleRoot, "Start", 0, 0, 190, 50);
            var startBg = Img(start, CAccent, 13f);
            var startShadow = startBg.gameObject.AddComponent<Shadow>();
            startShadow.effectColor = new Color(0, 0, 0, 0.45f);
            startShadow.effectDistance = new Vector2(0, -5);
            var play = Img(N(start, "Icon", 0, 0, 14, 16), CBg, 0, UISprites.Triangle);
            play.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            play.rectTransform.anchoredPosition = new Vector2(40, -25);
            play.rectTransform.localRotation = Quaternion.Euler(0, 0, -90);
            Txt(start, "T", 16, 0, 190 - 16, 50, "START", 19, CBg, TextAnchor.MiddleCenter, true);
            Btn(start, StartFromTitle);

            var skip = skipBtn = N(titleRoot, "Skip", 0, 0, 190, 42);
            Img(skip, CSurface2, 11f);
            FillRing(skip, CLine, 1f);
            Txt(skip, "T", 0, 0, 190, 42, "Skip tutorial", 16, CText, TextAnchor.MiddleCenter);
            Btn(skip, () => { StopAll(); title = false; SkipRequested?.Invoke(); });
        }

        /// <summary>t = 1: title screen (header and bottom hidden, map area lower, title shown); t = 0: the tutorial.</summary>
        void TitleLayout(float t)
        {
            titleT = t;
            topBar.anchoredPosition = new Vector2(0, 36f * t);
            stageRt.anchoredPosition = new Vector2(0, -Mathf.Lerp(HeaderH, titleStageY, t));
            bottomRt.anchoredPosition = new Vector2(0, -60f * t);
            topGroup.alpha = panelGroup.alpha = 1f - t;
            topGroup.interactable = topGroup.blocksRaycasts = panelGroup.interactable = panelGroup.blocksRaycasts = t < 0.5f;
            titleGroup.alpha = t;
            titleGroup.interactable = titleGroup.blocksRaycasts = t > 0.5f;
            titleRoot.gameObject.SetActive(t > 0.001f);
        }

        /// <summary>Opens the title screen: T1's demo loops under RULE RUNNER until START or Skip tutorial.</summary>
        public void ShowTitle()
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            HideUntilFitted();
            StopAll();
            StartCoroutine(TitleRoutine());
            Layout(true);
        }

        IEnumerator TitleRoutine()
        {
            title = true;
            TitleLayout(1f);
            LoadStage(TitleStage);
            RenderCards();
            slow = false;   // the title demo runs at chapter speed; T1 itself keeps the slow watch speed
            while (true)
            {
                yield return RunOnce();
                if (runResult == "win")
                {
                    foreach (var v in headViews) CardState(v, "win");
                    yield return Wait(900);
                    foreach (var v in headViews) CardState(v, "");
                }
                else yield return Wait(700);
            }
        }

        void StartFromTitle()
        {
            if (!title) return;
            StopRun();
            title = false;
            ResetRunner();
            ClearLit();
            StartCoroutine(LeaveTitle());
        }

        IEnumerator LeaveTitle()
        {
            yield return Tween(600, k => TitleLayout(Mathf.Pow(1f - k, 3f)));
            TitleLayout(0f);
            // The demo just played on the title, so T1 goes straight to the card breaking.
            PlayStage(FirstStageOf("T1"), false);
        }

        // ---------- card diagrams (condIcon / actIcon), drawn in an 89 x 44 box like the SVGs ----------

        static float X(int i) => i * 23 + 10;

        static void DiaCell(RectTransform d, int i, char kind, bool dim)
        {
            float a = kind == '?' ? 0.18f : dim ? 0.35f : 1f;
            Box(d, "Cell", X(i) - 10, 28, 20, 8, (kind == 'p' ? CPit : CGround).WithAlpha(a), 2f);
            if (kind == 's')
                for (int k = 0; k < 2; k++)
                {
                    float cx = X(i) - 4.5f + 9 * k;
                    Img(N(d, "Spike", cx - 4.5f, 18, 9, 10), CSpike.WithAlpha(a), 0, UISprites.Triangle);
                }
            if (kind == 'p') Box(d, "Rim", X(i) - 10, 22, 20, 2, CLine.WithAlpha(a), 1f);
        }

        static void DiaRunner(RectTransform d)
        {
            Box(d, "Runner", X(0) - 6.5f, 14.5f, 13, 13, CRunner, 2f);
            Box(d, "Eye", X(0) + 1.5f, 17, 3, 4, CEye, 1f);
        }

        /// <summary>Builds a diagram box of the given size at (x, y); kind "if" or "then".</summary>
        static RectTransform Diagram(Transform p, float x, float y, float w, float h, string kind, string key, bool neg)
        {
            var holder = N(p, "Dia", x, y, w, h);
            if (key == null) return holder;
            var d = N(holder, "Svg", 0, 0, 89, 44);
            d.gameObject.AddComponent<RectMask2D>();   // an inline SVG clips what is outside its viewBox
            float scale = Mathf.Min(w / 89f, h / 44f);
            d.localScale = Vector3.one * scale;
            d.anchoredPosition = new Vector2((w - 89 * scale) / 2f, -(h - 44 * scale) / 2f);
            if (kind == "if")
            {
                string cond = key;
                if (cond == "notground") { cond = "ground"; neg = true; }
                if (cond == "notground2") { cond = "ground2"; neg = true; }
                // Ground 2 tiles ahead looks at the second tile; everything else at the first.
                int ti = cond == "ground2" ? 2 : 1;
                char k = cond == "ground" || cond == "ground2" ? 'g' : cond == "pit" ? 'p' : 's';
                var col = neg ? CNot : CGold;
                DiaCell(d, 0, 'g', false);
                DiaCell(d, 1, ti == 1 ? k : '?', ti != 1);
                DiaCell(d, 2, ti == 2 ? k : '?', ti != 2);
                DiaCell(d, 3, '?', true);
                DiaRunner(d);
                Box(d, "Under", X(ti) - 10, 39, 20, 4, col, 2f);
                var tri = Img(N(d, "Marker", X(ti) - 4, 2.5f, 8, 7), col, 0, UISprites.Triangle);
                tri.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                tri.rectTransform.anchoredPosition = new Vector2(X(ti), -6f);
                tri.rectTransform.localRotation = Quaternion.Euler(0, 0, 180);
                if (neg)
                {
                    var slash = Box(d, "Not", 0, 0, 3.5f, 26, CNot, 1.5f).rectTransform;
                    slash.pivot = new Vector2(0.5f, 0.5f);
                    slash.anchoredPosition = new Vector2(X(ti), -22f);
                    slash.localRotation = Quaternion.Euler(0, 0, -40);
                }
            }
            else
            {
                DiaCell(d, 0, 'g', false); DiaCell(d, 1, 'g', true); DiaCell(d, 2, 'g', true); DiaCell(d, 3, 'g', true);
                DiaRunner(d);
                int to = key == "jump" ? 2 : 3;
                float hgt = key == "jump" ? 21 : 27;
                int n = key == "jump" ? 6 : 8;
                for (int k = 0; k < n; k++)
                {
                    float t = k / (float)(n - 1);
                    float cx = X(0) + 6 + (X(to) - X(0) - 6) * t, cy = 19 - hgt * 4 * t * (1 - t);
                    Img(N(d, "Dot", cx - 2.25f, cy - 2.25f, 4.5f, 4.5f), new Color(1, 1, 1, 0.996f), 0, UISprites.Circle);
                }
                Box(d, "Land", X(to) - 10, 39, 20, 4, CGold, 2f);
            }
            return holder;
        }

        // ---------- one card (cardHTML) ----------

        sealed class CardView
        {
            public RectTransform Root, IfSec, If2Sec, ThenSec, IfDiaArea, If2DiaArea, ThenDiaArea, NotChip, Not2Chip, AndChip, Move, BandCost;
            public CanvasGroup Group;
            public Image Border, Glow, IfBg, If2Bg, ThenBg, IfFrame, If2Frame, ThenFrame, Badge;
            public RectTransform Tick, Cross;
            public RectTransform NeverBorder;
            public float Height;
        }

        // The card follows the chapters' card (RuleCardView.CardSize 156 x 226): a band (number, cost pips), IF at 40 (80
        // high), a divider, THEN at 126 (70 high) with its name, and a footer row for the move arrows. An AND card has an
        // AND line and a second IF under the first (AndExtraH more). The copies over the runner have no footer row.
        const float SecX = 6f, SecW = CardW - 12f, IfH = 80f, ThenH = 70f, AndRowH = 16f;

        /// <summary>From one card over the runner to the next.</summary>
        const float HeadStep = CardW + 6f;

        /// <summary>Height of a card: the loadout's (big) keeps the footer row like the chapters' cards, the head copy does not.</summary>
        static float CardHeight(bool big, bool and) => (big ? CardH : CardH - FootH) + (and ? AndExtraH : 0f);

        /// <summary>Builds a card. big = the loadout card, otherwise the copy over the runner (no footer; a tick or cross by its IF).</summary>
        CardView BuildCard(Transform parent, CardData card, int n, bool big, bool badge, bool notChip, bool cost, bool foot, int count,
            bool andChip = false)
        {
            var v = new CardView();
            float w = CardW, h = CardHeight(big, card.And);
            v.Height = h;
            v.Root = N(parent, "Card" + n, 0, 0, w, h);
            v.Group = v.Root.gameObject.AddComponent<CanvasGroup>();
            v.Glow = Img(N(v.Root, "Glow", -6, -6, w + 12, h + 12), new Color(1, 1, 1, 0f), 18f);
            var body = Img(N(v.Root, "Body", 0, 0, w, h), CSurface2, 14f);
            var shadow = body.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.5f);
            shadow.effectDistance = new Vector2(0, -5);
            v.Border = Ring(v.Root, "Border", 0, 0, w, h, new Color(1, 1, 1, 0f), 2f);
            v.NeverBorder = Dashed(v.Root, "Never", 0, 0, w, h, CFaint);
            v.NeverBorder.gameObject.SetActive(false);

            // band: number badge on the left, one pip per Energy the card costs on the right
            var band = Box(v.Root, "Band", 6, 6, w - 12, 30, card.Then != null ? ActColor(card.Then) : CLine, 9f);
            var num = Img(N(band.rectTransform, "N", 5, 3, 24, 24), new Color(0, 0, 0, 0.35f), 0, UISprites.Circle);
            Txt(num.rectTransform, "T", 0, 0, 24, 24, n.ToString(), 15, CText, TextAnchor.MiddleCenter, true);
            v.BandCost = N(band.rectTransform, "Cost", w - 12 - 8 - 62, 9.5f, 62, 11);
            if (cost && card.Then != null) Pips(v.BandCost, CostOf(card), 11, true);

            float y = 40;
            v.IfSec = Section(v, card, "if", y, IfH, notChip, badge);
            y += IfH;
            bool chipOn = andChip && big;
            if (card.And)
            {
                Box(v.Root, "AndL", SecX + 10, y + AndRowH / 2, SecW / 2 - 42, 1, CQi.WithAlpha(0.6f));
                Box(v.Root, "AndR", SecX + SecW / 2 + 32, y + AndRowH / 2, SecW / 2 - 42, 1, CQi.WithAlpha(0.6f));
                if (!chipOn) Txt(v.Root, "And", SecX, y, SecW, AndRowH, "AND", 12, CQi, TextAnchor.MiddleCenter, true);
                y += AndRowH;
                v.If2Sec = Section(v, card, "if2", y, IfH, notChip, false);
                y += IfH;
            }
            Box(v.Root, "Div", 16, y + 3, w - 32, 1, CLine);
            y += 6;
            v.ThenSec = Section(v, card, "then", y, ThenH, false, false);
            // "+AND" on a loadout card sits at the right end of the divider, under the condition's name, as on the
            // chapters' cards (RuleCardView: 54 x 18, its centre 127 below the top); on an AND card it is the "AND x"
            // centred in the AND line and turns the card back.
            if (chipOn)
            {
                const float chipW = 54, chipH = 18;
                float cx = card.And ? w / 2 : w - 8 - chipW / 2;
                float cy = card.And ? 40 + IfH + AndRowH / 2 : 127f;
                var chip = N(v.Root, "AndChip", cx - chipW / 2, cy - chipH / 2, chipW, chipH);
                Img(chip, card.And ? CQi : CRaised, 9f);
                Txt(chip, "T", 0, 0, chipW, chipH, card.And ? "AND x" : "+AND", 13, card.And ? CBg : CText, TextAnchor.MiddleCenter, true);
                v.AndChip = chip;
            }

            if (big && foot)
            {
                // footer: < and > move the card (the chapters' card also has "remove" in the middle)
                float fy = h - 6 - 20;
                var left = N(v.Root, "Left", 8, fy, 28, 20);
                Img(left, CRaised, 8f);
                Txt(left, "T", 0, 0, 28, 20, "<", 14, CText, TextAnchor.MiddleCenter, true);
                left.gameObject.SetActive(n != 1);
                var right = N(v.Root, "Right", w - 8 - 28, fy, 28, 20);
                Img(right, CRaised, 8f);
                Txt(right, "T", 0, 0, 28, 20, ">", 14, CText, TextAnchor.MiddleCenter, true);
                right.gameObject.SetActive(n != count);
                int i = n - 1;
                Btn(left, () => MoveCard(i, -1));
                Btn(right, () => MoveCard(i, +1));
                v.Move = right;
            }
            return v;
        }

        RectTransform Section(CardView v, CardData card, string kind, float y, float secH, bool notChip, bool badge)
        {
            bool isIf2 = kind == "if2", isIf = kind == "if" || isIf2;
            // The AND row has its own NOT button, like the first row. Without one (the AND intro's picture) its NOT is part
            // of the condition's key ("notground2").
            string key = isIf2 ? (notChip ? card.If2 : If2Key(card)) : isIf ? card.If : card.Then;
            bool neg = isIf2 ? card.Not2 : isIf && card.Not;
            var sec = N(v.Root, isIf2 ? "If2" : isIf ? "If" : "Then", SecX, y, SecW, secH);
            var bg = Img(sec, new Color(1, 1, 1, 0f), 9f);
            var frame = Ring(sec, "Frame", 0, 0, SecW, secH, new Color(1, 1, 1, 0f), 2f);
            if (isIf2) { v.If2Bg = bg; v.If2Frame = frame; }
            else if (isIf) { v.IfBg = bg; v.IfFrame = frame; } else { v.ThenBg = bg; v.ThenFrame = frame; }
            Txt(sec, "Lab", 8, isIf ? 4 : 2, 50, isIf ? 18 : 16, isIf2 ? "AND" : isIf ? "IF" : "THEN", 14, isIf2 ? CQi : CDim, TextAnchor.MiddleLeft, true);
            if (isIf && notChip)
            {
                // A switch, not a label: off is an outlined pill with NOT struck through, on is a filled red pill.
                // The outline and the fill are the same rounded shape (UIKit.RoundOutline).
                const float chipW = 46, chipH = 18, radius = chipH / 2;
                var chip = N(sec, isIf2 ? "Not2Chip" : "NotChip", SecW - 8 - chipW, 4, chipW, chipH);
                Img(chip, neg ? CNot : new Color(1, 1, 1, 0f), radius);
                if (!neg) UIKit.RoundOutline(Img(N(chip, "Ring", 0, 0, chipW, chipH), CDim), radius, 1.5f);
                Txt(chip, "T", 0, 0, chipW, chipH, "NOT", 12, neg ? Color.white : CDim, TextAnchor.MiddleCenter, true);
                if (!neg)
                {
                    var strike = Img(N(chip, "Strike", 0, 0, 32, 1.5f), CDim).rectTransform;
                    strike.pivot = new Vector2(0.5f, 0.5f);
                    strike.anchoredPosition = new Vector2(chipW / 2, -chipH / 2);
                    strike.localRotation = Quaternion.Euler(0, 0, 18);
                }
                if (isIf2) v.Not2Chip = chip; else v.NotChip = chip;
            }
            // The diagram sits where the chapters' card draws its icon (89 x 44, a little above the middle of the section).
            const float svgW = 89, svgH = 44;
            float diaY = isIf ? (secH - svgH) / 2 - 2 : (secH - svgH) / 2 - 3;
            RectTransform diaRt;
            if (key == null)
            {
                // An empty part: a dashed box between the label and the name line.
                Dashed(sec, "Empty", 12, isIf ? 24 : 21, SecW - 24, isIf ? 34 : 32, CFaint);
                diaRt = N(sec, "Dia", (SecW - svgW) / 2, diaY, svgW, svgH);
            }
            else diaRt = Diagram(sec, (SecW - svgW) / 2, diaY, svgW, svgH, isIf ? "if" : "then", key, isIf2 ? notChip && neg : card.Not);
            if (isIf2) v.If2DiaArea = diaRt; else if (isIf) v.IfDiaArea = diaRt; else v.ThenDiaArea = diaRt;
            string name = key == null ? "" : isIf2 ? (notChip ? CondName(key, neg) : Name[key]) : isIf ? CondName(key, card.Not) : Name[key];
            // A negated condition reads in red, like the NOT switch that made it; the action's name is bold.
            // The first condition's name ends 5 above its section (as on the chapters' cards), clear of "+AND" under it.
            if (isIf) Txt(sec, "Name", 4, secH - (isIf2 ? 20 : 23), SecW - 8, 18, name, 14, neg ? CNotName : CText, TextAnchor.MiddleCenter);
            else Txt(sec, "Name", 0, 54, SecW, 18, name, 15, CText, TextAnchor.MiddleCenter, true);
            if (badge)
            {
                v.Badge = Img(N(sec, "Badge", -13, secH / 2 - 11, 22, 22), CAccent, 0, UISprites.Circle);
                v.Badge.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.5f);
                v.Tick = Mark(v.Badge.rectTransform, new[] { (new Vector2(-3.5f, -1f), new Vector2(3f, 8f), 45f), (new Vector2(2.5f, 1f), new Vector2(3f, 13f), -38f) });
                v.Cross = Mark(v.Badge.rectTransform, new[] { (Vector2.zero, new Vector2(3f, 13f), 45f), (Vector2.zero, new Vector2(3f, 13f), -45f) });
                v.Badge.gameObject.SetActive(false);
            }
            return sec;
        }

        /// <summary>White bars around the center of a 22 px badge: a tick or a cross (the font has no such glyphs).</summary>
        static RectTransform Mark(RectTransform badge, (Vector2 pos, Vector2 size, float angle)[] bars)
        {
            var rt = UIKit.Fill(badge, "Mark");
            foreach (var (pos, size, angle) in bars)
            {
                var bar = UIKit.Shape(rt, "Bar", null, Color.white, pos, size);
                UIKit.Round(bar, 1.5f);
                bar.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
            }
            return rt;
        }

        /// <summary>An arrow drawn with a bar and a triangle, pointing right (angle 0) or up (90); the font has no arrow glyphs.</summary>
        static RectTransform Arrow(Transform p, string name, float x, float y, float len, Color c, float angle)
        {
            var rt = N(p, name, x, y, len, len);
            var holder = UIKit.Centered(rt, "A", Vector2.zero, new Vector2(len, len));
            holder.localRotation = Quaternion.Euler(0, 0, angle);
            UIKit.Shape(holder, "Bar", null, c, new Vector2(-len * 0.12f, 0), new Vector2(len * 0.62f, len * 0.16f));
            var head = UIKit.Shape(holder, "Head", UISprites.Triangle, c, new Vector2(len * 0.27f, 0), new Vector2(len * 0.5f, len * 0.42f));
            head.rectTransform.localRotation = Quaternion.Euler(0, 0, -90);
            return rt;
        }

        static void Pips(RectTransform holder, int count, float size, bool rightAligned)
        {
            UIKit.DestroyChildren(holder);
            float total = count * size + (count - 1) * 3;
            float x0 = rightAligned ? holder.sizeDelta.x - total : 0;
            for (int i = 0; i < count; i++)
            {
                var pip = Img(N(holder, "Pip", x0 + i * (size + 3) + size / 2, size / 2, size, size), CQi, 0, UISprites.Circle).rectTransform;
                pip.pivot = new Vector2(0.5f, 0.5f);
            }
        }

        static void SecState(CardView v, string kind, string state)
        {
            var bg = kind == "if" ? v.IfBg : kind == "if2" ? v.If2Bg : v.ThenBg;
            var frame = kind == "if" ? v.IfFrame : kind == "if2" ? v.If2Frame : v.ThenFrame;
            if (bg == null) return;
            switch (state)
            {
                case "lit": bg.color = CGold.WithAlpha(0.2f); frame.color = CGold; break;
                case "miss": bg.color = CRed.WithAlpha(0.15f); frame.color = CRed; break;
                case "starve": bg.color = CRed.WithAlpha(0.2f); frame.color = CRed; break;
                default: bg.color = new Color(1, 1, 1, 0f); frame.color = new Color(1, 1, 1, 0f); break;
            }
        }

        /// <summary>Card classes: "" / unread / never / reading / win.</summary>
        static void CardState(CardView v, string state)
        {
            v.Group.alpha = state == "unread" ? 0.3f : state == "never" ? 0.22f : 1f;
            v.NeverBorder.gameObject.SetActive(state == "never");
            v.Border.color = state == "reading" ? Color.white : state == "win" ? CGold : new Color(1, 1, 1, 0f);
            v.Glow.color = state == "reading" ? new Color(1, 1, 1, 0.35f) : state == "win" ? CGold.WithAlpha(0.45f) : new Color(1, 1, 1, 0f);
        }

        static void SetBadge(CardView v, bool? yes)
        {
            if (v.Badge == null) return;
            v.Badge.gameObject.SetActive(yes.HasValue);
            if (!yes.HasValue) return;
            v.Badge.color = yes.Value ? CAccent : CRed;
            v.Tick.gameObject.SetActive(yes.Value);
            v.Cross.gameObject.SetActive(!yes.Value);
        }

        // ---------- rendering the cards (renderCards) ----------

        void RenderCards() => RenderCards(cards, cards);

        void RenderCards(List<CardData> head, List<CardData> loadout)
        {
            var s = St;
            UIKit.DestroyChildren(bubble);
            headViews.Clear();
            float x = 0, maxH = 0;
            for (int i = 0; i < head.Count; i++)
            {
                var v = BuildCard(bubble, head[i], i + 1, false, true, s.NotChip, s.Energy.HasValue, false, head.Count);
                v.Root.anchoredPosition = new Vector2(x, 0);
                x += HeadStep;
                maxH = Mathf.Max(maxH, v.Height);
                headViews.Add(v);
            }
            float bw = Mathf.Max(10, x - 6);
            bubble.sizeDelta = new Vector2(bw, maxH);
            foreach (var v in headViews) v.Root.anchoredPosition = new Vector2(v.Root.anchoredPosition.x, -(maxH - v.Height));
            // tail
            var tail = Img(N(bubble, "Tail", bw / 2 - 7, maxH, 14, 7), CSurface2, 0, UISprites.Triangle);
            tail.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            tail.rectTransform.anchoredPosition = new Vector2(bw / 2, -maxH - 3.5f);
            tail.rectTransform.localRotation = Quaternion.Euler(0, 0, 180);
            reader = N(bubble, "Reader", 0, maxH + 16 - 9, 18, 9);
            reader.pivot = new Vector2(0.5f, 1f);
            reader.anchoredPosition = new Vector2(0, -(maxH + 7));
            Img(reader, Color.white, 0, UISprites.Triangle);
            reader.gameObject.SetActive(false);

            UIKit.DestroyChildren(loadoutRow);
            bigViews.Clear();
            // The cards sit where the chapters put them, right of the runner panel; only the AND guide's taller cards are
            // scaled to fit the row (by the tallest card the stage can have, so toggling AND does not resize them).
            bool andStage = s.AndChip || s.Cards.Any(c => c.And);
            cardScale = Mathf.Min(1f, (BottomH - 8 - Pad - 40 - 12) / CardHeight(true, andStage));
            loadoutRow.localScale = Vector3.one * cardScale;
            if (St.Watch) return;
            bool ifLocked = s.Locked || s.LockIf;
            float bx = 0;
            for (int i = 0; i < loadout.Count; i++)
            {
                var v = BuildCard(loadoutRow, loadout[i], i + 1, true, false, s.NotChip, s.Energy.HasValue, s.Reorder, loadout.Count, s.AndChip);
                v.Root.anchoredPosition = new Vector2(bx, 0);
                bx += CardW + 12;
                int idx = i;
                if (!s.Locked)
                {
                    if (!ifLocked) Btn(v.IfSec, () => OpenPicker(idx, "if"));
                    if (v.If2Sec != null) Btn(v.If2Sec, () => OpenPicker(idx, "if2"));
                    Btn(v.ThenSec, () => OpenPicker(idx, "then"));
                }
                if (v.AndChip != null)
                {
                    Btn(v.AndChip, () => ToggleAnd(idx));
                    v.AndChip.SetAsLastSibling();
                }
                if (v.NotChip != null && !ifLocked)
                {
                    Btn(v.NotChip, () => ToggleNot(idx));
                    v.NotChip.SetAsLastSibling();
                }
                // The AND row can be changed whenever the card can (as its picker above).
                if (v.Not2Chip != null && !s.Locked)
                {
                    Btn(v.Not2Chip, () => ToggleNot2(idx));
                    v.Not2Chip.SetAsLastSibling();
                }
                bigViews.Add(v);
            }
            ApplyPulse();
        }

        void ClearLit()
        {
            foreach (var v in headViews)
            {
                SecState(v, "if", "");
                SecState(v, "if2", "");
                SecState(v, "then", "");
                CardState(v, "");
                SetBadge(v, null);
            }
            if (reader) reader.gameObject.SetActive(false);
        }

        void ResetRunner()
        {
            rx = Px(0); ry = 0; rfall = 0; rrot = 0; ralpha = ghost ? 0.55f : 1f;
            beam = null; hl = null; hl2 = null; mark = null;
            ClearLit();
        }

        // ---------- Energy ----------

        /// <param name="shortTo">A card that cannot pay costs this much: the pips it is short of (from what is left up to
        /// its cost) are drawn red.</param>
        void RenderEnergy(int shortTo = 0)
        {
            // In the runner panel, as in the chapters: what is left of the pool, and one pip per Energy. Up to ten pips are
            // big (one or two rows), so a pip that is spent is easy to see go; more get the chapters' small ones, eight a row.
            int? max = St.Energy;
            energyBox.gameObject.SetActive(max.HasValue);
            energyPipRts.Clear();
            if (!max.HasValue) return;
            int n = max.Value, left = Mathf.Max(0, energy ?? 0);
            energyValue.text = left + " / " + n;
            UIKit.DestroyChildren(energyPips);
            bool big = n <= 10;
            int perRow = big ? (n <= 5 ? n : (n + 1) / 2) : 8;
            float gap = big ? 5f : 3f;
            float size = big ? Mathf.Min(20f, (energyPips.sizeDelta.x - (perRow - 1) * gap) / Mathf.Max(1, perRow)) : 11f;
            int rows = (n + perRow - 1) / Mathf.Max(1, perRow);
            float y0 = big ? Mathf.Max(0f, (energyPips.sizeDelta.y - (rows * size + (rows - 1) * gap)) / 2f) : 0f;
            for (int i = 0; i < n; i++)
            {
                int row = i / perRow, col = i % perRow, inRow = Mathf.Min(perRow, n - row * perRow);
                float x = (energyPips.sizeDelta.x - (inRow * size + (inRow - 1) * gap)) / 2f + col * (size + gap);
                var c = i < left ? CQi : i < shortTo ? CRed : CRaised;
                energyPipRts.Add(Img(N(energyPips, "Pip", x, y0 + row * (size + gap), size, size), c, 0, UISprites.Circle).rectTransform);
            }
        }

        /// <summary>A receipt stamped on the ground tile a card acted from: "-3" in Energy colour, "needs 3" in red.</summary>
        RectTransform AddReceipt(int tile, string text, Color c)
        {
            var rt = N(receiptLayer, "Receipt", 0, 0, 10, 22);
            rt.pivot = new Vector2(0.5f, 0.5f);
            Img(rt, CBg.WithAlpha(0.88f), 11f);
            FillRing(rt, c, 2f);
            var t = Txt(rt, "T", 0, 0, 10, 22, text, text.Length > 3 ? 13 : 16, c, TextAnchor.MiddleCenter, true);
            float w = Mathf.Max(40f, t.preferredWidth + 16f);
            rt.sizeDelta = new Vector2(w, 22);
            t.rectTransform.sizeDelta = new Vector2(w, 22);
            receipts.Add((tile, rt));
            PlaceReceipt(tile, rt);
            return rt;
        }

        /// <summary>A receipt sits in the middle of its ground tile (the map moves when the page is laid out again).</summary>
        void PlaceReceipt(int tile, RectTransform rt) => rt.anchoredPosition = new Vector2(OffX + tile * T + T / 2, -(GY + T / 2));

        void ClearReceipts()
        {
            foreach (var (_, rt) in receipts) if (rt) Destroy(rt.gameObject);
            receipts.Clear();
        }

        /// <summary>
        /// A jump pays: the pips it spends leave the runner panel one after another and fly to its receipt on the ground,
        /// which counts them as they land (-1, -2, -3). Returns how long that takes in ms, so the runner can wait for it.
        /// </summary>
        float FlyPips(List<(Vector3 pos, float size)> from, RectTransform receipt, int spent)
        {
            const float flight = 420f, stagger = 80f;
            var label = receipt.GetComponentInChildren<Text>();
            if (from.Count == 0) return 0f;
            receipt.gameObject.SetActive(false);
            int landed = 0;
            for (int i = 0; i < from.Count; i++)
            {
                int k = i;
                StartCoroutine(FlyPip(pipLayer, from[i].pos, from[i].size, receipt, flight, k * stagger, () =>
                {
                    landed++;
                    if (!receipt) return;
                    receipt.gameObject.SetActive(true);
                    if (label) label.text = "-" + (landed >= from.Count ? spent : landed);
                    StartCoroutine(Pop(receipt));
                }));
            }
            return flight + stagger * (from.Count - 1);
        }

        IEnumerator FlyPip(RectTransform layer, Vector3 a, float size, RectTransform to, float ms, float delay, Action onLand)
        {
            if (delay > 0) yield return Wait(delay);
            var pip = N(layer, "SpentPip", 0, 0, size, size);
            pip.pivot = new Vector2(0.5f, 0.5f);
            flying.Add(pip.gameObject);
            Img(pip, CQi, 0, UISprites.Circle);
            pip.position = a;
            float lift = 110f * layer.lossyScale.y;
            for (float t = 0; t < ms / 1000f; t += Time.deltaTime)
            {
                float k = t / (ms / 1000f), e = k * k * (3f - 2f * k);
                Vector3 b = to ? to.TransformPoint(to.rect.center) : a;
                pip.position = Vector3.Lerp(a, b, e) + Vector3.up * Mathf.Sin(Mathf.PI * k) * lift;
                pip.localScale = Vector3.one * Mathf.Lerp(1f, 0.7f, k);
                yield return null;
            }
            flying.Remove(pip.gameObject);
            Destroy(pip.gameObject);
            onLand();
        }

        IEnumerator Pop(RectTransform rt)
        {
            yield return Tween(150, k => { if (rt) rt.localScale = Vector3.one * (1.4f - 0.4f * k); });
        }

        /// <summary>A card fired without enough Energy: the Energy block flashes red.</summary>
        IEnumerator FlashEnergy()
        {
            for (int k = 0; k < 4; k++)
            {
                for (float t = 0; t < 0.3f; t += Time.deltaTime)
                {
                    float p = Mathf.Sin(t / 0.3f * Mathf.PI);
                    energyGlow.color = CRed.WithAlpha(0.7f * p);
                    energyLabel.color = Color.Lerp(CDim, Color.white, p);
                    energyBox.localScale = Vector3.one * (1f + 0.15f * p);
                    yield return null;
                }
            }
            energyGlow.color = CRed.WithAlpha(0f);
            energyLabel.color = CDim;
            energyBox.localScale = Vector3.one;
        }

        /// <summary>
        /// The first true card cannot pay: the Energy block pulses red and the banner says what was missing. The banner stays
        /// until the cards change. An open hint keeps the banner: the ghost runs again with the same cards, and the warning
        /// must not push the hint away.
        /// </summary>
        void ShowStarve(CardData card, int x)
        {
            // The pips the card is short of turn red, and the ground it stood on gets a red receipt with the price.
            RenderEnergy(CostOf(card));
            AddReceipt(x, "needs " + CostOf(card), CRed);
            StartCoroutine(FlashEnergy());
            if (hintsShown > 0) return;
            ShowBanner("Not enough Energy: " + Name[card.Then] + " needs " + CostOf(card) + ", only " + energy.GetValueOrDefault() + " left.", CRed);
            starveShown = true;
        }

        // ---------- the run (runOnce / readInOrder / loop) ----------

        float Px(int i) => OffX + i * T + T / 2;
        float OffX => (W - map.Length * T) / 2;
        static bool Standable(char t) => t == 'g' || t == 'f';

        /// <summary>One condition against the tile ahead (t) and the one after it (t2).</summary>
        static bool Test(string cond, bool neg, char t, char t2)
        {
            if (cond == "notground") return !Standable(t);
            bool b = cond == "ground" ? Standable(t) : cond == "pit" ? t == 'p' : cond == "spike" ? t == 's' : cond == "ground2" && Standable(t2);
            return neg ? !b : b;
        }

        /// <summary>A card's IF holds; an AND card needs both of its conditions.</summary>
        static bool Matches(CardData c, char t, char t2) =>
            Test(c.If, c.Not, t, t2) && (!c.And || (c.If2 != null && Test(c.If2, c.Not2, t, t2)));

        static IEnumerator Wait(float ms) { yield return new WaitForSeconds(ms / 1000f); }

        /// <summary>A step's time in ms: the normal one, or the quicker one in a Fast stage (T1, T2, T3, T4).</summary>
        float Ms(float normal, float fast) => St.Fast ? fast : normal;

        IEnumerator Tween(float ms, Action<float> f)
        {
            for (float t = 0; t < ms / 1000f; t += Time.deltaTime)
            {
                f(Mathf.Clamp01(t / (ms / 1000f)));
                yield return null;
            }
            f(1f);
        }

        string runResult;

        IEnumerator RunOnce()
        {
            ResetRunner();
            ClearReceipts();
            energy = St.Energy;
            RenderEnergy();
            int x = 0;
            yield return Wait(title ? 250 : Ms(500, 300));
            while (true)
            {
                if (map[x] == 'f') { runResult = "win"; yield break; }
                char ahead = x + 1 < map.Length ? map[x + 1] : 'g';
                char ahead2 = x + 2 < map.Length ? map[x + 2] : 'H';
                int fire = cards.FindIndex(c => c.Complete && Matches(c, ahead, ahead2));
                bool starved = fire >= 0 && energy.HasValue && energy.Value < CostOf(cards[fire]);
                beam = (x + 1, fire >= 0);
                if (cards.Count > 1 && fire >= 0)
                {
                    yield return ReadInOrder(fire, ahead, ahead2, starved, x);
                }
                else if (fire >= 0)
                {
                    hl = x + 1;
                    if (cards[fire].And) { hl2 = x + 2; SecState(headViews[fire], "if2", "lit"); }
                    SecState(headViews[fire], "if", "lit");
                    yield return Wait(slow ? 700 : Ms(260, 180));
                    if (starved) { SecState(headViews[fire], "then", "starve"); ShowStarve(cards[fire], x); }
                    else SecState(headViews[fire], "then", "lit");
                    yield return Wait(starved ? 1600 : slow ? 450 : Ms(160, 120));
                }
                else yield return Wait(slow ? 120 : Ms(40, 20));

                string act = fire >= 0 && !starved ? cards[fire].Then : "walk";
                if (energy.HasValue && act != "walk")
                {
                    int spent = CostOf(cards[fire]), before = energy.Value;
                    // Where the spent pips are now (the rightmost lit ones, the last one first), before they go grey.
                    var root = (RectTransform)transform;
                    var starts = new List<(Vector3 pos, float size)>();
                    for (int k = before - 1; k >= Mathf.Max(0, before - spent); k--)
                    {
                        if (k >= energyPipRts.Count || !energyPipRts[k]) continue;
                        var p = energyPipRts[k];
                        starts.Add((p.TransformPoint(p.rect.center), p.rect.width * p.lossyScale.x / root.lossyScale.x));
                    }
                    energy -= spent;
                    RenderEnergy();
                    // The spent pips fly from the runner panel to a receipt on the ground the runner takes off from.
                    float flyMs = FlyPips(starts, AddReceipt(x, "-" + spent, CQi), spent);
                    // The Energy block lights up, shows what was spent, and the runner waits until the pips have landed.
                    energySpent.text = "-" + spent;
                    energyBox.localScale = Vector3.one * 1.12f;
                    energyGlow.color = CQi.WithAlpha(0.22f);
                    var cardCost = fire >= 0 && fire < headViews.Count ? headViews[fire].BandCost : null;
                    if (cardCost) foreach (Transform pip in cardCost) pip.localScale = Vector3.one * 1.5f;
                    yield return Wait(Mathf.Max(Ms(900, 550), flyMs + 150));
                    energyBox.localScale = Vector3.one;
                    energyGlow.color = CQi.WithAlpha(0f);
                    energySpent.text = "";
                    if (cardCost) foreach (Transform pip in cardCost) pip.localScale = Vector3.one;
                }
                int to = x + Dist[act];
                float from = rx, dest = Px(to);
                float hgt = act == "jump" ? 78 : act == "bigjump" ? 92 : 0;
                float ms = act == "walk" ? (title ? 190 : Ms(280, 190)) : slow ? 800 : act == "jump" ? Ms(520, 420) : Ms(620, 500);
                yield return Tween(ms, k =>
                {
                    rx = from + (dest - from) * k;
                    ry = hgt > 0 ? -Mathf.Sin(Mathf.PI * k) * hgt : -Mathf.Abs(Mathf.Sin(Mathf.PI * k * 2)) * 3;
                });
                beam = null; hl = null; hl2 = null;
                ClearLit();
                x = to;
                char t = x < map.Length ? map[x] : 'p';
                if (t == 'p')
                {
                    mark = x;
                    float a0 = ghost ? 0.55f : 1f;
                    yield return Tween(500, k => { rfall = k * k * 120; ralpha = a0 * (1 - k); });
                    runResult = "dead";
                    yield break;
                }
                if (t == 's')
                {
                    mark = x;
                    Burst(rx, GY - 20, CSpike, 14);
                    float a0 = ghost ? 0.55f : 1f;
                    yield return Tween(450, k => { rrot = k * Mathf.PI / 2; ralpha = a0 * (1 - k * 0.7f); });
                    runResult = "dead";
                    yield break;
                }
            }
        }

        // Several cards: every check starts with all cards grey. A pointer moves from the left card to the right one;
        // each card it reaches gets a red cross (no match) or a gold tick (match). At the first tick it stops.
        IEnumerator ReadInOrder(int fire, char ahead, char ahead2, bool starved, int x)
        {
            foreach (var v in headViews) { CardState(v, "unread"); SetBadge(v, null); }
            reader.gameObject.SetActive(true);
            bool shadowed = fire >= 0 && cards.Where((c, i) => i > fire && c.Complete && Matches(c, ahead, ahead2)).Any();
            int last = fire >= 0 ? fire : headViews.Count - 1;
            for (int i = 0; i <= last; i++)
            {
                reader.anchoredPosition = new Vector2(i * HeadStep + CardW / 2, reader.anchoredPosition.y);
                CardState(headViews[i], "reading");
                yield return Wait(fire >= 0 ? Ms(320, 220) : Ms(150, 100));
                CardState(headViews[i], "");
                if (i == fire)
                {
                    SetBadge(headViews[i], true);
                    hl = beam?.tile;
                    if (cards[i].And) { hl2 = beam?.tile + 1; SecState(headViews[i], "if2", "lit"); }
                    SecState(headViews[i], "if", "lit");
                    yield return Wait(Ms(260, 180));
                    if (starved)
                    {
                        SecState(headViews[i], "then", "starve");
                        ShowStarve(cards[i], x);
                        yield return Wait(1600);
                        yield break;
                    }
                    SecState(headViews[i], "then", "lit");
                    if (shadowed) for (int j = i + 1; j < headViews.Count; j++) CardState(headViews[j], "never");
                    yield return Wait(shadowed ? Ms(1400, 900) : Ms(220, 150));
                    yield break;
                }
                SetBadge(headViews[i], false);
                // Hold the cross a moment so the miss is seen before the pointer moves on.
                yield return Wait(Ms(900, 500));
                CardState(headViews[i], "unread");
            }
        }

        IEnumerator Loop()
        {
            int deaths = 0;
            while (true)
            {
                yield return RunOnce();
                ReportRun(runResult == "win");
                if (runResult == "win") { Celebrate(); yield break; }
                deaths++;
                HintPanel();
                if (St.NotIntro && !groundTags)
                {
                    // T2, first fall: a label on the map points at every pit and spike.
                    groundTags = true;
                    BuildMap();
                }
                if (deaths >= 2) OfferHint();
                yield return Wait(Ms(700, 400));
            }
        }

        string lastReported;

        void ReportRun(bool win)
        {
            if (St.Watch) return;
            var ids = cards.Where(c => c.Complete)
                .Select(c => "IF " + (c.If == "notground" ? "NOT ground" : (c.Not ? "NOT " : "") + c.If) +
                             (c.And ? " AND " + (c.Not2 ? "NOT " : "") + c.If2 : "") + " THEN " + c.Then).ToList();
            string key = stage + "|" + string.Join(";", ids) + "|" + win;
            // The ghost runs again and again; each card setup counts once.
            if (key == lastReported) return;
            lastReported = key;
            RunEnded?.Invoke(StageLevel[stage], ids, win, hintsShown);
        }

        // ---------- hints ----------

        void OfferHint()
        {
            var s = St;
            if (s.Hints == null || hintsShown >= s.Hints.Length) return;
            hintBtn.gameObject.SetActive(true);
            hintBtnText.text = Core.GuideText.HintLabel(hintsShown + 1, s.Hints.Length);
            if (hintsShown == 0) nudge.gameObject.SetActive(true);
        }

        void OnHint()
        {
            var s = St;
            nudge.gameObject.SetActive(false);
            // The last step puts the solution's cards in, as in the chapters, instead of a line to copy.
            if (hintsShown >= s.Hints.Length - 1 && s.Solution != null)
            {
                hintsShown = s.Hints.Length;
                ApplySolution(s.Solution);
                return;
            }
            ShowBanner(s.Hints[hintsShown++], CGold);
            starveShown = false;
            if (hintsShown >= s.Hints.Length) hintBtn.gameObject.SetActive(false);
            else hintBtnText.text = Core.GuideText.HintLabel(hintsShown + 1, s.Hints.Length);
        }

        /// <summary>
        /// Apply solution: the lesson's solution cards replace the player's, as an edit does (the run stops, and the ghost
        /// runs the new cards at once). Nothing is left to blink. The button stays until the clear hides it.
        /// </summary>
        void ApplySolution(CardData[] solution)
        {
            if (won || panelOff) return;
            StopRun();
            cards = solution.Select(c => c.Copy()).ToList();
            pulse.Clear();
            ResetRunner();
            RenderCards();
            StartCoroutine(Loop());
        }

        void ShowBanner(string text, Color c)
        {
            bannerText.text = text;
            bannerText.color = c;
            bannerText.horizontalOverflow = HorizontalWrapMode.Overflow;
            float bw = Mathf.Min(bannerText.preferredWidth + 28, StageW * 0.7f);
            bannerText.horizontalOverflow = HorizontalWrapMode.Wrap;
            bannerText.rectTransform.sizeDelta = new Vector2(bw - 28, 36);
            float bh = Mathf.Max(36, bannerText.preferredHeight + 16);
            bannerText.rectTransform.sizeDelta = new Vector2(bw - 28, bh);
            banner.sizeDelta = new Vector2(bw, bh);
            banner.gameObject.SetActive(true);
        }

        // After a fall, every part of a card the player has not touched yet blinks: IF, THEN and the NOT button
        // (or the ">" that moves a card, in the order level). A part stops blinking once it is used.
        void HintPanel()
        {
            var s = St;
            if (s.NoBlink) return;
            IEnumerable<string> partsList;
            if (s.Locked) partsList = new[] { "0:move" };
            else if (s.LockIf) partsList = s.Reorder && !done.Contains("0:move") ? new[] { "0:move" } : new[] { "0:then" };
            else
            {
                int empty = cards.FindIndex(c => !c.Complete);
                int i = empty >= 0 ? empty : 0;
                var list = s.Blink ?? new[] { "if", "then" }.Concat(s.NotChip ? new[] { "not" } : new string[0]).ToArray();
                partsList = list.Select(p => i + ":" + p);
            }
            foreach (var p in partsList) if (!done.Contains(p)) pulse.Add(p);
            ApplyPulse();
        }

        readonly List<(RectTransform rt, Image frame)> pulsing = new List<(RectTransform, Image)>();

        void ApplyPulse()
        {
            foreach (var p in pulsing) if (p.frame) Destroy(p.frame.gameObject);
            pulsing.Clear();
            for (int i = 0; i < bigViews.Count; i++)
            {
                var v = bigViews[i];
                var el = new Dictionary<string, RectTransform>
                {
                    { "if", v.IfSec }, { "if2", v.If2Sec }, { "then", v.ThenSec }, { "not", v.NotChip }, { "not2", v.Not2Chip },
                    { "and", v.AndChip }, { "move", v.Move },
                };
                foreach (var kv in el)
                    if (kv.Value != null && pulse.Contains(i + ":" + kv.Key))
                        AddPulse(kv.Value, kv.Key == "not" || kv.Key == "not2" || kv.Key == "and" ? 7f : 8f);
            }
        }

        void AddPulse(RectTransform target, float radius)
        {
            var frame = FillRing(target, CGold, 2f);
            frame.name = "Pulse";
            pulsing.Add((target, frame));
        }

        void Used(string part)
        {
            done.Add(part);
            pulse.Remove(part);
        }

        // ---------- win / next ----------

        void Celebrate()
        {
            won = true;
            ghost = false;
            ralpha = 1f;
            // Cleared: no more "Stuck? Try a hint" over the cards, and no Hint button next to NEXT.
            hintBtn.gameObject.SetActive(false);
            nudge.gameObject.SetActive(false);
            foreach (var v in headViews) CardState(v, "win");
            panelOff = true;
            for (int i = 0; i < 4; i++) StartCoroutine(DelayedBurst(i));
            RenderDots(true);
            if (!St.Watch) Cleared?.Invoke(StageLevel[stage]);
            ShowNext();
        }

        IEnumerator DelayedBurst(int i)
        {
            yield return Wait(i * 150);
            Burst(Px(map.Length - 1), GY - 70, new[] { CGold, CFinish, CJump, H(0xf472b6) }[i], 18);
        }

        IEnumerator After(float ms, Action a)
        {
            yield return Wait(ms);
            a();
        }

        void ShowNext() => SetNext(true);

        // ---------- particles ----------

        void Burst(float x, float y, Color c, int n)
        {
            for (int i = 0; i < n; i++)
            {
                float a = UnityEngine.Random.value * Mathf.PI * 2, v = 2 + UnityEngine.Random.value * 4;
                var img = Box(fx, "P", 0, 0, 6, 6, c);
                parts.Add(new Particle { Rt = img.rectTransform, Img = img, X = x, Y = y, Vx = Mathf.Cos(a) * v, Vy = Mathf.Sin(a) * v - 3, Life = 1 });
            }
        }

        // ---------- the lessons (where the chapters have the run log) ----------

        /// <summary>
        /// The lessons of this tutorial, one row each with a dot (done green, this one gold), and what comes after them:
        /// the tutorial is short, and chapter 1 follows straight on.
        /// </summary>
        void RenderDots(bool doneCurrent)
        {
            UIKit.DestroyChildren(dotsRt);
            bool tutorial = Group(stage) == "T";
            lessonsTitle.text = tutorial ? "TUTORIAL" : "AND GUIDE";
            int n = 0;
            for (int i = 0; i < Stages.Length; i++)
            {
                if (Group(i) != Group(stage) || Stages[i].TitleOnly) continue;
                bool isDone = i < stage || (i == stage && doneCurrent), now = i == stage && !isDone;
                Img(N(dotsRt, "Dot", 0, n * 20 + 4, 11, 11), isDone ? CAccent : now ? CGold : CRaised, 0, UISprites.Circle);
                string name = tutorial ? StageLevel[i] + "   " + (LevelDatabase.Get(StageLevel[i])?.Title ?? "")
                    : Stages[i].Watch ? "Watch an AND card" : "Your turn";
                Txt(dotsRt, "Name", 20, n * 20, 280, 19, name, 14, now ? CText : isDone ? CDim : CFaint, TextAnchor.MiddleLeft, now);
                n++;
            }
            int lastStage = Enumerable.Range(0, Stages.Length).Last(j => Group(j) == Group(stage));
            var last = LevelDatabase.Get(StageLevel[lastStage]);
            var after = last != null ? LevelDatabase.Next(last) : null;
            lessonsNext.text = after == null ? "" : tutorial ? "Next up: Chapter 1" : "Next up: " + after.Id + " " + after.Title;
        }

        // ---------- picking (IF / THEN) and moving cards ----------

        void BuildPicker(RectTransform root)
        {
            pickerRoot = UIKit.Fill(root, "Picker");
            var dim = pickerRoot.gameObject.AddComponent<Image>();
            dim.color = new Color(0, 0, 0, 0.53f);
            Btn(pickerRoot, ClosePicker).transition = Selectable.Transition.None;
            var box = N(pickerRoot, "Box", 0, 0, 400, 200);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
            Img(box, CSurface, 16f).raycastTarget = true;
            box.gameObject.AddComponent<Button>().transition = Selectable.Transition.None;   // clicks on the box do not close it
            pickTitle = Txt(box, "Title", 18, 16, 300, 20, "", 16, CGold);
            pickerGrid = N(box, "Grid", 18, 48, 300, 84);
            var cancel = N(box, "Cancel", 0, 0, 72, 31);
            Img(cancel, CRaised, 8f);
            Txt(cancel, "T", 0, 0, 72, 31, "Cancel", 13, CText, TextAnchor.MiddleCenter, true);
            Btn(cancel, ClosePicker);
            pickerRoot.gameObject.SetActive(false);
        }

        void OpenPicker(int i, string kind)
        {
            if (won || panelOff) return;
            var s = St;
            var card = cards[i];
            pickTitle.text = kind == "if" ? "IF ..." : kind == "if2" ? "AND ..." : "THEN ...";
            UIKit.DestroyChildren(pickerGrid);
            string cur = kind == "then" ? card.Then : kind == "if2" ? (s.NotChip ? card.If2 : If2Key(card))
                : card.Not && !s.NotChip ? "not" + card.If : card.If;
            var keys = kind == "if" ? s.Ifs : kind == "if2" ? s.If2s : s.Thens;
            // With Energy, a THEN option shows its price: one pip per Energy and the number in words under them.
            bool hasCost = kind == "then" && s.Energy.HasValue;
            float optH = hasCost ? 100 : 84;
            for (int k = 0; k < keys.Length; k++)
            {
                string key = keys[k];
                var opt = N(pickerGrid, "Opt", k * 120, 0, 110, optH);
                Img(opt, cur == key ? H(0x3f4a62) : CSurface2, 12f).raycastTarget = true;
                if (cur == key) Ring(opt, "Sel", 0, 0, 110, optH, CGold, 2f);
                Diagram(opt, (110 - 84) / 2f, hasCost ? 6 : 12, 84, 40, kind == "then" ? "then" : "if", key, false);
                Txt(opt, "Name", 0, hasCost ? 46 : 54, 110, 16, Name[key], 12, CText, TextAnchor.MiddleCenter, true);
                if (hasCost)
                {
                    int c = Cost[key] + (card.And ? 1 : 0);
                    var pr = N(opt, "Cost", (110 - (c * 12 - 3)) / 2f, 66, c * 12 - 3, 9);
                    Pips(pr, c, 9, false);
                    Txt(opt, "CostText", 0, 79, 110, 15, c + " Energy", 12, CQi, TextAnchor.MiddleCenter, true);
                }
                if (s.PulseOpt == key && cur != key) AddPulse(opt, 12f);
                Btn(opt, () => { ClosePicker(); Choose(i, kind, key); });
            }
            float gw = keys.Length * 120 - 10;
            float bw = Mathf.Max(gw + 36, 200);
            var box = (RectTransform)pickTitle.transform.parent;
            box.sizeDelta = new Vector2(bw, 48 + optH + 12 + 31 + 14);
            pickerGrid.anchoredPosition = new Vector2((bw - gw) / 2f, -48);
            var cancel = box.Find("Cancel") as RectTransform;
            cancel.anchoredPosition = new Vector2((bw - 72) / 2f, -(48 + optH + 12));
            pickerRoot.gameObject.SetActive(true);
            pickerRoot.SetAsLastSibling();
        }

        void ClosePicker() => pickerRoot.gameObject.SetActive(false);

        void Choose(int i, string kind, string key)
        {
            if (won) return;
            Used(i + ":" + kind);
            StopRun();
            ResetRunner();
            var prev = cards.Select(c => c.Copy()).ToList();
            var c2 = cards[i].Copy();
            if (kind == "then") c2.Then = key;
            // With a NOT button on the AND row, picking its condition keeps the NOT setting, as on the first row.
            else if (kind == "if2" && St.NotChip) c2.If2 = key;
            else if (kind == "if2") { c2.Not2 = key.StartsWith("not"); c2.If2 = c2.Not2 ? key.Substring(3) : key; }
            else if (key == "notground") { c2.If = "ground"; c2.Not = true; }
            // With a NOT button on the card, picking a new condition keeps the NOT setting.
            else { c2.If = key; c2.Not = St.NotChip && cards[i].Not; }
            cards[i] = c2;
            // The loadout card changes first; the card over the runner catches up when the copy lands.
            RenderCards(prev, cards);
            var from = kind == "if" ? bigViews[i].IfDiaArea : kind == "if2" ? bigViews[i].If2DiaArea : bigViews[i].ThenDiaArea;
            var target = kind == "if" ? headViews[i].IfDiaArea : kind == "if2" ? headViews[i].If2DiaArea : headViews[i].ThenDiaArea;
            int my = token;
            StartCoroutine(Fly(from, kind == "then" ? "then" : "if", kind == "if" ? c2.If : key, kind == "if" ? c2.Not : kind == "if2" && c2.Not2, target, () =>
            {
                if (my != token) return;
                RenderCards();
                StartCoroutine(Loop());
            }));
        }

        IEnumerator Fly(RectTransform from, string kind, string key, bool neg, RectTransform to, Action doneCb)
        {
            var root = (RectTransform)transform;
            var fly = N(root, "Fly", 0, 0, from.rect.width, from.rect.height);
            flying.Add(fly.gameObject);
            fly.pivot = new Vector2(0f, 1f);
            Img(fly, CSurface2, 12f);
            Diagram(fly, 0, 0, from.rect.width, from.rect.height, kind, key, neg);
            Vector3 a = from.TransformPoint(new Vector3(from.rect.xMin, from.rect.yMax));
            Vector3 b = to.TransformPoint(new Vector3(to.rect.xMin, to.rect.yMax));
            float sa = from.lossyScale.x, sb = to.lossyScale.x * to.rect.height / Mathf.Max(1f, from.rect.height);
            fly.position = a;
            fly.localScale = Vector3.one * (sa / root.lossyScale.x);
            yield return null;
            for (float t = 0; t < 0.35f; t += Time.deltaTime)
            {
                float k = t / 0.35f;
                k = k * k;
                fly.position = Vector3.Lerp(a, b, k);
                fly.localScale = Vector3.one * Mathf.Lerp(sa, sb, k) / root.lossyScale.x;
                yield return null;
            }
            yield return Wait(30);
            flying.Remove(fly.gameObject);
            Destroy(fly.gameObject);
            doneCb();
        }

        void ToggleNot(int i)
        {
            if (won || panelOff) return;
            Used(i + ":not");
            StopRun();
            cards[i] = cards[i].Copy();
            cards[i].Not = !cards[i].Not;
            ResetRunner();
            RenderCards();
            SecState(headViews[i], "if", "lit");
            int my = token;
            StartCoroutine(After(350, () => { if (my == token && i < headViews.Count) SecState(headViews[i], "if", ""); }));
            StartCoroutine(Loop());
        }

        /// <summary>The NOT button of card i's AND row (as ToggleNot for the first row).</summary>
        void ToggleNot2(int i)
        {
            if (won || panelOff) return;
            Used(i + ":not2");
            StopRun();
            cards[i] = cards[i].Copy();
            cards[i].Not2 = !cards[i].Not2;
            ResetRunner();
            RenderCards();
            SecState(headViews[i], "if2", "lit");
            int my = token;
            StartCoroutine(After(350, () => { if (my == token && i < headViews.Count) SecState(headViews[i], "if2", ""); }));
            StartCoroutine(Loop());
        }

        /// <summary>"+AND" turns card i into an AND card with an empty second row, or back into a one-condition card.</summary>
        void ToggleAnd(int i)
        {
            if (won || panelOff) return;
            Used(i + ":and");
            StopRun();
            var c = cards[i].Copy();
            c.And = !c.And;
            c.If2 = null;
            c.Not2 = false;
            cards[i] = c;
            ResetRunner();
            RenderCards();
            StartCoroutine(Loop());
        }

        void MoveCard(int i, int d)
        {
            int j = i + d;
            if (won || panelOff || j < 0 || j >= cards.Count) return;
            Used("0:move");
            StopRun();
            (cards[i], cards[j]) = (cards[j], cards[i]);
            ResetRunner();
            RenderCards();
            StartCoroutine(Shake(bubble));
            StartCoroutine(Loop());
        }

        IEnumerator Shake(RectTransform rt)
        {
            float[] keys = { 0, -7, 7, -5, 5, 0 };
            for (float t = 0; t < 0.45f; t += Time.deltaTime)
            {
                float p = t / 0.45f * 5f;
                int k = Mathf.Min(4, (int)p);
                shakeX = Mathf.Lerp(keys[k], keys[k + 1], p - k);
                yield return null;
            }
            shakeX = 0;
        }

        float shakeX;
        readonly List<GameObject> flying = new List<GameObject>();

        /// <summary>Stops the run and every pending step (token++ in the prototype).</summary>
        void StopRun()
        {
            token++;
            StopAllCoroutines();
            // A copy still in the air would stay where it was stopped.
            foreach (var f in flying) if (f) Destroy(f);
            flying.Clear();
            ClearReceipts();
            shakeX = 0;
            energyBox.localScale = Vector3.one;
            // The cards changed: the Energy warning no longer applies. (It is only shown while no hint is open.)
            if (starveShown)
            {
                starveShown = false;
                banner.gameObject.SetActive(false);
            }
        }

        void StopAll()
        {
            StopRun();
            ClosePicker();
            introRoot.gameObject.SetActive(false);
            notIntroRoot.gameObject.SetActive(false);
            if (oiCycle != null) StopCoroutine(oiCycle);
            orderIntroRoot.gameObject.SetActive(false);
        }

        // ---------- stages (playStage) ----------

        /// <summary>The first stage of a tutorial level that the tutorial plays (title-only stages are skipped).</summary>
        static int FirstStageOf(string levelId)
        {
            for (int j = 0; j < Stages.Length; j++)
                if (StageLevel[j] == levelId && !Stages[j].TitleOnly) return j;
            return Array.FindIndex(Stages, st => !st.TitleOnly);
        }

        /// <summary>Opens the tutorial at the first stage of a tutorial level ("T1" starts with the card breaking).</summary>
        public void Open(string levelId)
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            title = false;
            TitleLayout(0f);
            HideUntilFitted();
            PlayStage(FirstStageOf(levelId), false);
        }

        public void Close()
        {
            StopAll();
            gameObject.SetActive(false);
        }

        void PlayStage(int i, bool fromNext)
        {
            // After the last stage, the Next button leads to the level list.
            if (fromNext && i == stage && won) { StopAll(); Finished?.Invoke(StageLevel[stage]); return; }
            StopRun();
            StartCoroutine(PlayStageRoutine(i));
        }

        /// <summary>Sets up a stage's map, cards, runner and top bar (no run, no intro).</summary>
        void LoadStage(int i)
        {
            var s = Stages[i];
            stage = i;
            foreach (var p in parts) Destroy(p.Rt.gameObject);
            parts.Clear();
            ClearReceipts();
            map = s.Map;
            cards = s.Cards.Select(c => c.Copy()).ToList();
            ghost = !s.Watch;
            slow = s.Watch;
            won = false;
            panelOff = false;
            groundTags = false;
            starveShown = false;
            pulse.Clear();
            done.Clear();
            // The AND guide's own turn: "+AND" blinks from the start, not only after the first fall.
            if (s.AndChip && !s.Watch) pulse.Add("0:and");
            hintsShown = 0;
            lastReported = null;
            hintBtn.gameObject.SetActive(false);
            banner.gameObject.SetActive(false);
            nudge.gameObject.SetActive(false);
            // The header reads like a chapter level's: id, title, and the hint line under the title.
            lvlText.text = s.Id;
            titleText.text = LevelDatabase.Get(s.Id)?.Title ?? "";
            // The tutorial's header is just the chip and the lesson's one-word title (Cards, NOT, Order, Energy), centred:
            // no line under it. The AND guide keeps its line.
            bool noLine = Group(i) == "T";
            hintText.text = noLine ? "" : s.Hint ?? "";
            var titleRt = (RectTransform)titleText.transform.parent;
            titleRt.anchorMin = new Vector2(0, noLine ? 0f : 0.5f);
            titleRt.offsetMin = new Vector2(222, noLine ? 6f : -2f);
            titleText.alignment = noLine ? TextAnchor.MiddleLeft : TextAnchor.LowerLeft;
            SetNext(false);
            RenderDots(false);
            Layout(true);   // the map's scale depends on its length; this also builds the map
            ResetRunner();
        }

        IEnumerator PlayStageRoutine(int i)
        {
            var s = Stages[i];
            LoadStage(i);
            if (!s.Watch) StageStarted?.Invoke(StageLevel[i]);
            if (s.BreakFrom != null)
            {
                // The card from the last stage shows up, then cracks and goes blank.
                cards = s.BreakFrom.Select(c => c.Copy()).ToList();
                RenderCards();
                yield return Wait(900);
                StartCoroutine(Shake(bubble));
                Burst(rx, GY - 140, H(0xcbd5e1), 12);
                yield return Wait(450);
                cards = s.Cards.Select(c => c.Copy()).ToList();
            }
            RenderCards();
            energy = s.Energy;
            RenderEnergy();
            if (s.NewAction != null || s.NewEnergy || s.NewOrder || s.NewAnd || s.NewTiles || s.NotIntro)
            {
                bool closed = false;
                if (s.NewAnd) ShowAndIntro(() => closed = true);
                else if (s.NotIntro) ShowNotIntro(() => closed = true);
                else if (s.NewAction != null) ShowNewAction(() => closed = true);
                else if (s.NewEnergy) ShowEnergyIntro(() => closed = true);
                else if (s.NewTiles) ShowTilesIntro(() => closed = true);
                else ShowOrderIntro(() => closed = true);
                while (!closed) yield return null;
            }
            yield return Wait(400);
            if (s.Watch)
            {
                yield return RunOnce();
                if (runResult == "win") Celebrate();
            }
            else yield return Loop();
        }

        void BuildMap()
        {
            UIKit.DestroyChildren(mapLayer);
            float ox = OffX;
            // As in the chapters (MapView): the edge walls stand 2.4 tiles over the ground and reach down to the bottom of
            // the ground row; a pit is a hole one tile deep.
            Box(mapLayer, "WallL", ox - T, GY - 2.4f * T, T, 3.4f * T, CWall);
            Box(mapLayer, "WallR", ox + map.Length * T, GY - 2.4f * T, T, 3.4f * T, CWall);
            for (int i = 0; i < map.Length; i++)
            {
                char t = map[i];
                float x0 = ox + i * T;
                if (t == 'p') { Box(mapLayer, "Pit", x0 + 1, GY, T - 2, T, CPit); continue; }
                Box(mapLayer, "Ground", x0 + 1, GY, T - 2, T, i % 2 == 1 ? CGroundDark : CGround);
                if (t == 's')
                    for (int k = 0; k < 3; k++)
                        Img(N(mapLayer, "Spike", x0 + 6 + k * 14, GY - 26, 14, 26), CSpike, 0, UISprites.Triangle);
                if (t == 'f')
                {
                    Box(mapLayer, "Pole", x0 + T / 2 + 6, GY - 66, 3, 66, H(0xeef1f5));
                    Box(mapLayer, "Flag", x0 + T / 2 - 15, GY - 66, 21, 20, CFinish);
                }
            }
            if (!groundTags) return;
            // T2 after the first fall: one "These are NOT Ground!" label over the middle of the dangers, with an arrow from it
            // to every pit and spike, so it is plain that one NOT Ground ahead card finds them all.
            var danger = Enumerable.Range(0, map.Length).Where(k => map[k] == 'p' || map[k] == 's').ToList();
            if (danger.Count == 0) return;
            // The label sits a little over the spikes, inside the map area (whose top is y = 0) and below the hint banner;
            // the arrow tips stop just over the spikes' points (a pit gets the same height, so the arrows line up).
            const float tw = 180f, th = 26f;
            float tipY = GY - 32f;
            float ly = Mathf.Max(GY - 64f, th + 30f);   // the label's bottom edge
            float lx = ox + (danger.Min() + danger.Max() + 1) * T / 2f;
            var tag = N(mapLayer, "NotGroundTag", lx - tw / 2, ly - th, tw, th);
            Img(tag, CNot, 10f);
            Txt(tag, "T", 0, 0, tw, th, "These are NOT Ground!", 14, Color.white, TextAnchor.MiddleCenter, true);
            var from = new Vector2(lx, -ly);
            foreach (int k in danger)
            {
                var to = new Vector2(ox + k * T + T / 2, -tipY);
                var d = (to - from).normalized;
                float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                var line = N(mapLayer, "Pointer", 0, 0, Vector2.Distance(from, to) - 12, 3);
                line.pivot = new Vector2(0f, 0.5f);
                line.anchoredPosition = from;
                line.localRotation = Quaternion.Euler(0, 0, angle);
                Img(line, CNot);
                var head = N(mapLayer, "PointerHead", 0, 0, 16, 14);
                head.pivot = new Vector2(0.5f, 0.5f);
                head.anchoredPosition = to - d * 7;
                head.localRotation = Quaternion.Euler(0, 0, angle - 90);
                Img(head, CNot, 0, UISprites.Triangle);
            }
            tag.SetAsLastSibling();
        }

        // ---------- intro cards (showIntro / showNotIntro) ----------

        void BuildIntro(RectTransform root)
        {
            introRoot = UIKit.Fill(root, "Intro");
            Img(introRoot, new Color(0, 0, 0, 0.6f)).raycastTarget = true;
            var box = N(introRoot, "Box", 0, 0, 440, 280);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
            Img(box, CSurface, 16f);
            introTitle = Txt(box, "Title", 20, 18, 400, 20, "", 16, CGold, TextAnchor.MiddleLeft, true);
            introLeft = N(box, "Left", 0, 50, 110, 100);
            introEq = Txt(box, "Eq", 0, 50, 40, 100, "", 26, CDim, TextAnchor.MiddleCenter, true);
            introArrow = Arrow(box, "Arrow", 0, 0, 26, CDim, 0);
            introRight = N(box, "Right", 0, 50, 110, 100);
            introText = Txt(box, "Text", 20, 164, 400, 50, "", 13, CDim, TextAnchor.UpperCenter);
            introText.horizontalOverflow = HorizontalWrapMode.Wrap;
            var ok = N(box, "Ok", (440 - 72) / 2f, 228, 72, 31);
            Img(ok, CRaised, 8f);
            Txt(ok, "T", 0, 0, 72, 31, "Got it", 13, CText, TextAnchor.MiddleCenter, true);
            Btn(ok, () => { introRoot.gameObject.SetActive(false); introOk?.Invoke(); });
            introRoot.gameObject.SetActive(false);
        }

        /// <summary>One option tile (.opt) with a diagram, a name and optional cost pips.</summary>
        static void Opt(RectTransform holder, string kind, string key, string label, int pipCount, bool sel)
        {
            UIKit.DestroyChildren(holder);
            float h = pipCount > 0 ? 100 : 84;
            holder.sizeDelta = new Vector2(110, h);
            Img(N(holder, "Bg", 0, 0, 110, h), sel ? H(0x3f4a62) : CSurface2, 12f);
            if (sel) Ring(holder, "Sel", 0, 0, 110, h, CGold, 2f);
            Diagram(holder, 13, 8, 84, 40, kind, key, false);
            var t = Txt(holder, "Name", 4, 50, 102, 30, label, 12, CText, TextAnchor.UpperCenter, true);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            if (pipCount > 0)
            {
                var pr = N(holder, "Cost", (110 - (pipCount * 12 - 3)) / 2f, h - 18, pipCount * 12 - 3, 9);
                Pips(pr, pipCount, 9, false);
            }
        }

        void ShowIntro(string title, Action<RectTransform> left, Action<RectTransform> right, string eq, string text, Action onOk)
        {
            introTitle.text = title;
            left(introLeft);
            right(introRight);
            introEq.text = eq == "->" ? "" : eq;
            introArrow.gameObject.SetActive(eq == "->");
            float total = introLeft.sizeDelta.x + 16 + 40 + 16 + introRight.sizeDelta.x;
            float x0 = (440 - total) / 2f;
            introLeft.anchoredPosition = new Vector2(x0, -50);
            introEq.rectTransform.anchoredPosition = new Vector2(x0 + introLeft.sizeDelta.x + 16, -50);
            introRight.anchoredPosition = new Vector2(x0 + introLeft.sizeDelta.x + 72, -50);
            introText.text = text;
            float top = 50 + Mathf.Max(introLeft.sizeDelta.y, introRight.sizeDelta.y);
            introEq.rectTransform.sizeDelta = new Vector2(40, top - 50);
            introArrow.anchoredPosition = new Vector2(x0 + introLeft.sizeDelta.x + 16 + 7, -(50 + (top - 50) / 2f - 13));
            introText.rectTransform.anchoredPosition = new Vector2(20, -(top + 14));
            float th = introText.preferredHeight;
            var box = (RectTransform)introText.transform.parent;
            var ok = (RectTransform)box.Find("Ok");
            ok.anchoredPosition = new Vector2((440 - 72) / 2f, -(top + 14 + th + 12));
            box.sizeDelta = new Vector2(440, top + 14 + th + 12 + 31 + 16);
            introOk = onOk;
            introRoot.gameObject.SetActive(true);
            introRoot.SetAsLastSibling();
        }

        void ShowNewAction(Action onOk) => ShowIntro("NEW: BIG JUMP",
            h => Opt(h, "then", "jump", Name["jump"], 0, false), h => Opt(h, "then", "bigjump", Name["bigjump"], 0, true), "->",
            "Jump clears one tile. <b><color=#b89bff>Big Jump</color></b> clears two tiles in a row.", onOk);

        // T1, after the card breaks: what Ground and Pit are, before the player picks one for the IF.
        void ShowTilesIntro(Action onOk) => ShowIntro("NEW: GROUND AND PIT",
            h => TileIntro(h, 'g', "Ground: you can walk on it."), h => TileIntro(h, 'p', "Pit: you fall in."), "", "", onOk);

        /// <summary>One tile of T1's intro: the runner and the tile in front of it, with one line under them.</summary>
        static void TileIntro(RectTransform holder, char kind, string line)
        {
            UIKit.DestroyChildren(holder);
            holder.sizeDelta = new Vector2(150, 132);
            Img(N(holder, "Bg", 0, 0, 150, 132), CSurface2, 12f);
            var d = N(holder, "Svg", 0, 0, 46, 44);
            d.localScale = Vector3.one * 2.3f;
            d.anchoredPosition = new Vector2((150 - 46 * 2.3f) / 2f, -2f);
            DiaCell(d, 0, 'g', false);
            DiaCell(d, 1, kind, false);
            DiaRunner(d);
            var t = Txt(holder, "Line", 6, 100, 138, 26, line, 13, CText, TextAnchor.MiddleCenter, true);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        void ShowEnergyIntro(Action onOk) => ShowIntro("NEW: ENERGY",
            // Two loadout cards whose Energy pips (top right of each card) show the costs, Jump 1 and Big Jump 3, framed in
            // gold, with the price in words under each card.
            h => EnergyIntroCard(h, Cd("pit", "jump"), 1), h => EnergyIntroCard(h, Cd("pit", "bigjump"), 2), "",
            "Every jump costs <b><color=#4fd6e8>Energy</color></b>. Walking is free.\n" +
            "A card that can't pay does nothing, and the runner just walks.", onOk);

        /// <summary>T4's intro card: the loadout card with its cost framed, and what it costs in words under it.</summary>
        void EnergyIntroCard(RectTransform holder, CardData card, int n)
        {
            IntroCardOf(holder, card, n, markCost: true);
            float h = holder.sizeDelta.y;
            Txt(holder, "Price", -20, h + 8, 150, 18, Name[card.Then] + ": " + CostOf(card) + " Energy", 14, CQi, TextAnchor.MiddleCenter, true);
            holder.sizeDelta = new Vector2(110, h + 30);
        }

        void ShowAndIntro(Action onOk) => ShowIntro("NEW: AND",
            h => IntroCardOf(h, Cd("pit", "bigjump")), h => IntroCardOf(h, CdAnd("pit", "ground2", true, "bigjump")), "->",
            "<b><color=#4fd6e8>AND</color></b> adds a second condition. The card acts only when <b><color=#eef1f5>BOTH</color></b> are true.\n" +
            "An AND card costs 1 more Energy.", onOk);

        /// <summary>A loadout card shrunk to 110 wide, for the intro (the chapters' intro cards draw theirs the same size).</summary>
        /// <param name="markCost">The Energy pips get a thick gold frame, not blinking (T4's intro).</param>
        void IntroCardOf(RectTransform holder, CardData card, int n = 1, bool cost = true, bool markCost = false)
        {
            UIKit.DestroyChildren(holder);
            var v = BuildCard(holder, card, n, true, false, false, cost, false, 1);
            const float scale = 110f / 156f;
            v.Root.localScale = Vector3.one * scale;
            holder.sizeDelta = new Vector2(110, v.Height * scale);
            if (markCost && cost && card.Then != null)
            {
                // The pips sit right-aligned in the 62-wide BandCost (Pips: 11 each, 3 apart); frame just those. The card is
                // drawn at 110/156, so a 4-unit line is about 3 pixels on screen.
                int pips = CostOf(card);
                float pw = pips * 11 + (pips - 1) * 3;
                const float pad = 5f;
                Ring(v.BandCost, "CostFrame", 62 - pw - pad, -pad, pw + pad * 2, 11 + pad * 2, CGold, 4f).raycastTarget = false;
            }
        }

        /// <summary>miniCard inside an option tile: number band, condition diagram, action diagram (gap 3, padding 8).</summary>
        static void MiniCard(RectTransform holder, int n, Color color, string cond, string act, bool sel)
        {
            UIKit.DestroyChildren(holder);
            const float h = 8 + 16 + 3 + 40 + 3 + 40 + 8;
            holder.sizeDelta = new Vector2(110, h);
            Img(N(holder, "Bg", 0, 0, 110, h), sel ? H(0x3f4a62) : CSurface2, 12f);
            if (sel) Ring(holder, "Sel", 0, 0, 110, h, CGold, 2f);
            var band = Box(holder, "N", 55 - 17, 8, 34, 16, color, 6f);
            Txt(band.rectTransform, "T", 0, 0, 34, 16, n.ToString(), 11, CText, TextAnchor.MiddleCenter);
            Diagram(holder, 13, 27, 84, 40, "if", cond, false);
            Diagram(holder, 13, 70, 84, 40, "then", act, false);
        }

        void BuildNotIntro(RectTransform root)
        {
            notIntroRoot = UIKit.Fill(root, "NotIntro");
            Img(notIntroRoot, new Color(0, 0, 0, 0.6f)).raycastTarget = true;
            var box = N(notIntroRoot, "Box", 0, 0, 440, 350);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
            Img(box, CSurface, 16f);
            Txt(box, "Title", 20, 18, 400, 20, "NEW: THE NOT BUTTON", 16, CGold, TextAnchor.MiddleLeft, true);
            // Only the card: a finger taps its NOT button and the IF turns into NOT Ground ahead.
            niCardHolder = N(box, "Card", (440 - 132) / 2f, 50, 132, 210);
            var p = Txt(box, "Text", 20, 270, 400, 20, "Tap <b><color=#ff6b4a>NOT</color></b> on a card to flip what it looks for.", 13, CDim,
                TextAnchor.MiddleCenter);
            p.horizontalOverflow = HorizontalWrapMode.Wrap;
            var ok = N(box, "Ok", (440 - 72) / 2f, 302, 72, 31);
            Img(ok, CRaised, 8f);
            Txt(ok, "T", 0, 0, 72, 31, "Got it", 13, CText, TextAnchor.MiddleCenter, true);
            Btn(ok, () =>
            {
                if (niCycle != null) StopCoroutine(niCycle);
                notIntroRoot.gameObject.SetActive(false);
                var cb = niDone;
                niDone = null;
                cb?.Invoke();
            });
            notIntroRoot.gameObject.SetActive(false);
        }

        void ShowNotIntro(Action onOk)
        {
            niDone = onOk;
            notIntroRoot.gameObject.SetActive(true);
            notIntroRoot.SetAsLastSibling();
            niCycle = StartCoroutine(NotIntroCycle());
        }

        IEnumerator NotIntroCycle()
        {
            while (true)
            {
                UIKit.DestroyChildren(niCardHolder);
                var v = BuildCard(niCardHolder, Cd("ground", "jump"), 1, true, false, true, false, false, 1);
                v.Root.localScale = Vector3.one * (132f / 156f);
                var chip = v.NotChip;
                var f = N(niCardHolder, "Finger", 0, 0, 26, 26);
                f.pivot = new Vector2(0.5f, 0.5f);
                var fImg = Img(f, Color.white, 0, UISprites.Circle);
                var fRing = Img(N(f, "Ring", -2, -2, 30, 30), new Color(0, 0, 0, 0.67f), 0, UISprites.Circle);
                fRing.transform.SetAsFirstSibling();
                Vector3 chipPos = chip.TransformPoint(chip.rect.center);
                Vector3 local = niCardHolder.InverseTransformPoint(chipPos);
                Vector2 home = new Vector2(local.x, local.y);
                var group = f.gameObject.AddComponent<CanvasGroup>();
                group.alpha = 0;
                f.anchoredPosition = home + new Vector2(40, -50);
                yield return Wait(600);
                yield return Tween(350, k => { group.alpha = Mathf.Min(1, k * 1.75f); f.anchoredPosition = Vector2.Lerp(home + new Vector2(40, -50), home, k); });
                yield return Wait(150);
                yield return Tween(150, k => f.localScale = Vector3.one * Mathf.Lerp(1f, 0.8f, k));
                // tap: the chip turns on and the IF part shows NOT Ground ahead
                UIKit.DestroyChildren(niCardHolder);
                v = BuildCard(niCardHolder, Cd("ground", "jump", true), 1, true, false, true, false, false, 1);
                v.Root.localScale = Vector3.one * (132f / 156f);
                SecState(v, "if", "lit");
                f = N(niCardHolder, "Finger", 0, 0, 26, 26);
                f.pivot = new Vector2(0.5f, 0.5f);
                Img(f, Color.white, 0, UISprites.Circle);
                group = f.gameObject.AddComponent<CanvasGroup>();
                f.anchoredPosition = home;
                f.localScale = Vector3.one * 0.8f;
                yield return Tween(350, k => { group.alpha = 1 - k; f.anchoredPosition = Vector2.Lerp(home, home + new Vector2(30, -40), k); });
                yield return Wait(3200 - 600 - 350 - 150 - 150 - 350);
            }
        }

        // ---------- T3's intro: the move arrows (like the NOT intro) ----------

        const float OiScale = 132f / 156f, OiGap = 36f, OiTextH = 48f;

        void BuildOrderIntro(RectTransform root)
        {
            orderIntroRoot = UIKit.Fill(root, "OrderIntro");
            Img(orderIntroRoot, new Color(0, 0, 0, 0.6f)).raycastTarget = true;
            float cardH = CardHeight(true, false) * OiScale, textY = 50 + cardH + 14, okY = textY + OiTextH + 12;
            var box = N(orderIntroRoot, "Box", 0, 0, 440, okY + 31 + 16);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(0.5f, 0.5f);
            Img(box, CSurface, 16f);
            Txt(box, "Title", 20, 18, 400, 20, "NEW: CARD ORDER", 16, CGold, TextAnchor.MiddleLeft, true);
            // Two loadout cards with their move arrows; the arrows here only show, taps go nowhere.
            oiHolder = N(box, "Cards", 20, 50, 400, cardH);
            oiHolder.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            var p = Txt(box, "Text", 20, textY, 400, OiTextH,
                "Cards are checked <b><color=#eef1f5>from left to right</color></b>. Tap the arrows to swap them.\n" +
                "New card: <b><color=#b89bff>Big Jump</color></b>", 13, CDim, TextAnchor.UpperCenter);
            p.horizontalOverflow = HorizontalWrapMode.Wrap;
            var ok = N(box, "Ok", (440 - 72) / 2f, okY, 72, 31);
            Img(ok, CRaised, 8f);
            Txt(ok, "T", 0, 0, 72, 31, "Got it", 13, CText, TextAnchor.MiddleCenter, true);
            Btn(ok, () =>
            {
                if (oiCycle != null) StopCoroutine(oiCycle);
                orderIntroRoot.gameObject.SetActive(false);
                var cb = oiDone;
                oiDone = null;
                cb?.Invoke();
            });
            orderIntroRoot.gameObject.SetActive(false);
        }

        void ShowOrderIntro(Action onOk)
        {
            oiDone = onOk;
            orderIntroRoot.gameObject.SetActive(true);
            orderIntroRoot.SetAsLastSibling();
            oiCycle = StartCoroutine(OrderIntroCycle());
        }

        /// <summary>A loadout card with its move arrows (no Energy pips: T4 teaches Energy), shrunk, at x in the row.</summary>
        CardView OrderIntroCard(CardData card, int n, float x)
        {
            var v = BuildCard(oiHolder, card, n, true, false, false, false, true, 2);
            v.Root.localScale = Vector3.one * OiScale;
            v.Root.anchoredPosition = new Vector2(x, 0);
            return v;
        }

        /// <summary>
        /// Jump (card 1) and Big Jump (card 2); a finger taps card 1's ">", the two cards trade places and are renumbered,
        /// so Big Jump is read first. Then it starts over.
        /// </summary>
        IEnumerator OrderIntroCycle()
        {
            float w = 156f * OiScale, a = (400 - 2 * w - OiGap) / 2f, b = a + w + OiGap;
            var jump = Cd("spike", "jump");
            var big = Cd("pit", "bigjump");
            while (true)
            {
                UIKit.DestroyChildren(oiHolder);
                var v1 = OrderIntroCard(jump, 1, a);
                var v2 = OrderIntroCard(big, 2, b);
                Vector3 local = oiHolder.InverseTransformPoint(v1.Move.TransformPoint(v1.Move.rect.center));
                Vector2 home = new Vector2(local.x, local.y), from = home + new Vector2(40, -50);
                var f = IntroFinger(oiHolder, from, true, out var group);
                group.alpha = 0;
                yield return Wait(600);
                yield return Tween(350, k => { group.alpha = Mathf.Min(1, k * 1.75f); f.anchoredPosition = Vector2.Lerp(from, home, k); });
                yield return Wait(150);
                yield return Tween(150, k => f.localScale = Vector3.one * Mathf.Lerp(1f, 0.8f, k));
                // tap: card 1 lifts over card 2 and they trade places
                Destroy(f.gameObject);
                v1.Move.gameObject.SetActive(false);
                v1.Root.SetAsLastSibling();
                yield return Tween(450, k =>
                {
                    float e = k * k * (3 - 2 * k);
                    v1.Root.anchoredPosition = new Vector2(Mathf.Lerp(a, b, e), Mathf.Sin(k * Mathf.PI) * 14f);
                    v2.Root.anchoredPosition = new Vector2(Mathf.Lerp(b, a, e), 0);
                });
                // the new order: Big Jump is card 1 now, and the arrows follow
                UIKit.DestroyChildren(oiHolder);
                OrderIntroCard(big, 1, a);
                OrderIntroCard(jump, 2, b);
                f = IntroFinger(oiHolder, home, false, out group);
                f.localScale = Vector3.one * 0.8f;
                yield return Tween(350, k => { group.alpha = 1 - k; f.anchoredPosition = Vector2.Lerp(home, home + new Vector2(30, -40), k); });
                yield return Wait(1500);
            }
        }

        /// <summary>The intros' finger, as in the NOT intro: a white disc, with a dark ring while it moves in.</summary>
        static RectTransform IntroFinger(RectTransform parent, Vector2 pos, bool ring, out CanvasGroup group)
        {
            var f = N(parent, "Finger", 0, 0, 26, 26);
            f.pivot = new Vector2(0.5f, 0.5f);
            Img(f, Color.white, 0, UISprites.Circle);
            if (ring) Img(N(f, "Ring", -2, -2, 30, 30), new Color(0, 0, 0, 0.67f), 0, UISprites.Circle).transform.SetAsFirstSibling();
            group = f.gameObject.AddComponent<CanvasGroup>();
            f.anchoredPosition = pos;
            return f;
        }

        // ---------- drawing (draw) ----------

        void Update()
        {
            if (map.Length == 0) return;
            float ox = OffX;

            if (hl.HasValue)
            {
                hlImg.gameObject.SetActive(true);
                hlGlow.gameObject.SetActive(true);
                Place(hlImg, ox + hl.Value * T + 3, GY - 32, T - 6, T + 28);
                Place(hlGlow, ox + hl.Value * T + 3, GY - 32, T - 6, T + 28);
            }
            else { hlImg.gameObject.SetActive(false); hlGlow.gameObject.SetActive(false); }
            // An AND card also looks two tiles ahead (Ground 2 tiles ahead): that tile gets its own frame.
            hl2Img.gameObject.SetActive(hl2.HasValue);
            if (hl2.HasValue) Place(hl2Img, ox + hl2.Value * T + 3, GY - 32, T - 6, T + 28);

            // What the runner looks at: a dashed line to the next tile, gold when a card's IF matches it.
            int used = 0;
            if (beam.HasValue)
            {
                var a = new Vector2(rx + 8, GY + ry - 24);
                var b = new Vector2(ox + beam.Value.tile * T + T / 2, GY + 2);
                float len = Vector2.Distance(a, b);
                var dir = (b - a) / Mathf.Max(0.01f, len);
                float angle = Mathf.Atan2(-dir.y, dir.x) * Mathf.Rad2Deg;
                var col = beam.Value.lit ? CGold : new Color(0.933f, 0.945f, 0.961f, 0.45f);
                float th = beam.Value.lit ? 3 : 2;
                for (float d = 0; d < len && used < beamDashes.Count; d += 10)
                {
                    var dash = beamDashes[used++];
                    dash.gameObject.SetActive(true);
                    dash.color = col;
                    var p = a + dir * d;
                    dash.rectTransform.anchoredPosition = new Vector2(p.x, -p.y);
                    dash.rectTransform.sizeDelta = new Vector2(Mathf.Min(5, len - d), th);
                    dash.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
                }
            }
            for (int i = used; i < beamDashes.Count; i++) beamDashes[i].gameObject.SetActive(false);

            foreach (var (tile, rt) in receipts) if (rt) PlaceReceipt(tile, rt);

            markA.gameObject.SetActive(mark.HasValue);
            markB.gameObject.SetActive(mark.HasValue);
            if (mark.HasValue)
            {
                float cx = ox + mark.Value * T + T / 2, cy = GY - 40;
                foreach (var (m, ang) in new[] { (markA, 45f), (markB, -45f) })
                {
                    m.rectTransform.anchoredPosition = new Vector2(cx, -cy);
                    m.rectTransform.sizeDelta = new Vector2(6, 40);
                    m.rectTransform.localRotation = Quaternion.Euler(0, 0, ang);
                }
            }

            runnerRt.anchoredPosition = new Vector2(rx, -(GY + ry + rfall));
            runnerRt.pivot = new Vector2(0.5f, 0f);
            runnerRt.localRotation = Quaternion.Euler(0, 0, -rrot * Mathf.Rad2Deg);
            runnerImg.color = CRunner.WithAlpha(ralpha);
            runnerEye.color = CEye.WithAlpha(ralpha);
            runnerEye.rectTransform.anchoredPosition = new Vector2(22, -6);

            for (int i = parts.Count - 1; i >= 0; i--)
            {
                var p = parts[i];
                p.X += p.Vx; p.Y += p.Vy; p.Vy += 0.25f; p.Life -= 0.02f;
                if (p.Life <= 0) { Destroy(p.Rt.gameObject); parts.RemoveAt(i); continue; }
                p.Rt.anchoredPosition = new Vector2(p.X - 3, -(p.Y - 3));
                p.Img.color = p.Img.color.WithAlpha(p.Life);
            }

            // The cards ride just above the runner's head (the chapters' tile size leaves no room above a jump, so a jump
            // passes in front of them, and they fade while it does).
            float s = S, bw = bubble.sizeDelta.x * headScale, bh = bubble.sizeDelta.y * headScale;
            float left = Mathf.Min(Mathf.Max(rx * s, bw / 2 + 4), StageW - bw / 2 - 4);
            float bottom = Mathf.Max(bh + 6, (GY - 34) * s - 12 - 16 * headScale);
            bubble.anchoredPosition = new Vector2(left + shakeX, -bottom);
            bool airborne = (GY + ry - 34) * s < bottom + 16 * headScale;
            float target = rfall > 0 ? Mathf.Max(0.3f, ralpha) : airborne ? 0.25f : 1f;
            bubbleGroup.alpha = Mathf.MoveTowards(bubbleGroup.alpha, target, Time.deltaTime * 5f);

            // Pulse: a gold glow that grows and fades (1.1 s), on blinking card parts, a pulsing option and the Next button.
            float k2 = 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f / 1.1f);
            foreach (var (rt, frame) in pulsing)
            {
                if (!frame) continue;
                frame.color = CGold.WithAlpha(0.6f * k2 + 0.15f);
                float g = 6f * k2;
                frame.rectTransform.offsetMin = new Vector2(-g, -g);
                frame.rectTransform.offsetMax = new Vector2(g, g);
            }
            if (nextReady) nextBtn.localScale = Vector3.one * (1f + 0.04f * k2);
            if (nudge.gameObject.activeSelf)
                nudge.anchoredPosition = new Vector2(nudgeX, -6 + 5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f) * 0.5f - 2.5f);

        }

        void LateUpdate()
        {
            loadoutTitle.gameObject.SetActive(!St.Watch);

            // Lay out after the Updates, when the canvas has its size for this frame. On the first frames after Play the
            // canvas is still settling, so the page stays hidden until its size holds for two frames in a row: one or
            // two blank frames instead of a page drawn at the wrong size that then jumps.
            Layout();
            var size = ((RectTransform)transform).rect.size;
            if (appGroup.alpha < 1f && size.x > 0f && size.y > 0f && size == lastRootSize) appGroup.alpha = 1f;
            lastRootSize = size;
        }

        Vector2 lastRootSize;

        /// <summary>Hides the page until LateUpdate has laid it out on a settled canvas (see LateUpdate).</summary>
        void HideUntilFitted() => appGroup.alpha = 0f;
    }
}
