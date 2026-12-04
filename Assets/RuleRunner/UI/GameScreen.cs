using System;
using System.Collections.Generic;
using RuleRunner.Core;
using RuleRunner.View;
using UnityEngine;
using UnityEngine.UI;

namespace RuleRunner.UI
{
    /// <summary>
    /// Edit-and-run screen (1280x720 reference).
    ///   top:     header (back, level chip, title, hint)
    ///   middle:  the map, drawn by the camera, with a tile legend underneath
    ///   bottom:  LoadoutArea on the left (filled by the Cards module), run controls and log on the right
    /// The App layer drives the run.
    /// </summary>
    public class GameScreen : MonoBehaviour
    {
        public event Action Back, Run, Reset, IntroRequested, HintRequested;
        public event Action<float> SpeedChanged;

        const float HeaderPx = 64f;
        const float BottomPx = 300f;
        /// <summary>AND levels: an AND card shows two full-size conditions, so the bottom area grows and the map gets shorter.</summary>
        const float TallBottomPx = 396f;
        public const float HeaderFraction = HeaderPx / 720f;
        public static float BottomFraction(bool tall) => (tall ? TallBottomPx : BottomPx) / 720f;
        const int MaxLogLines = 250;
        /// <summary>Height of the box with RUN, Reset and the speed buttons.</summary>
        const float ControlsHeight = 112f;

        public LevelDef Level { get; private set; }
        public RectTransform CanvasRect { get; private set; }
        /// <summary>Empty area at the bottom-left where the loadout tray (Cards module) is built.</summary>
        public RectTransform LoadoutArea { get; private set; }
        public float Speed => speed;
        public RectTransform RunButtonRect => (RectTransform)runButton.transform;

        Text levelChipText, titleText, hintText, floatText, bannerText;
        RectTransform logContent, floatBubble, banner;
        RectTransform legendRect, controlsRect, logRect, controlRow;
        Button hintButton, helpButton;
        RectTransform nudge, nudgeArrow;
        Text nudgeText;
        RectTransform nudgeTarget;
        float nudgeTime;
        ScrollRect logScroll;
        Button runButton, resetButton;
        readonly List<Button> speedButtons = new List<Button>();
        readonly Queue<GameObject> logLines = new Queue<GameObject>();
        float speed = 1f;
        float floatTimer;
        float bottomPx = BottomPx;

        public static GameScreen Create(RectTransform canvas)
        {
            var root = UIKit.Fill(canvas, "GameScreen");
            var screen = root.gameObject.AddComponent<GameScreen>();
            screen.CanvasRect = canvas;
            screen.BuildHeader(root);
            screen.BuildLegend(root);
            screen.LoadoutArea = UIKit.Rect(root, "LoadoutArea", new Vector2(0, 0), new Vector2(1, 0),
                new Vector2(12, 12), new Vector2(-376, BottomPx - 8));
            screen.BuildControls(root);
            screen.BuildFloatingBubble(root);
            screen.BuildBanner(root);
            screen.BuildNudge(root);
            return screen;
        }

        // ---------- Layout ----------

        void BuildHeader(Transform root)
        {
            var header = UIKit.Panel(root, "Header", Theme.Surface, new Vector2(0, 1), Vector2.one, new Vector2(0, -HeaderPx), Vector2.zero);
            UIKit.Panel(header.transform, "Edge", Theme.Line, Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 1));

            var back = UIKit.Button(header.transform, "Back", "<  Levels", 17, Theme.Raised, () => Back?.Invoke(), 10f);
            Place(back.transform, new Vector2(0, 0.5f), new Vector2(14, 0), new Vector2(112, 40), new Vector2(0, 0.5f));

            var chip = UIKit.Box(header.transform, "LevelChip", Theme.Gold, 12f, new Vector2(0, 0.5f), new Vector2(0, 0.5f));
            Place(chip.transform, new Vector2(0, 0.5f), new Vector2(142, 0), new Vector2(64, 40), new Vector2(0, 0.5f));
            levelChipText = UIKit.Label(chip.transform, "Text", "1-1", 20, TextAnchor.MiddleCenter, Theme.Background, FontStyle.Bold);

            titleText = UIKit.Label(UIKit.Rect(header.transform, "Title", new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(222, -2), new Vector2(-200, -6)),
                "Text", "", 24, TextAnchor.LowerLeft, Theme.Text, FontStyle.Bold);
            hintText = UIKit.Label(UIKit.Rect(header.transform, "Hint", new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(222, 2), new Vector2(-200, 0)),
                "Text", "", 15, TextAnchor.UpperLeft, Theme.Dim, FontStyle.Italic);

