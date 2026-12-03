using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CrewExpendable
{
    /// <summary>A sheet of paper on the screen. It doesn't take the mouse or stop you moving.</summary>
    internal class Paper
    {
        public static readonly Paper Note = new Paper(new Vector2(0.5f, 0.5f), new Color(0.80f, 0.76f, 0.64f, 0.96f));
        public static readonly Paper Letter = new Paper(new Vector2(0.5f, 0.62f), new Color(0.90f, 0.89f, 0.84f, 0.96f));

        readonly Vector2 place; readonly Color colour;
        GameObject root; RectTransform sheet; TextMeshProUGUI words;
        Paper(Vector2 place, Color colour) { this.place = place; this.colour = colour; }

#if DEBUG // what the self-test reads
        public bool Showing => root != null && root.activeSelf;
        public string Words => words != null ? words.text : "";
#endif
        public void Hide() { if (root != null) root.SetActive(false); }

        public void Show(string text)
        {
            if (root == null) Make();
            words.text = text;
            root.SetActive(true);
            sheet.sizeDelta = new Vector2(560f, Mathf.Min(700f, words.GetPreferredValues(text, 480f, 0f).y + 80f));
        }

        void Make()
        {
            root = new GameObject("CrewExpendable.Paper");
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 20;
            var scale = root.AddComponent<CanvasScaler>();
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scale.referenceResolution = new Vector2(1920f, 1080f); scale.matchWidthOrHeight = 1f;

            var paper = new GameObject("Sheet").AddComponent<Image>();
            paper.color = colour; paper.raycastTarget = false;
            sheet = paper.rectTransform;
            sheet.SetParent(root.transform, false);
            sheet.anchorMin = sheet.anchorMax = place; sheet.pivot = new Vector2(0.5f, 0.5f);

            words = new GameObject("Words").AddComponent<TextMeshProUGUI>();
            words.rectTransform.SetParent(sheet, false);
            words.rectTransform.anchorMin = Vector2.zero; words.rectTransform.anchorMax = Vector2.one;
            words.rectTransform.offsetMin = new Vector2(40f, 40f); words.rectTransform.offsetMax = new Vector2(-40f, -40f);
            var font = HUDManager.Instance?.tipsPanelBody?.font;
            if (font != null) words.font = font;
            words.fontSize = 26f; words.color = new Color(0.12f, 0.10f, 0.09f);
            words.richText = false; // modded item names could have tags in them
            words.raycastTarget = false; words.alignment = TextAlignmentOptions.TopLeft;
        }
    }
}
