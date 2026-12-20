using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Nobet.UnityAdapter.UI
{
    /// <summary>ASH STEEL: matte charcoal surfaces, aged metal borders and restrained blue signals.</summary>
    public static class Palette
    {
        public static readonly Color Background = Hex("#151617");
        public static readonly Color Panel = Hex("#272829");
        public static readonly Color PanelSolid = Hex("#222425");
        public static readonly Color PanelLight = Hex("#36393A");
        public static readonly Color Border = Hex("#716C61");
        public static readonly Color Stroke = Hex("#444849");
        public static readonly Color Text = Hex("#E1DFD7");
        public static readonly Color TextDim = Hex("#A3A5A1");
        public static readonly Color Accent = Hex("#86BACB");
        public static readonly Color AccentDark = Hex("#354D55");
        public static readonly Color Good = Hex("#99B4A0");
        public static readonly Color Warn = Hex("#C4AD7D");
        public static readonly Color Bad = Hex("#C38178");
        public static readonly Color Info = Hex("#86BACB");
        public static readonly Color Overlay = new Color(0f, 0f, 0f, 0.72f);

        public static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
        }
    }

    /// <summary>Tiny helper for building uGUI from code, so the whole UI lives in version control as C#.</summary>
    public static class UiKit
    {
        private static Font font;

        public static Font Font
        {
            get
            {
                if (font == null) font = Resources.Load<Font>("Fonts/Interface");
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return font;
            }
        }

        public static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Stretch(this RectTransform rt, float left = 0, float top = 0, float right = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        private static Sprite circle;

        /// <summary>Anti-aliased white disc generated at runtime (used for markers and tokens).</summary>
        public static Sprite Circle
        {
            get
            {
                if (circle != null) return circle;
                const int size = 128;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[size * size];
                float r = size / 2f - 1f;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f));
                        byte a = (byte)(Mathf.Clamp01(r - d + 0.5f) * 255);
                        px[y * size + x] = new Color32(255, 255, 255, a);
                    }
                tex.SetPixels32(px);
                tex.Apply();
                circle = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                return circle;
            }
        }

        public static Image Dot(string name, Transform parent, Color color, float size)
        {
            var img = Panel(name, parent, color);
            img.sprite = Circle;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            return img;
        }

        /// <summary>Translucent panel with a thin light border: the base of the whole UI.</summary>
        public static Image Glass(string name, Transform parent, Color? color = null)
        {
            var img = Panel(name, parent, color ?? Palette.Panel);
            var outline = img.gameObject.AddComponent<Outline>();
            outline.effectColor = Palette.Border;
            outline.effectDistance = new Vector2(1, -1);
            var shadow = img.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.45f);
            shadow.effectDistance = new Vector2(3, -5);
            return img;
        }

        /// <summary>Places a child at a normalised position inside its parent (0..1, bottom-left origin).</summary>
        public static RectTransform PlaceAt(this RectTransform rt, Vector2 uv, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = uv;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;
            return rt;
        }

        public static Image Panel(string name, Transform parent, Color color)
        {
            var rt = Node(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        public static Text Label(Transform parent, string text, int size, Color color,
                                 TextAnchor align = TextAnchor.UpperLeft, FontStyle style = FontStyle.Normal)
        {
            var rt = Node("Text", parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            rt.gameObject.AddComponent<LocalizedLabel>().Bind(text);
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            return t;
        }

        public static Button Button(Transform parent, string text, Color color, UnityAction onClick, int fontSize = 24)
        {
            var img = Panel("Button", parent, color);
            var btn = img.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.6f);
            btn.colors = colors;
            var edge = img.gameObject.AddComponent<Outline>();
            edge.effectColor = Palette.Border;
            edge.effectDistance = new Vector2(1, -1);
            btn.transition = Selectable.Transition.ColorTint;
            colors.fadeDuration = 0.12f;
            btn.colors = colors;
            if (onClick != null) btn.onClick.AddListener(onClick);
            var label = Label(img.transform, text, fontSize, Palette.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            label.rectTransform.Stretch(8, 4, 8, 4);
            return btn;
        }

        public static LayoutElement Size(this Component c, float width = -1, float height = -1, float flexW = -1, float flexH = -1)
        {
            var le = c.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            if (width >= 0) { le.preferredWidth = width; le.minWidth = width; }
            if (height >= 0) { le.preferredHeight = height; le.minHeight = height; }
            if (flexW >= 0) le.flexibleWidth = flexW;
            if (flexH >= 0) le.flexibleHeight = flexH;
            return le;
        }

        public static VerticalLayoutGroup VList(Component c, float spacing = 8, int padding = 0,
                                                bool expandWidth = true, TextAnchor align = TextAnchor.UpperLeft)
        {
            var v = c.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(padding, padding, padding, padding);
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = expandWidth;
            v.childForceExpandHeight = false;
            v.childAlignment = align;
            return v;
        }

        public static HorizontalLayoutGroup HList(Component c, float spacing = 8, int padding = 0,
                                                  TextAnchor align = TextAnchor.MiddleLeft)
        {
            var h = c.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.padding = new RectOffset(padding, padding, padding, padding);
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            h.childAlignment = align;
            return h;
        }

        /// <summary>A horizontal bar: background + fill (0..1) + optional marker line.</summary>
        public static RectTransform Bar(Transform parent, float fill, Color fillColor, float height, float? marker = null,
                                        Color? markerColor = null)
        {
            var bg = Panel("Bar", parent, Palette.Stroke);
            bg.Size(height: height, flexW: 1);
            var f = Panel("Fill", bg.transform, fillColor);
            var frt = f.rectTransform;
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = new Vector2(Mathf.Clamp01(fill), 1);
            frt.offsetMin = frt.offsetMax = Vector2.zero;
            if (marker.HasValue)
            {
                var m = Panel("Marker", bg.transform, markerColor ?? Color.white);
                var mrt = m.rectTransform;
                float x = Mathf.Clamp01(marker.Value);
                mrt.anchorMin = new Vector2(x, -0.25f);
                mrt.anchorMax = new Vector2(x, 1.25f);
                mrt.sizeDelta = new Vector2(3, 0);
                mrt.anchoredPosition = Vector2.zero;
            }
            return bg.rectTransform;
        }

        /// <summary>Square portrait slot (see <see cref="FillPortrait"/>).</summary>
        public static RectTransform Portrait(Transform parent, string portraitId, string placeholder, Color tint, float size)
        {
            var frame = Panel("Portrait", parent, new Color(tint.r, tint.g, tint.b, 0.55f));
            frame.Size(size, size);
            frame.raycastTarget = false;
            FillPortrait(frame.rectTransform, portraitId, placeholder, 2, size / (float)size);
            return frame.rectTransform;
        }

        /// <summary>
        /// Puts the hero image (Resources/Portraits/&lt;id&gt;) inside a frame, cropped to the frame's
        /// aspect ratio (keeping the top, where faces are). Without an image the slot stays empty
        /// with only a faint placeholder text, ready for the artwork.
        /// </summary>
        public static void FillPortrait(RectTransform frame, string portraitId, string placeholder, float inset, float frameAspect)
        {
            var tex = PortraitProvider.Get(portraitId);
            if (tex != null)
            {
                var raw = Node("Image", frame).Stretch(inset, inset, inset, inset).gameObject.AddComponent<RawImage>();
                raw.texture = tex;
                raw.gameObject.AddComponent<FeatherPortrait>();
                raw.raycastTarget = false;
                float texAspect = tex.width / (float)tex.height;
                if (texAspect > frameAspect)
                {
                    float w = frameAspect / texAspect;
                    raw.uvRect = new Rect((1 - w) / 2f, 0, w, 1);
                }
                else
                {
                    float h = texAspect / frameAspect;
                    raw.uvRect = new Rect(0, 1 - h, 1, h);
                }
            }
            else
            {
                var inner = Panel("Empty", frame, new Color(0.25f, 0.27f, 0.28f, 0.12f));
                inner.gameObject.AddComponent<FeatherPortrait>();
                inner.rectTransform.Stretch(inset, inset, inset, inset);
                inner.raycastTarget = false;
                if (!string.IsNullOrEmpty(placeholder))
                {
                    var t = Label(inner.transform, placeholder, 14, new Color(1f, 1f, 1f, 0.22f), TextAnchor.MiddleCenter, FontStyle.Bold);
                    t.rectTransform.Stretch(4, 4, 4, 4);
                }
            }
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var child = t.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
        }

        public static string Colorize(string text, Color c) => $"<color=#{ColorUtility.ToHtmlStringRGB(c)}>{text}</color>";
    }
}