            // "?" reopens the level's intro card; Hint unlocks one-line hints after a few failed runs.
            var help = UIKit.Button(header.transform, "Help", "?", 20, Theme.Raised, () => IntroRequested?.Invoke(), 20f);
            helpButton = help;
            Place(help.transform, new Vector2(1, 0.5f), new Vector2(-14, 0), new Vector2(40, 40), new Vector2(1, 0.5f));
            hintButton = UIKit.Button(header.transform, "HintButton", "Hint", 16, Theme.Gold, () => HintRequested?.Invoke(), 10f);
            Place(hintButton.transform, new Vector2(1, 0.5f), new Vector2(-62, 0), new Vector2(HintButtonWidth, 40), new Vector2(1, 0.5f));
            UIKit.ButtonText(hintButton).color = Theme.Background;
            hintButton.gameObject.SetActive(false);
        }

        void BuildLegend(Transform root)
        {
            var legend = UIKit.Rect(root, "Legend", new Vector2(0, 0), new Vector2(1, 0), new Vector2(16, BottomPx + 2), new Vector2(-16, BottomPx + 28));
            legendRect = legend;
            UIKit.HRow(legend, 6, null, false, TextAnchor.MiddleCenter);
            // Each entry lists the tiles that bring it onto a level; an entry without tiles is on every level.
            var items = new (string name, Color color, string tiles)[]
            {
                ("Ground", Palette.Ground, ""),
                ("Cracked ground", Palette.Crumble, Vocabulary.Crumble.ToString()),
                // A cracked tile leaves a pit behind, so the pit entry shows on those levels too.
                ("Pit", Palette.PitHole, Vocabulary.Pit.ToString() + Vocabulary.Crumble),
                ("Spike", Palette.Spike, Vocabulary.Spike.ToString()),
                ("Low wall (jump over)", Palette.LowWall, Vocabulary.LowWall.ToString()),
                ("High wall / edge (can't jump)", Palette.HighWall, ""),
                ("Energy orb +2", Palette.Orb, Vocabulary.Orb.ToString()),
                ("Finish", Palette.Finish, ""),
            };
            foreach (var (name, color, tiles) in items)
            {
                var swatch = UIKit.Rect(legend, "Swatch", Vector2.zero, Vector2.one);
                UIKit.Round(swatch.gameObject.AddComponent<Image>(), 3f).color = color;
                UIKit.Layout(swatch, 12, 12);
                if (color == Palette.PitHole)
                {
                    // The pit is as dark as the screen: its swatch gets a thin outline so it can be seen in the legend.
                    var rim = UIKit.RoundOutline(UIKit.Panel(swatch, "Rim", Palette.PitRim, Vector2.zero, Vector2.one), 3f, 1.5f);
                    rim.raycastTarget = false;
                }
                var label = UIKit.Label(legend, "Label", name, 14, TextAnchor.MiddleLeft, Theme.Dim);
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                UIKit.Layout(label, label.preferredWidth + 14, 20);
                legendEntries.Add((tiles, swatch.gameObject, label.gameObject));
            }

            // Not a tile: the frame the map draws while a card with Ground 2 ahead is equipped (SetSightLegend).
            var frame = UIKit.Rect(legend, "SightSwatch", Vector2.zero, Vector2.one);
            UIKit.RoundOutline(frame.gameObject.AddComponent<Image>(), 3f, 2f).color = Palette.Sight;
            UIKit.Layout(frame, 12, 12);
            var frameLabel = UIKit.Label(legend, "SightLabel", "Ground 2 ahead looks here", 14, TextAnchor.MiddleLeft, Theme.Dim);
            frameLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.Layout(frameLabel, frameLabel.preferredWidth + 14, 20);
            sightLegend = new[] { frame.gameObject, frameLabel.gameObject };
            SetSightLegend(false);
        }

        GameObject[] sightLegend;

        /// <summary>Shows or hides the legend entry for the frame on the tile Ground 2 ahead looks at.</summary>
        public void SetSightLegend(bool shown)
        {
            foreach (var go in sightLegend) go.SetActive(shown);
        }

        /// <summary>Legend entries with the tiles that bring each one onto a level ("" = always shown).</summary>
        readonly List<(string tiles, GameObject swatch, GameObject label)> legendEntries = new List<(string, GameObject, GameObject)>();

