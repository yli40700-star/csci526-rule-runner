using RuleRunner.Core;
using RuleRunner.UI;
using UnityEngine;
using UnityEngine.UI;

namespace RuleRunner.Cards
{
    /// <summary>
    /// Fills the intro card's diagram area the way the tutorial's popups are laid out (TutorialScreen.ShowIntro): the new
    /// card as it looks in the loadout, shrunk to 110 wide, the tutorial's arrow, and a looping demo of what the card does.
    /// A new tile gets the demo alone, centered.
    /// </summary>
    public static class IntroItems
    {
        // The tutorial popup's layout: a 110-wide item, 16 + 40 + 16 around the arrow, then the second item.
        const float CardW = 110f, ArrowGap = 16f, ArrowCol = 40f, ArrowLen = 26f, SoloDemoW = 300f;
        const float CardScale = CardW / 156f;   // 156 = RuleCardView.CardSize.x, as TutorialScreen.IntroCardOf

        /// <param name="showEnergy">False before Energy is taught (the early tutorial levels).</param>
        public static void Build(RectTransform area, LevelGuide guide, bool showEnergy = true)
        {
            UIKit.DestroyChildren(area);
            if (guide.NewItems.Count == 0) return;
            var item = guide.NewItems[0];
            float w = area.rect.width > 0 ? area.rect.width : 400f;

            float demoX = (w - SoloDemoW) / 2f, demoW = SoloDemoW;
            if (item.ShowCard && item.Rules.Count > 0)
            {
                LoadoutCard(area, item.Rules[0]);
                Arrow(area, -w / 2f + CardW + ArrowGap + ArrowCol / 2f);
                demoX = CardW + ArrowGap * 2f + ArrowCol;
                demoW = w - demoX;
            }

            var panel = UIKit.Box(area, "Demo", Theme.Surface2, 12f, new Vector2(0, 0), new Vector2(0, 1),
                new Vector2(demoX, 0), new Vector2(demoX + demoW, 0));
            var board = UIKit.Fill(panel.transform, "Board", 4f);
            board.gameObject.AddComponent<RectMask2D>();
            DemoPlayer.Create(board, item, showEnergy);
        }

        /// <summary>The new card as the player will see it in the loadout (no controls), at the top left.</summary>
        static void LoadoutCard(RectTransform area, Rule rule)
        {
            var size = RuleCardView.SizeFor(false, rule.And);
            var holder = UIKit.Rect(area, "Card", new Vector2(0, 1), new Vector2(0, 1));
            holder.pivot = new Vector2(0, 1);
            holder.sizeDelta = size;
            holder.anchoredPosition = Vector2.zero;
            holder.localScale = Vector3.one * CardScale;
            var card = RuleCardView.Create(holder);
            // The NOT switch only on a NOT card, where it is on.
            card.Bind(0, rule, true, true, false, rule.Negate, rule.And);
            card.SetPlain(true, false);
        }

        /// <summary>The tutorial popup's arrow (TutorialScreen.Arrow): a short bar and a head, pointing right.</summary>
        static void Arrow(RectTransform area, float x)
        {
            var holder = UIKit.Centered(area, "Arrow", new Vector2(x, 0f), new Vector2(ArrowLen, ArrowLen));
            UIKit.Shape(holder, "Bar", null, Theme.Dim, new Vector2(-ArrowLen * 0.12f, 0f), new Vector2(ArrowLen * 0.62f, ArrowLen * 0.16f));
            var head = UIKit.Shape(holder, "Head", UISprites.Triangle, Theme.Dim, new Vector2(ArrowLen * 0.27f, 0f),
                new Vector2(ArrowLen * 0.5f, ArrowLen * 0.42f));
            head.rectTransform.localRotation = Quaternion.Euler(0, 0, -90f);
        }
    }
}
