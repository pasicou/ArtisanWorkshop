using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;

namespace ArtisanWorkshop
{
    internal sealed class SealedWithdrawalPanel : MonoBehaviour
    {
        private const float FontSize = 12f;
        private static readonly Color32 Label = new Color32(154, 163, 172, 255);
        private static readonly Color32 SelectedLabel = new Color32(240, 230, 212, 255);
        private static readonly Color32 TakeLabel = new Color32(241, 230, 212, 255);
        private static readonly Color32 DisabledLabel = new Color32(126, 120, 114, 255);

        private readonly Vector3[] corners = new Vector3[4];
        private readonly List<RaycastResult> hits = new List<RaycastResult>();
        private readonly List<UnityEngine.Object> generatedSkin = new List<UnityEngine.Object>();
        private readonly List<Button> choices = new List<Button>();
        private RectTransform panel;
        private RectTransform layer;
        private RectTransform optionRow;
        private TMP_FontAsset font;
        private Canvas sourceCanvas;
        private Canvas overlayCanvas;
        private GameItemElement item;
        private GameInventory sourceInventory;
        private PixelWindow sourceWindow;
        private int nativeFocusFrame = -1;
        private Func<bool> refresh;
        private Action close;
        private int openingFrame;
        private Slider slider;
        private TMP_InputField input;
        private Button take;
        private Sprite option;
        private Sprite optionSelected;
        private Sprite inputIdle;
        private Sprite inputFocused;
        private Sprite takeIdle;
        private Sprite takeHover;
        private Sprite takeDisabled;
        private Sprite thumbIdle;
        private Sprite thumbPressed;
        private int[] available;
        private string[] optionLabels;

        internal int Selected { get; private set; } = -1;
        internal int Quantity { get; private set; }

        private static int Em(float multiplier) => Mathf.RoundToInt(FontSize * multiplier);

        internal static SealedWithdrawalPanel Create(RectTransform layer, GameItemElement item,
            Func<bool> refresh, Action confirm, Action confirmAll, Action close)
        {
            var panel = Box("Sealed pack withdrawal", layer, Vector2.up, Vector2.up);
            var view = panel.gameObject.AddComponent<SealedWithdrawalPanel>();
            view.panel = panel;
            view.layer = layer;
            view.item = item;
            view.sourceInventory = item.parentInventory;
            view.sourceWindow = item.handler.FindParentWindow();
            view.sourceCanvas = item.rectTransform.GetComponentInParent<Canvas>();
            view.overlayCanvas = layer.GetComponentInParent<Canvas>();
            var fontLoader = UnityEngine.Object.FindObjectOfType<FontLoader>();
            var locale = LocalizationSettings.SelectedLocale;
            view.font = fontLoader != null && locale != null
                ? fontLoader.GetFontByRole(FontLoader.FontRole.Noto_Sans, locale)
                : TMP_Settings.defaultFontAsset;
            view.refresh = refresh;
            view.close = close;
            view.openingFrame = Time.frameCount;
            view.Build(confirm, confirmAll);
            view.Position();
            return view;
        }

