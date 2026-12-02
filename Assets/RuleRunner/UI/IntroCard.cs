using System;
using RuleRunner.Core;
using UnityEngine;
using UnityEngine.UI;

namespace RuleRunner.UI
{
    /// <summary>
    /// The popup a chapter level opens with when it brings something new (the "?" button reopens it). It looks like the
    /// tutorial's popups (TutorialScreen.BuildIntro): a "NEW: ..." title, the new thing in DiagramArea (drawn by the
    /// Cards module: the new card and a looping demo of what it does), one short line and a small Got it.
    /// </summary>
    public class IntroCard : MonoBehaviour
    {
        public event Action Closed;

        // The tutorial popup's sizes, in canvas units. A new card is drawn as a loadout card 110 x 160, as in the tutorial
        // popups, so the diagram is taller then; a new tile gets only the demo.
        const float BoxW = 440f, Pad = 20f, TitleTop = 18f, DiagramTop = 50f, DiagramH = 100f, CardDiagramH = 160f, LineGap = 14f;
        const float OkW = 72f, OkH = 31f, OkGap = 12f, Bottom = 16f;

        Text title, line, ribbonText;
        RectTransform box, lineRect, ribbon;

        /// <summary>400 wide under the title (100 high, or 160 with a card), for the new card and its demo.</summary>
        public RectTransform DiagramArea { get; private set; }

        public static IntroCard Create(Transform canvas)
        {
            var root = UIKit.Fill(canvas, "IntroCard");
            root.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
            var card = root.gameObject.AddComponent<IntroCard>();

            var box = UIKit.Box(root, "Box", Theme.Surface, 16f, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            card.box = box.rectTransform;
            card.box.sizeDelta = new Vector2(BoxW, 280f);
            var b = box.transform;

            card.title = UIKit.Label(UIKit.TopStrip(b, "Title", TitleTop, 20f, Pad, Pad), "Text", "", 16,
                TextAnchor.MiddleLeft, Theme.Gold, FontStyle.Bold);
            card.DiagramArea = UIKit.TopStrip(b, "Diagram", DiagramTop, DiagramH, Pad, Pad);
            card.lineRect = UIKit.TopStrip(b, "Line", DiagramTop + DiagramH + LineGap, 20f, Pad, Pad);
            card.line = UIKit.Label(card.lineRect, "Text", "", 13, TextAnchor.UpperCenter, Theme.Dim);
            card.line.horizontalOverflow = HorizontalWrapMode.Wrap;

            // A gold pill on the top edge, only when the tutorial has just handed over to chapter 1.
            var ribbon = UIKit.Box(b, "Ribbon", Theme.Gold, 16f, new Vector2(0.5f, 1), new Vector2(0.5f, 1));
            card.ribbon = ribbon.rectTransform;
            card.ribbon.sizeDelta = new Vector2(340, 32);
            // Mostly above the box (8 of its 32 units inside), so it clears the title under it.
            card.ribbon.anchoredPosition = new Vector2(0, 8);
            UIKit.DropShadow(ribbon, 4f, 0.5f);
            card.ribbonText = UIKit.Label(card.ribbon, "Text", "", 15, TextAnchor.MiddleCenter, Theme.Background, FontStyle.Bold);
            card.ribbon.gameObject.SetActive(false);

            var ok = UIKit.Button(b, "GotIt", "Got it", 13, Theme.Raised, card.Close, 8f);
            var okRt = (RectTransform)ok.transform;
            okRt.anchorMin = okRt.anchorMax = okRt.pivot = new Vector2(0.5f, 0);
            okRt.sizeDelta = new Vector2(OkW, OkH);
            okRt.anchoredPosition = new Vector2(0, Bottom);

            root.gameObject.SetActive(false);
            return card;
        }

        /// <param name="ribbonLine">A gold pill on the card's top edge (e.g. "TUTORIAL COMPLETE"); null hides it.</param>
        public void Show(LevelDef level, string ribbonLine = null)
        {
            ribbon.gameObject.SetActive(!string.IsNullOrEmpty(ribbonLine));
            ribbonText.text = ribbonLine ?? "";
            var item = level.Guide.NewItems.Count > 0 ? level.Guide.NewItems[0] : null;
            title.text = item != null ? item.Title : level.Title;
            line.text = item != null ? item.Line : "";

            // The box grows with the line, as the tutorial popup does: title, diagram, line, Got it.
            bool card = item != null && item.ShowCard && item.Rules.Count > 0;
            float dh = card ? CardDiagramH : DiagramH;
            DiagramArea.offsetMin = new Vector2(DiagramArea.offsetMin.x, -(DiagramTop + dh));
            DiagramArea.offsetMax = new Vector2(DiagramArea.offsetMax.x, -DiagramTop);
            float lh = string.IsNullOrEmpty(line.text) ? 0f : Mathf.Ceil(line.preferredHeight);
            float lineTop = DiagramTop + dh + LineGap;
            lineRect.offsetMin = new Vector2(lineRect.offsetMin.x, -(lineTop + lh));
            lineRect.offsetMax = new Vector2(lineRect.offsetMax.x, -lineTop);
            box.sizeDelta = new Vector2(BoxW, lineTop + lh + (lh > 0 ? OkGap : 0f) + OkH + Bottom);

            UIKit.DestroyChildren(DiagramArea);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }

        public bool IsOpen => gameObject.activeSelf;

        void Close()
        {
            gameObject.SetActive(false);
            Closed?.Invoke();
        }
    }
}
