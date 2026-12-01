using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace IoTLab
{
    /// <summary>
    /// A flat panel with texts and buttons floating in the 3D lab. The headset cannot show the flat on-screen interface, so the
    /// controls that VR users and the lab computer need live on panels like this one.
    /// A panel is a world-space canvas, but it does not use Unity's event system: <see cref="WorldPanelPointer"/> checks where a
    /// pointing ray crosses the panel and which button is there. That works the same for a controller ray and for the mouse.
    /// Positions and sizes are in millimeters on the panel, with the origin at the top left corner, like a web page.
    /// The panel is readable from its back-facing side: its forward direction points away from the person looking at it.
    /// </summary>
    public sealed class WorldPanel : MonoBehaviour
    {
        /// <summary>One panel unit in meters. A 1200-unit-wide panel is 1.2 m wide.</summary>
        public const float UnitsToMeters = 0.001f;

        private static readonly List<WorldPanel> registry = new List<WorldPanel>();
        private static Font font;

        private readonly List<PanelButton> buttons = new List<PanelButton>();
        private RectTransform rect;

        /// <summary>The panels that exist, for the pointer to look at. Destroyed panels are dropped from the list here.</summary>
        public static IReadOnlyList<WorldPanel> All
        {
            get
            {
                registry.RemoveAll(panel => panel == null);
                return registry;
            }
        }

        public float Width { get; private set; }

        public float Height { get; private set; }

        public IReadOnlyList<PanelButton> Buttons => buttons;

        /// <summary>True when the panel is on and can be pointed at.</summary>
        public bool IsVisible => isActiveAndEnabled;

        /// <summary>The font used by every panel text. Unity's built-in one, so no asset is needed.</summary>
        public static Font DefaultFont
        {
            get
            {
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        public static WorldPanel Create(string name, Transform parent, float width, float height, Color background)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var panel = go.AddComponent<WorldPanel>();
            panel.Width = width;
            panel.Height = height;

            registry.Add(panel);
            panel.rect = (RectTransform)go.transform;
            panel.rect.sizeDelta = new Vector2(width, height);
            panel.rect.localScale = Vector3.one * UnitsToMeters;

            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            // Text is drawn at 4 times the size it needs, so it stays sharp in the headset, where things are seen up close.
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;

            var image = go.AddComponent<Image>();
            image.color = background;
            image.raycastTarget = false;
            return panel;
        }

        // ---------- Building ----------

        public Text AddLabel(float x, float y, float width, float height, string text, int fontSize, Color color,
            TextAnchor anchor = TextAnchor.UpperLeft)
        {
            RectTransform child = NewChild("Label", x, y, width, height);
            var label = child.gameObject.AddComponent<Text>();
            label.font = DefaultFont;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = anchor;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        public Image AddBox(float x, float y, float width, float height, Color color)
        {
            RectTransform child = NewChild("Box", x, y, width, height);
            var image = child.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public PanelButton AddButton(float x, float y, float width, float height, string text, Action onClick,
            int fontSize = 26, Color? color = null)
        {
            RectTransform child = NewChild("Button", x, y, width, height);
            var image = child.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            Text label = AddLabelTo(child, text, fontSize);
            var button = new PanelButton(new Rect(x, y, width, height), image, label, onClick, color ?? PanelButton.DefaultColor);
            buttons.Add(button);
            button.Refresh();
            return button;
        }

        private static Text AddLabelTo(RectTransform parent, string text, int fontSize)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(6f, 0f);
            rect.offsetMax = new Vector2(-6f, 0f);
            var label = go.AddComponent<Text>();
            label.font = DefaultFont;
            label.fontSize = fontSize;
            label.color = Color.white;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            // Never "Truncate" here: when a line is taller than the button, Unity drops the whole line and the button looks empty.
            // The code rows are only 27 units tall, so a font of 21 would not fit and the program text would disappear.
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.text = text;
            return label;
        }

        private RectTransform NewChild(string name, float x, float y, float width, float height)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var child = (RectTransform)go.transform;
            // Anchored to the center of the panel, so a position measured from the top left corner has to be converted.
            child.anchorMin = child.anchorMax = new Vector2(0.5f, 0.5f);
            child.pivot = new Vector2(0.5f, 0.5f);
            child.sizeDelta = new Vector2(width, height);
            child.anchoredPosition = new Vector2(x + width * 0.5f - Width * 0.5f, Height * 0.5f - y - height * 0.5f);
            return child;
        }

        // ---------- Pointing ----------

        /// <summary>
        /// Where a ray meets the panel. The ray has to arrive from the readable side. <paramref name="point"/> is in panel units
        /// from the top left corner. False when the ray misses the panel, comes from behind it or is farther than the limit.
        /// </summary>
        public bool Raycast(Ray ray, float maxDistance, out float distance, out Vector2 point)
        {
            distance = 0f;
            point = default;
            if (!IsVisible) return false;

            Transform t = transform;
            float along = Vector3.Dot(ray.direction, t.forward);
            if (along <= 1e-4f) return false; // parallel, or looking at the panel from behind

            distance = Vector3.Dot(t.position - ray.origin, t.forward) / along;
            if (distance < 0f || distance > maxDistance) return false;

            Vector3 local = t.InverseTransformPoint(ray.GetPoint(distance));
            if (Mathf.Abs(local.x) > Width * 0.5f || Mathf.Abs(local.y) > Height * 0.5f) return false;

            point = new Vector2(local.x + Width * 0.5f, Height * 0.5f - local.y);
            return true;
        }

        /// <summary>The button under a point of the panel, or null. Buttons that are hidden are not found.</summary>
        public PanelButton ButtonAt(Vector2 point)
        {
            for (int i = buttons.Count - 1; i >= 0; i--)
            {
                PanelButton button = buttons[i];
                if (button.IsShown && button.Area.Contains(point)) return button;
            }
            return null;
        }
    }

    /// <summary>A button on a <see cref="WorldPanel"/>.</summary>
    public sealed class PanelButton
    {
        public static readonly Color DefaultColor = new Color(0.16f, 0.38f, 0.66f);
        private static readonly Color DisabledColor = new Color(0.24f, 0.25f, 0.28f, 0.9f);
        private static readonly Color DisabledText = new Color(1f, 1f, 1f, 0.45f);

        private readonly Image background;
        private readonly Text label;
        private readonly Color baseColor;
        private readonly Action onClick;
        private bool hover;
        private bool interactable = true;
        private bool selected;
        private bool hoverable = true;
        private Color labelColor = Color.white;

        public Rect Area { get; }

        /// <summary>False for a button that only shows text: pointing at it does not light it up.</summary>
        public bool Hoverable
        {
            get => hoverable;
            set
            {
                hoverable = value;
                if (!hoverable) hover = false;
                Refresh();
            }
        }

        /// <summary>The color of the text of the button.</summary>
        public Color LabelColor
        {
            get => labelColor;
            set
            {
                labelColor = value;
                Refresh();
            }
        }

        public TextAnchor Alignment
        {
            set => label.alignment = value;
        }

        /// <summary>True when the text would vanish if it is taller than the button (Unity drops lines that do not fit).</summary>
        public bool ClipsText => label.verticalOverflow == VerticalWrapMode.Truncate;

        /// <summary>The font size of the text of the button.</summary>
        public int FontSize => label.fontSize;

        /// <summary>
        /// A dimmed button still answers a click. It tells the user that the action is locked for now, and the click explains why.
        /// A disabled button (<see cref="Interactable"/> false) ignores the click.
        /// </summary>
        public bool Dimmed
        {
            get => dimmed;
            set
            {
                if (dimmed == value) return;
                dimmed = value;
                Refresh();
            }
        }

        private bool dimmed;

        internal PanelButton(Rect area, Image background, Text label, Action onClick, Color baseColor)
        {
            Area = area;
            this.background = background;
            this.label = label;
            this.onClick = onClick;
            this.baseColor = baseColor;
        }

        /// <summary>A disabled button is dimmed and ignores clicks.</summary>
        public bool Interactable
        {
            get => interactable;
            set
            {
                if (interactable == value) return;
                interactable = value;
                Refresh();
            }
        }

        /// <summary>Highlights the button, used for the line that is selected in the program.</summary>
        public bool Selected
        {
            get => selected;
            set
            {
                if (selected == value) return;
                selected = value;
                Refresh();
            }
        }

        public bool IsShown
        {
            get => background.gameObject.activeSelf;
            set => background.gameObject.SetActive(value);
        }

        public string Text
        {
            get => label.text;
            set
            {
                if (label.text != value) label.text = value;
            }
        }

        public void SetHover(bool value)
        {
            if (hover == value) return;
            hover = value;
            Refresh();
        }

        /// <summary>True while the pointer is over the button.</summary>
        public bool IsHovered => hover;

        /// <summary>Runs the action of the button, when it can be clicked.</summary>
        public void Click()
        {
            if (interactable && IsShown) onClick?.Invoke();
        }

        internal void Refresh()
        {
            if (!interactable)
            {
                background.color = DisabledColor;
                label.color = DisabledText;
                return;
            }
            Color text = selected ? Color.black : labelColor;
            Color color = baseColor;
            if (selected) color = new Color(0.95f, 0.78f, 0.2f, 0.95f);
            if (hover && hoverable) color = Color.Lerp(color, Color.white, 0.28f);
            if (dimmed)
            {
                color.a *= 0.5f;
                text.a *= 0.55f;
            }
            label.color = text;
            background.color = color;
        }
    }
}