        private void Build(Action confirm, Action confirmAll)
        {
            float left = Em(.80f);
            float top = Em(.65f);
            float optionHeight = Em(2f);
            float spacing = Em(.55f);
            float rowHeight = Em(2.15f);
            float fieldWidth = Em(3.9f);
            float gap = Em(.65f);
            int radius = Em(.45f);

            var skins = ModLoader.Mods.Find(mod => mod.Manifest.ID == ModEntry.Id)?.Textures;
            Sprite Skin(string key, int corner, int fill, int edge) => CreateSkin(skins, key, corner, fill, edge);
            Image(Stretch("Panel background", panel), Skin("panel", Em(.70f), 0x2B2F36, 0x4A5765), false);
            var blocker = TreeNodeRender.InstantiateAsRoot(panel);
            blocker.rectTransform.anchorMin = Vector2.zero;
            blocker.rectTransform.anchorMax = Vector2.one;
            blocker.rectTransform.offsetMin = blocker.rectTransform.offsetMax = Vector2.zero;
            blocker.image.color = Color.clear;
            blocker.image.canvasRenderer.cullTransparentMesh = false;
            blocker.image.raycastTarget = true;
            option = Skin("size", radius, 0x22262C, 0x3E4853);
            optionSelected = Skin("size_selected", radius, 0x3B5A7A, 0x5A7FA3);
            inputIdle = Skin("input", radius, 0x1E2127, 0x465463);
            inputFocused = Skin("input_focused", radius, 0x1E2127, 0x5C83AA);
            takeIdle = Skin("take", radius, 0x823838, 0x592323);
            takeHover = Skin("take_hover", radius, 0x934141, 0x592323);
            takeDisabled = Skin("take_disabled", radius, 0x3E3A3A, 0x592323);
            thumbIdle = Skin("thumb", Em(.30f), 0x476A8F, 0x1C2026);
            thumbPressed = Skin("thumb_pressed", Em(.30f), 0x8D3E3E, 0x1C2026);

            float rowTop = top + optionHeight + spacing;
            take = MakeTakeButton("Take out", Loc.Get("ui_sealed_take", "取出", "Take Out"), confirm, rowTop, rowHeight);
            var takeAll = MakeTakeButton("Take all", Loc.Get("ui_sealed_take_all", "全部取出", "Take All"),
                confirmAll, rowTop, rowHeight);
            var takeRect = (RectTransform)take.transform;
            var allRect = (RectTransform)takeAll.transform;
            float controlsWidth = 2 * left + fieldWidth + takeRect.sizeDelta.x + allRect.sizeDelta.x + 3 * gap;
            float panelWidth = Mathf.Max(Em(28f), controlsWidth + Em(8f));
            float allLeft = panelWidth - left - allRect.sizeDelta.x;
            allRect.anchoredPosition = new Vector2(allLeft, -rowTop);
            takeRect.anchoredPosition = new Vector2(allLeft - gap - takeRect.sizeDelta.x, -rowTop);
            panel.sizeDelta = new Vector2(panelWidth, 2 * top + optionHeight + spacing + rowHeight);
            optionRow = RowBox("Specifications", panel, left, top, panelWidth - 2 * left, optionHeight);

            float sliderWidth = panelWidth - controlsWidth;
            RectTransform rail = RowBox("Quantity slider", panel, left, rowTop, sliderWidth, rowHeight);
            var railSurface = rail.gameObject.AddComponent<Image>();
            railSurface.color = Color.clear;
            railSurface.canvasRenderer.cullTransparentMesh = false;
            int trackHeight = Em(.45f);
            var track = RowBox("Track", rail, 0f, (rowHeight - trackHeight) / 2f, sliderWidth, trackHeight);
            Image(track, Skin("track", trackHeight / 2, 0x1C1F24, 0x455260), false);
            var range = Stretch("Fill area", track);
            range.offsetMin = Vector2.one;
            range.offsetMax = -Vector2.one;
            var fill = Stretch("Fill", range);
            Image(fill, Skin("track_fill", 1, 0x426487, 0x426487), false);
            var slideArea = Stretch("Handle area", rail);
            int thumbWidth = Em(1f);
            float thumbInset = (rowHeight - Em(1.45f)) / 2f;
            // Unity Slider stretches the handle vertically between its parent anchors.
            var handleInset = new Vector2(thumbWidth / 2f, thumbInset);
            slideArea.offsetMin = handleInset;
            slideArea.offsetMax = -handleInset;
            var handle = Box("Handle", slideArea, Vector2.zero, new Vector2(.5f, .5f));
            handle.anchorMax = Vector2.up;
            handle.sizeDelta = new Vector2(thumbWidth, 0f);
            var thumb = Image(handle, thumbIdle);
            slider = rail.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = thumb;
            slider.wholeNumbers = true;
            slider.minValue = 0;
            SetNavigation(slider);
            slider.transition = Selectable.Transition.SpriteSwap;
            slider.spriteState = new SpriteState { highlightedSprite = thumbIdle, pressedSprite = thumbPressed,
                selectedSprite = thumbIdle, disabledSprite = thumbIdle };
            slider.onValueChanged.AddListener(value => SetQuantity((int)value));

            var number = RowBox("Quantity input", panel, left + sliderWidth + gap, rowTop, fieldWidth, rowHeight);
            var numberImage = Image(number, inputIdle);
            var viewport = Stretch("Text area", number);
            viewport.offsetMin = new Vector2(3f, 0f);
            viewport.offsetMax = new Vector2(-3f, 0f);
            viewport.gameObject.AddComponent<RectMask2D>();
            var digits = Text(viewport, "", FontSize, new Color32(237, 227, 210, 255));
            input = number.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = numberImage;
            input.transition = Selectable.Transition.None;
            input.textViewport = viewport;
            input.textComponent = digits;
            input.contentType = TMP_InputField.ContentType.IntegerNumber;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.customCaretColor = true;
            input.caretColor = digits.color;
            SetNavigation(input);
            input.onSelect.AddListener(_ => numberImage.sprite = inputFocused);
            input.onDeselect.AddListener(_ => numberImage.sprite = inputIdle);
            input.onValueChanged.AddListener(ReadQuantity);
            input.onEndEdit.AddListener(_ => SetQuantity(Quantity));

        }