        /// <summary>An entry without tiles is on every level; the others only where one of their tiles is on the map.</summary>
        static bool LegendShows(string tiles, LevelDef level) => tiles.Length == 0 || level.HasAnyTile(tiles);

        void BuildControls(Transform root)
        {
            var controls = UIKit.Box(root, "Controls", Theme.Surface, 16f, new Vector2(1, 0), new Vector2(1, 0),
                new Vector2(-364, BottomPx - 8 - ControlsHeight), new Vector2(-12, BottomPx - 8));
            controlsRect = controls.rectTransform;
            UIKit.DropShadow(controls, 4f, 0.35f);

            runButton = UIKit.Button(controls.transform, "Run", "RUN", 24, Theme.Accent, () => Run?.Invoke(), 12f);
            var runRt = (RectTransform)runButton.transform;
            runRt.anchorMin = new Vector2(0, 1);
            runRt.anchorMax = new Vector2(1, 1);
            runRt.offsetMin = new Vector2(12, -64);
            runRt.offsetMax = new Vector2(-12, -12);
            UIKit.DropShadow((Image)runButton.targetGraphic, 3f, 0.4f);

            var row = UIKit.Rect(controls.transform, "Row", new Vector2(0, 0), new Vector2(1, 0), new Vector2(12, 10), new Vector2(-12, 44));
            controlRow = row;
            UIKit.HRow(row, 6, null, true, TextAnchor.MiddleLeft);
            resetButton = UIKit.Button(row, "Reset", "Reset", 16, Theme.Raised, () => Reset?.Invoke(), 9f);
            UIKit.Layout(resetButton, -1, 34, 1.4f);
            var gap = UIKit.Rect(row, "Gap", Vector2.zero, Vector2.one);
            UIKit.Layout(gap, 8, 34);
            foreach (var s in new[] { 1f, 2f, 4f })
            {
                float value = s;
                var b = UIKit.Button(row, "Speed" + s, s + "x", 15, Theme.Raised, () => SetSpeed(value), 9f);
                UIKit.Layout(b, -1, 34, 1f);
                speedButtons.Add(b);
            }
            SetSpeed(1f);

            var log = UIKit.Box(root, "Log", Theme.Surface, 16f, new Vector2(1, 0), new Vector2(1, 0),
                new Vector2(-364, 12), new Vector2(-12, BottomPx - 8 - ControlsHeight - 10));
            logRect = log.rectTransform;
            UIKit.DropShadow(log, 4f, 0.35f);
            UIKit.Label(UIKit.TopStrip(log.transform, "Title", 8f, 20f, 14f, 14f), "Text", "RUN LOG", 13, TextAnchor.MiddleLeft, Theme.Dim, FontStyle.Bold);
            var logArea = UIKit.Rect(log.transform, "Area", Vector2.zero, Vector2.one, new Vector2(8, 8), new Vector2(-8, -30));
            logContent = UIKit.ScrollView(logArea, "Scroll", out logScroll);
            UIKit.VColumn(logContent, 3, new RectOffset(6, 6, 2, 4));
        }

