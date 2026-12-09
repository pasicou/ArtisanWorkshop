using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArtisanWorkshop
{
    internal sealed class PackagingNoticeLayout : MonoBehaviour
    {
        private const float PreferredWidth = 600f;
        private const float ScreenMargin = 16f;
        private TextMeshProUGUI text;
        private TMP_FontAsset measuredFont;
        private string announcement;
        private RectTransform panel, canvas, body, buttons;
        private ScrollRect scroll;
        private Vector2 panelSize, bodySize, bodyPosition, buttonSize, buttonPosition, canvasSize;
        private int bodyIndex;
        private bool autoSizing, wordWrapping;
        private TextOverflowModes overflow;
        private float bodyLeft, bodyRight, bodyTop, buttonLeft, buttonRight, buttonBottom, gap;

        internal bool IsShowing => text != null && text.text == announcement;

        internal static void Apply(GenericConfirmationUIManager dialog)
        {
            var panel = dialog.panel.transform as RectTransform;
            var body = dialog.bodyTMP.rectTransform;
            var buttons = dialog.confirmButton != null ? dialog.confirmButton.transform.parent as RectTransform : null;
            if (panel == null || !(panel.parent is RectTransform canvas) ||
                body.parent != panel || buttons == null || buttons.parent != panel ||
                dialog.cancelButton.transform.parent != buttons) return;

            Canvas.ForceUpdateCanvases();
            var layout = panel.GetComponent<PackagingNoticeLayout>() ?? panel.gameObject.AddComponent<PackagingNoticeLayout>();
            layout.Begin(dialog.bodyTMP, panel, canvas, buttons);
        }

        private void Begin(TextMeshProUGUI source, RectTransform frame, RectTransform layer, RectTransform buttonRow)
        {
            text = source;
            announcement = source.text;
            panel = frame;
            canvas = layer;
            body = source.rectTransform;
            buttons = buttonRow;
            panelSize = panel.sizeDelta;
            bodySize = body.sizeDelta;
            bodyPosition = body.anchoredPosition;
            buttonSize = buttons.sizeDelta;
            buttonPosition = buttons.anchoredPosition;
            bodyIndex = body.GetSiblingIndex();

            Rect frameRect = panel.rect;
            bodyLeft = body.localPosition.x + body.rect.xMin - frameRect.xMin;
            bodyRight = frameRect.xMax - (body.localPosition.x + body.rect.xMax);
            bodyTop = frameRect.yMax - (body.localPosition.y + body.rect.yMax);
            buttonLeft = buttons.localPosition.x + buttons.rect.xMin - frameRect.xMin;
            buttonRight = frameRect.xMax - (buttons.localPosition.x + buttons.rect.xMax);
            buttonBottom = buttons.localPosition.y + buttons.rect.yMin - frameRect.yMin;
            gap = body.localPosition.y + body.rect.yMin - (buttons.localPosition.y + buttons.rect.yMax);

            autoSizing = text.enableAutoSizing;
            wordWrapping = text.enableWordWrapping;
            overflow = text.overflowMode;
            text.enableAutoSizing = false;
            text.enableWordWrapping = true;
            text.overflowMode = TextOverflowModes.Overflow;
            Resize();
        }

        private void LateUpdate()
        {
            if (text == null) return;
            if (!IsShowing)
            {
                Restore();
                return;
            }

            if (canvas.rect.size != canvasSize || text.font != measuredFont)
                Resize();
        }

        private void Resize()
        {
            canvasSize = canvas.rect.size;
            measuredFont = text.font;
            if (canvasSize.x <= 0f || canvasSize.y <= 0f) return;

            float width = Mathf.Max(1f, Mathf.Min(PreferredWidth, canvasSize.x - 2f * ScreenMargin));
            float textWidth = Mathf.Max(1f, width - bodyLeft - bodyRight);
            float textHeight = Mathf.Ceil(text.GetPreferredValues(announcement, textWidth, Mathf.Infinity).y) + 2f;
            // Keep the original button row and its clearances outside the scrollable text.
            float rowHeight = buttons.rect.height;
            float fixedHeight = bodyTop + gap + rowHeight + buttonBottom;
            float availableHeight = Mathf.Max(1f, canvasSize.y - 2f * ScreenMargin - fixedHeight);
            float viewportHeight = Mathf.Min(textHeight, availableHeight);

            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, fixedHeight + viewportHeight);
            Place(buttons, panel, buttonLeft, bodyTop + viewportHeight + gap, width - buttonLeft - buttonRight, rowHeight);

            if (textHeight > viewportHeight)
            {
                if (scroll == null) CreateScroll();
                var viewport = scroll.viewport;
                scroll.gameObject.SetActive(true);
                Place(viewport, panel, bodyLeft, bodyTop, textWidth, viewportHeight);
                body.SetParent(viewport, false);
                Place(body, viewport, 0f, 0f, textWidth, textHeight);
                scroll.StopMovement();
            }
            else
            {
                RestoreBodyParent();
                Place(body, panel, bodyLeft, bodyTop, textWidth, textHeight);
            }
        }

        private static void Place(RectTransform child, RectTransform parent, float left, float top, float width, float height)
        {
            child.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            child.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            Vector3 position = child.localPosition;
            position.x = parent.rect.xMin + left - child.rect.xMin;
            position.y = parent.rect.yMax - top - child.rect.yMax;
            child.localPosition = position;
        }

        private void CreateScroll()
        {
            var region = new GameObject("Packaging notice scroll", typeof(RectTransform));
            var viewport = (RectTransform)region.transform;
            viewport.SetParent(panel, false);
            viewport.SetSiblingIndex(bodyIndex);
            region.AddComponent<Image>().color = Color.clear;
            region.AddComponent<RectMask2D>();
            scroll = region.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = body;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
        }

        private void RestoreBodyParent()
        {
            if (scroll == null) return;
            body.SetParent(panel, false);
            body.SetSiblingIndex(bodyIndex);
            scroll.gameObject.SetActive(false);
        }

        private void OnDisable() => Restore();

        private void Restore()
        {
            if (text == null) return;
            RestoreBodyParent();
            if (scroll != null)
            {
                Destroy(scroll.gameObject);
                scroll = null;
            }
            panel.sizeDelta = panelSize;
            body.sizeDelta = bodySize;
            body.anchoredPosition = bodyPosition;
            buttons.sizeDelta = buttonSize;
            buttons.anchoredPosition = buttonPosition;
            text.enableAutoSizing = autoSizing;
            text.enableWordWrapping = wordWrapping;
            text.overflowMode = overflow;
            text = null;
        }
    }
}