        private Button MakeTakeButton(string name, string label, Action confirm, float top, float height)
        {
            var rect = RowBox(name, panel, 0f, top, 0f, height);
            var button = MakeButton(rect, takeIdle, label, Em(.95f), TakeLabel);
            var text = button.GetComponentInChildren<TextMeshProUGUI>();
            rect.sizeDelta = new Vector2(Mathf.Ceil(text.GetPreferredValues().x) + 2 * Em(1f), height);
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState { highlightedSprite = takeHover, pressedSprite = takeHover,
                selectedSprite = takeIdle, disabledSprite = takeDisabled };
            button.onClick.AddListener(() => confirm());
            return button;
        }

        internal void ShowGroups(string[] labels, int[] counts, int selected, int quantity)
        {
            available = counts;
            if (optionLabels == null || !optionLabels.SequenceEqual(labels))
            {
                foreach (Button button in choices)
                {
                    button.gameObject.SetActive(false);
                    Destroy(button.gameObject);
                }
                choices.Clear();
                optionLabels = labels;
                float gap = Em(.45f);
                float width = optionRow.sizeDelta.x;
                float buttonWidth = (width - gap * (labels.Length - 1)) / labels.Length;
                for (int i = 0; i < labels.Length; i++)
                {
                    int index = i;
                    var rect = RowBox("Specification", optionRow, i * (buttonWidth + gap), 0f, buttonWidth, Em(2f));
                    var button = MakeButton(rect, option, labels[i], FontSize, Label);
                    button.onClick.AddListener(() => Select(index, Quantity));
                    choices.Add(button);
                }
            }
            Select(selected, quantity);
        }

        private void Select(int index, int quantity)
        {
            Selected = index;
            for (int i = 0; i < choices.Count; i++)
            {
                bool selected = i == index;
                choices[i].image.sprite = selected ? optionSelected : option;
                choices[i].GetComponentInChildren<TextMeshProUGUI>().color = selected ? SelectedLabel : Label;
            }
            slider.SetValueWithoutNotify(0f);
            slider.maxValue = available[index];
            slider.interactable = available[index] > 0;
            SetQuantity(quantity);
        }