        void BuildFloatingBubble(Transform root)
        {
            var bubble = UIKit.Box(root, "FloatingBubble", Theme.Background.WithAlpha(0.92f), 12f, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            floatBubble = bubble.rectTransform;
            floatBubble.sizeDelta = new Vector2(170, 32);
            bubble.raycastTarget = false;
            bubble.gameObject.AddComponent<Outline>().effectColor = Theme.Gold.WithAlpha(0.8f);
            floatText = UIKit.Label(floatBubble, "Text", "", 16, TextAnchor.MiddleCenter, Theme.Gold, FontStyle.Bold);
            floatText.horizontalOverflow = HorizontalWrapMode.Overflow;
            floatBubble.gameObject.SetActive(false);
        }

        static void Place(Transform t, Vector2 anchor, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            var rt = (RectTransform)t;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
        }

        // ---------- Level setup ----------

        public void Setup(LevelDef level)
        {
            Level = level;
            SetTall(level.AllowAnd);
            levelChipText.text = level.Id;
            titleText.text = level.Title;
            hintText.text = level.Hint;
            // Tutorial levels use the same screen as the chapters; "?" only when there is an intro card to reopen.
            hintText.gameObject.SetActive(true);
            helpButton.gameObject.SetActive(level.HasIntro);
            // The tutorial shows only the map, the cards and RUN: no tile legend, run log, speed or Reset.
            legendRect.gameObject.SetActive(!level.Tutorial);
            // The legend only lists what is on this level, so it never names a tile the player cannot see.
            foreach (var (tiles, swatch, label) in legendEntries)
            {
                bool show = LegendShows(tiles, level);
                swatch.SetActive(show);
                label.SetActive(show);
            }
            logRect.gameObject.SetActive(!level.Tutorial);
            controlRow.gameObject.SetActive(!level.Tutorial);
            var runRt = (RectTransform)runButton.transform;
            runRt.offsetMin = new Vector2(12, level.Tutorial ? -100 : -64);
            SetLoadoutVisible(true);
            SetRunning(false);
            ClearLog();
            Log("Equip cards, then press RUN.", Theme.Dim);
            HideFloat();
        }

        /// <summary>Moves the legend, loadout, controls and log up for AND levels, or back to the usual height.</summary>
        void SetTall(bool tall)
        {
            float bottom = tall ? TallBottomPx : BottomPx;
            bottomPx = bottom;
            legendRect.offsetMin = new Vector2(16, bottom + 2);
            legendRect.offsetMax = new Vector2(-16, bottom + 28);
            LoadoutArea.offsetMax = new Vector2(-376, bottom - 8);
            controlsRect.offsetMin = new Vector2(-364, bottom - 8 - ControlsHeight);
            controlsRect.offsetMax = new Vector2(-12, bottom - 8);
            logRect.offsetMax = new Vector2(-12, bottom - 8 - ControlsHeight - 10);
        }

        /// <summary>
        /// While the failed-run card (ResultPopup) sits on the run controls, the run log starts under it, so the
        /// card does not cut through the log's title and first lines.
        /// </summary>
        public void SetFailedCard(bool shown)
        {
            float top = bottomPx - 8 - (shown ? ResultPopup.FailedHeight : ControlsHeight) - 10;
            logRect.offsetMax = new Vector2(-12, top);
            if (shown) ScrollLogToEnd();
        }

        void ScrollLogToEnd()
        {
            Canvas.ForceUpdateCanvases();
            logScroll.verticalNormalizedPosition = 0f;
        }

        /// <summary>The card tray area (hidden at the start of the first tutorial level).</summary>
        public void SetLoadoutVisible(bool visible) => LoadoutArea.gameObject.SetActive(visible);

        /// <summary>RUN is disabled while a run is playing.</summary>
        public void SetRunning(bool running) => runButton.interactable = !running;

        void SetSpeed(float value)
        {
            speed = value;
            float[] values = { 1f, 2f, 4f };
            for (int i = 0; i < speedButtons.Count; i++)
                ((Image)speedButtons[i].targetGraphic).color = Mathf.Approximately(values[i], value) ? Theme.Qi.WithAlpha(0.85f) : Theme.Raised;
            SpeedChanged?.Invoke(speed);
        }

        // ---------- Run feedback ----------

        public void Log(string line, Color? color = null)
        {
            var text = UIKit.Label(logContent, "Line", line, 14, TextAnchor.UpperLeft, color ?? Theme.Text);
            var fitter = text.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            logLines.Enqueue(text.gameObject);
            while (logLines.Count > MaxLogLines) Destroy(logLines.Dequeue());
            ScrollLogToEnd();
        }

        public void ClearLog()
        {
            while (logLines.Count > 0) Destroy(logLines.Dequeue());
        }

        /// <summary>Shows a short bubble (e.g. "Rule 2: Jump -1") above the runner for a moment.</summary>
        public void ShowFloat(Vector2 canvasPos, string text, float seconds)
        {
            floatBubble.anchoredPosition = canvasPos + new Vector2(0f, 18f);
            floatText.text = text;
            floatBubble.sizeDelta = new Vector2(floatText.preferredWidth + 28f, 32f);
            floatBubble.gameObject.SetActive(true);
            floatTimer = seconds;
        }

        // ---------- Guide banner and hint button ----------

        void BuildBanner(Transform root)
        {
            var box = UIKit.Box(root, "GuideBanner", Theme.Background.WithAlpha(0.88f), 12f, new Vector2(0.5f, 1), new Vector2(0.5f, 1));
            banner = box.rectTransform;
            banner.pivot = new Vector2(0.5f, 1f);
            banner.anchoredPosition = new Vector2(0, -HeaderPx - 10);
            box.raycastTarget = false;
            box.gameObject.AddComponent<Outline>().effectColor = Theme.Gold.WithAlpha(0.5f);
            bannerText = UIKit.Label(banner, "Text", "", 18, TextAnchor.MiddleCenter, Theme.Gold, FontStyle.Italic);
            bannerText.horizontalOverflow = HorizontalWrapMode.Overflow;
            banner.gameObject.SetActive(false);
        }

        /// <summary>A one-line message across the top of the map (hints and reminders).</summary>
        public void ShowBanner(string text)
        {
            bannerText.text = text;
            banner.sizeDelta = new Vector2(Mathf.Min(bannerText.preferredWidth + 40f, 1180f), 38f);
            banner.gameObject.SetActive(true);
        }

        public void HideBanner() => banner.gameObject.SetActive(false);

        // ---------- Nudge: a bouncing arrow under Hint or ? after repeated failures ----------

        void BuildNudge(Transform root)
        {
            nudge = UIKit.Rect(root, "Nudge", new Vector2(1, 1), new Vector2(1, 1));
            nudge.pivot = new Vector2(1, 1);
            nudge.sizeDelta = new Vector2(220, 64);
            nudgeArrow = UIKit.Shape(nudge, "Arrow", UISprites.Triangle, Theme.Gold, Vector2.zero, new Vector2(22, 18)).rectTransform;
            nudgeArrow.anchorMin = nudgeArrow.anchorMax = new Vector2(1, 1);
            nudgeArrow.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
            var bubble = UIKit.Box(nudge, "Bubble", Theme.Gold, 10f, new Vector2(1, 1), new Vector2(1, 1));
            bubble.raycastTarget = false;
            var brt = bubble.rectTransform;
            brt.pivot = new Vector2(1, 1);
            brt.sizeDelta = new Vector2(170, 30);
            brt.anchoredPosition = new Vector2(0, -24);
            nudgeText = UIKit.Label(brt, "Text", "", 15, TextAnchor.MiddleCenter, Theme.Background, FontStyle.Bold);
            nudge.gameObject.SetActive(false);
        }

        /// <summary>Points a bouncing arrow at the Hint button (or at ? when there is no hint left).</summary>
        public void ShowNudge(bool toHint)
        {
            nudgeTarget = (RectTransform)(toHint ? hintButton.transform : helpButton.transform);
            nudgeText.text = toHint ? "Stuck? Try a hint" : "Stuck? Re-read the level";
            var bubble = (RectTransform)nudgeText.transform.parent;
            bubble.sizeDelta = new Vector2(nudgeText.preferredWidth + 26f, 30f);
            nudge.gameObject.SetActive(true);
            nudge.SetAsLastSibling();
            nudgeTime = 0f;
            PositionNudge(0f);
        }

        public void HideNudge() => nudge.gameObject.SetActive(false);

        void PositionNudge(float bob)
        {
            // Target buttons are right-anchored in the header: place the arrow under the button's center.
            var t = nudgeTarget;
            float right = -t.anchoredPosition.x;            // distance of the button's right edge from the screen edge
            float center = right + t.sizeDelta.x / 2f;
            nudge.anchoredPosition = new Vector2(-Mathf.Max(12f, center - 80f), -HeaderPx - 2f + bob);
            float arrowFromRight = center - Mathf.Max(12f, center - 80f);
            nudgeArrow.anchoredPosition = new Vector2(-arrowFromRight, -9f);
        }

        /// <summary>Shows the Hint button with "Hint 2/3" style label ("Apply solution" for the last), or hides it.</summary>
        public void SetHintButton(bool visible, int next, int total)
        {
            hintButton.gameObject.SetActive(visible);
            UIKit.ButtonText(hintButton).text = GuideText.HintLabel(next, total);
        }

        /// <summary>Wide enough for "Apply solution" at the button's 16 px.</summary>
        public const float HintButtonWidth = 136f;

        public void HideFloat()
        {
            floatBubble.gameObject.SetActive(false);
            floatTimer = 0f;
        }

        void Update()
        {
            if (nudge != null && nudge.gameObject.activeSelf)
            {
                nudgeTime += Time.deltaTime;
                PositionNudge(-Mathf.Abs(Mathf.Sin(nudgeTime * 5f)) * 8f);
            }
            if (floatTimer > 0f)
            {
                floatTimer -= Time.deltaTime;
                if (floatTimer <= 0f) HideFloat();
            }
        }

        public void Show() => gameObject.SetActive(true);
        public void Hide() => gameObject.SetActive(false);
    }
}