        private void ReadQuantity(string value)
        {
            if (string.IsNullOrEmpty(value) || value == "-")
            {
                SetQuantity(0, writeInput: false);
                return;
            }
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number))
                number = value.StartsWith("-", StringComparison.Ordinal) ? 0 : int.MaxValue;
            SetQuantity(number, writeInput: number < 0 || number > available[Selected]);
        }

        private void SetQuantity(int value, bool writeInput = true)
        {
            if (Selected < 0) return;
            Quantity = Mathf.Clamp(value, 0, available[Selected]);
            slider.SetValueWithoutNotify(Quantity);
            if (writeInput) input.SetTextWithoutNotify(Quantity.ToString(CultureInfo.InvariantCulture));
            take.interactable = Quantity > 0;
            take.GetComponentInChildren<TextMeshProUGUI>().color = take.interactable ? TakeLabel : DisabledLabel;
        }

        internal bool ContainsPointer()
        {
            var events = EventSystem.current;
            if (events == null || !RectTransformUtility.RectangleContainsScreenPoint(panel, Input.mousePosition, CameraFor(overlayCanvas)))
                return false;
            hits.Clear();
            events.RaycastAll(new PointerEventData(events) { position = Input.mousePosition }, hits);
            return hits.Count != 0 && hits[0].gameObject.transform.IsChildOf(panel);
        }

        private void LateUpdate()
        {
            if (item.IsDestroyed() || item.parentInventory != sourceInventory ||
                !item.rectTransform.gameObject.activeInHierarchy || (sourceWindow != null && !sourceWindow.IsVisible()) ||
                (ItemMouseDragHandler.current != null && ItemMouseDragHandler.current.IsDraggingItem) ||
                (ItemMultiSelectHandler.current != null && ItemMultiSelectHandler.current.IsGroupDragging) ||
                (openingFrame != Time.frameCount && PlayerLeftPanel()) || !refresh())
            {
                close();
                return;
            }
            Position();
        }

        internal void ObserveNativeFocus()
        {
            if (!input.isFocused) nativeFocusFrame = Time.frameCount;
        }

        private bool PlayerLeftPanel()
        {
            var store = StoreUIManager.Instance;
            if (store == null || store.isShootingMode || store.isAboutToStartMainDialog ||
                store.gameOptionUIManager?.IsOpen == true ||
                store.escapeUIManager?.menuPanel?.activeInHierarchy == true ||
                WildNetworkUI.IsOpen || RunSummaryUI.IsOpen ||
                EndOfDayUIManager.Instance?.IsOpen == true)
                return true;

            if (MousePressed()) return !ContainsPointer();
            return nativeFocusFrame == Time.frameCount;
        }

        private static bool MousePressed() => Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) ||
            Input.GetMouseButtonDown(2) || Input.GetMouseButtonDown(3) || Input.GetMouseButtonDown(4) ||
            Input.GetMouseButtonDown(5) || Input.GetMouseButtonDown(6);

        private void Position()
        {
            var itemRect = item.background?.rectTransform ?? item.rectTransform;
            itemRect.GetWorldCorners(corners);
            var camera = CameraFor(sourceCanvas);
            var bottomLeft = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            foreach (Vector3 corner in corners)
                bottomLeft = Vector2.Min(bottomLeft, RectTransformUtility.WorldToScreenPoint(camera, corner));
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, bottomLeft, CameraFor(overlayCanvas),
                out Vector2 point)) return;
            Rect bounds = layer.rect;
            point.x = Mathf.Clamp(point.x, bounds.xMin, Mathf.Max(bounds.xMin, bounds.xMax - panel.rect.width));
            point.y = Mathf.Clamp(point.y, Mathf.Min(bounds.yMax, bounds.yMin + panel.rect.height), bounds.yMax);
            panel.anchoredPosition = new Vector2(point.x - bounds.xMin, point.y - bounds.yMax);
        }

        private static Camera CameraFor(Canvas canvas) => canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera : null;

        private static RectTransform Box(string name, RectTransform parent, Vector2 anchor, Vector2 pivot)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = Vector2.zero;
            return rect;
        }

        private static RectTransform RowBox(string name, RectTransform parent, float left, float top, float width, float height)
        {
            var rect = Box(name, parent, Vector2.up, Vector2.up);
            rect.anchoredPosition = new Vector2(left, -top);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static RectTransform Stretch(string name, RectTransform parent)
        {
            var rect = Box(name, parent, Vector2.zero, new Vector2(.5f, .5f));
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static Image Image(RectTransform rect, Sprite sprite, bool raycast = true)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.raycastTarget = raycast;
            return image;
        }

        private TextMeshProUGUI Text(RectTransform parent, string label, float size, Color32 color)
        {
            var text = Stretch("Text", parent).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.enableAutoSizing = true;
            text.fontSizeMin = size * .72f;
            text.fontSizeMax = size;
            text.text = label;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.color = color;
            text.raycastTarget = false;
            return text;
        }

        private Button MakeButton(RectTransform rect, Sprite sprite, string label, float size, Color32 color)
        {
            var image = Image(rect, sprite);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            SetNavigation(button);
            Text(rect, label, size, color);
            return button;
        }

        private static void SetNavigation(Selectable control) =>
            control.navigation = new Navigation { mode = Navigation.Mode.None };

        private Sprite CreateSkin(Dictionary<string, Texture2D> skins, string key, int radius, int fill, int stroke)
        {
            int side = 2 * radius + 3;
            if (skins == null || !skins.TryGetValue("withdraw_" + key, out Texture2D texture) ||
                texture == null || texture.width < side || texture.height < side)
            {
                texture = new Texture2D(side, side, TextureFormat.RGBA32, false)
                    { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[side * side];
                for (int y = 0; y < side; y++)
                {
                    for (int x = 0; x < side; x++)
                    {
                        float dx = Mathf.Max(0f, Mathf.Abs(x - side / 2f + .5f) - 1.5f);
                        float dy = Mathf.Max(0f, Mathf.Abs(y - side / 2f + .5f) - 1.5f);
                        float distance = Mathf.Sqrt(dx * dx + dy * dy);
                        pixels[y * side + x] = distance <= radius + .5f
                            ? (distance > radius - .5f || x == 0 || y == 0 || x == side - 1 || y == side - 1
                                ? Rgb(stroke) : Rgb(fill))
                            : new Color32(0, 0, 0, 0);
                    }
                }
                texture.SetPixels32(pixels);
                texture.Apply();
                generatedSkin.Add(texture);
            }
            var border = new Vector4(radius + 1, radius + 1, radius + 1, radius + 1);
            var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect, border);
            generatedSkin.Add(sprite);
            return sprite;
        }

        private static Color32 Rgb(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);

        private void OnDestroy()
        {
            for (int i = generatedSkin.Count - 1; i >= 0; i--) Destroy(generatedSkin[i]);
        }
    }
}
