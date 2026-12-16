using System;
using System.Reflection;
using UnityEngine;

namespace Seamless
{
    /// <summary>
    /// Seamless's IMGUI look, sharing the KCT / KRnD / KSTS design language:
    ///  - the stock window chrome (HighLogic.Skin.window), with a clean title bar
    ///    (bold centered title plus a small close button), drag by the title bar,
    ///    right click to close, window clamped to the screen;
    ///  - section headers as centered white text on a solid black bar;
    ///  - label / value rows with the label left and a right-aligned bold state;
    ///  - flat button faces (#38373D fill, #151517 border), light blue text
    ///    (#D4F4FD), the stock blue accent (#87CFF9) for the on state;
    ///  - sizes and fonts scaled by the game's UI scale settings
    ///    (GameSettings.UI_SCALE / UI_SCALE_APPS).
    ///
    /// All styles are derived from HighLogic.Skin. No extra textures are shipped;
    /// the flat backgrounds and the gear icon are generated at runtime.
    /// ClickThroughBlocker is used to keep clicks on the window from falling
    /// through to the game when it is installed; Seamless does not require it.
    /// </summary>
    internal static class SeamlessUI
    {
        // -- UI scaling -----------------------------------------------------
        /// <summary>Product of the game's UI scale settings, clamped to a sane range.</summary>
        public static float UIScale
        {
            get
            {
                float s = 1f;
                try { s = GameSettings.UI_SCALE * GameSettings.UI_SCALE_APPS; }
                catch (Exception) { }
                return (s >= 0.5f && s <= 2f) ? s : 1f;
            }
        }

        /// <summary>Scale a pixel value (float) by the UI scale.</summary>
        public static float SF(float v) { return v * UIScale; }

        /// <summary>Scale a pixel value (int) by the UI scale.</summary>
        public static int SI(int v) { return (int)Mathf.Round(v * UIScale); }

        // -- palette (stock feel) -------------------------------------------
        /// <summary>Stock KSP blue accent.</summary>
        public static readonly Color Accent = new Color(0.53f, 0.81f, 0.98f, 1f);
        /// <summary>Light blue (0xD4F4FD) used for button text and the active tab.</summary>
        public static readonly Color LightBlue = new Color(0.8314f, 0.9569f, 0.9922f, 1f);
        public static readonly Color White = new Color(1f, 1f, 1f, 1f);
        /// <summary>Muted white for secondary text.</summary>
        public static readonly Color Dim = new Color(1f, 1f, 1f, 0.55f);
        /// <summary>Section bar background (solid black, like Kerbalism and KCT).</summary>
        public static readonly Color BarBg = new Color(0f, 0f, 0f, 1f);
        /// <summary>Dark track behind the scrollbar thumb.</summary>
        public static readonly Color TrackBg = new Color(0f, 0f, 0f, 0.35f);

        // -- runtime textures ----------------------------------------------
        private static Font _font;
        private static int _stockFontSize;
        private static Texture2D _barBg;
        private static Texture2D _btnNormal;
        private static Texture2D _btnHover;
        private static Texture2D _btnActive;
        private static Texture2D _btnOn;
        private static Texture2D _scrollTrack;
        private static Texture2D _scrollThumb;
        private static Texture2D _menuIcon;

        private static Texture2D MakeTexture(Color color)
        {
            var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            tex.SetPixel(0, 0, color);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Repeat;
            return tex;
        }

        /// <summary>Flat rectangular button face: a solid 1 px border ring around a solid
        /// fill. The 9-slice border matches the style's border so the border stays 1 px as
        /// the button stretches.</summary>
        private static Texture2D MakeButtonTexture(Color fill, Color border)
        {
            const int w = 32, h = 30;
            const int b = 1;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = (x < b || x >= w - b || y < b || y >= h - b) ? border : fill;
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        /// <summary>5x7 block glyphs for the SEAM LESS toolbar icon ('#' = ink, '.' = clear).</summary>
        private static string[] GlyphRows(char c)
        {
            switch (c)
            {
                case 'S':
                    return new[] { ".###.", "#...#", "#....", ".###.", "....#", "#...#", ".###." };
                case 'E':
                    return new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#####" };
                case 'A':
                    return new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" };
                case 'M':
                    return new[] { "#...#", "##.##", "#.#.#", "#...#", "#...#", "#...#", "#...#" };
                case 'L':
                    return new[] { "#....", "#....", "#....", "#....", "#....", "#....", "#####" };
            }
            return null;
        }

        private static void DrawIconWord(Color[] px, int size, string word, int x0, int yTop, Color ink)
        {
            for (int i = 0; i < word.Length; i++)
            {
                string[] rows = GlyphRows(word[i]);
                if (rows == null) continue;
                int gx = x0 + i * 6;
                for (int r = 0; r < rows.Length; r++)
                    for (int c = 0; c < rows[r].Length; c++)
                        if (rows[r][c] == '#')
                        {
                            int x = gx + c;
                            int y = size - 1 - (yTop + r);
                            if (x >= 0 && x < size && y >= 0 && y < size) px[y * size + x] = ink;
                        }
            }
        }

        /// <summary>The toolbar icon: "SEAM" and "LESS" on two rows, in the theme's light
        /// blue, generated at runtime.</summary>
        private static Texture2D MakeMenuIcon()
        {
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color[size * size];
            DrawIconWord(px, size, "SEAM", 4, 8, LightBlue);
            DrawIconWord(px, size, "LESS", 4, 17, LightBlue);
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        // -- styles ---------------------------------------------------------
        private static bool _ready;

        private static GUIStyle _win;
        private static GUIStyle _titleText;
        private static GUIStyle _closeButton;
        private static GUIStyle _sectionText;
        private static GUIStyle _rowContainer;
        private static GUIStyle _rowLabel;
        private static GUIStyle _hintStyle;
        private static GUIStyle _buttonStyle;
        private static GUIStyle _toggleOn;
        private static GUIStyle _tabButton;
        private static GUIStyle _tabButtonActive;
        private static GUISkin _skin;

        public static void Ensure()
        {
            if (_ready)
                return;

            _barBg = MakeTexture(BarBg);
            _scrollTrack = MakeTexture(TrackBg);
            _scrollThumb = MakeTexture(new Color(0.45f, 0.55f, 0.68f, 0.95f));

            _font = HighLogic.Skin.label.font;
            _stockFontSize = HighLogic.Skin.label.fontSize;
            if (_stockFontSize <= 0)
                _stockFontSize = 13;

            // Flat button faces: 0x38373D normal, 0x48474F hover, 0x27262B active,
            // 0x3B4E67 on, all with the 0x151517 border.
            var border = new Color(0.0824f, 0.0824f, 0.0902f, 1f);
            _btnNormal = MakeButtonTexture(new Color(0.2196f, 0.2157f, 0.2392f, 1f), border);
            _btnHover = MakeButtonTexture(new Color(0.2824f, 0.2784f, 0.3098f, 1f), border);
            _btnActive = MakeButtonTexture(new Color(0.1529f, 0.1490f, 0.1686f, 1f), border);
            _btnOn = MakeButtonTexture(new Color(0.2314f, 0.3059f, 0.4039f, 1f), border);

            _win = new GUIStyle(HighLogic.Skin.window)
            {
                padding = new RectOffset(SI(8), SI(8), SI(4), SI(6))
            };

            _titleText = new GUIStyle(HighLogic.Skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = SI(11),
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                margin = new RectOffset(0, 0, 0, 0),
                padding = new RectOffset(0, 0, 0, 0),
                normal = { textColor = White }
            };

            _closeButton = new GUIStyle
            {
                font = _font,
                fixedWidth = SF(16),
                fixedHeight = SF(14),
                fontSize = SI(10),
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(SI(4), 0, 0, 0),
                normal = { textColor = Dim, background = null },
                hover = { textColor = White, background = _btnHover },
                active = { textColor = White, background = _btnActive },
                focused = { textColor = White, background = _btnHover }
            };

            _sectionText = new GUIStyle(HighLogic.Skin.label)
            {
                fontStyle = FontStyle.Normal,
                fontSize = SI(12),
                alignment = TextAnchor.MiddleCenter,
                wordWrap = false,
                margin = new RectOffset(0, 0, 0, 0),
                padding = new RectOffset(0, 0, 0, 0),
                normal = { textColor = White }
            };

            _rowContainer = new GUIStyle
            {
                stretchWidth = true,
                fixedHeight = SF(22f)
            };

            _rowLabel = new GUIStyle(HighLogic.Skin.label)
            {
                fontSize = _stockFontSize,
                alignment = TextAnchor.MiddleLeft,
                fixedHeight = SF(22f),
                wordWrap = false,
                margin = new RectOffset(0, 0, 0, 0),
                padding = new RectOffset(0, 0, 0, 0),
                normal = { textColor = White }
            };

            _hintStyle = new GUIStyle(HighLogic.Skin.label)
            {
                fontSize = Mathf.Max(9, _stockFontSize - 1),
                alignment = TextAnchor.UpperLeft,
                wordWrap = true,
                margin = new RectOffset(0, 0, SI(1), SI(2)),
                padding = new RectOffset(0, 0, 0, 0),
                normal = { textColor = Dim }
            };

            _buttonStyle = new GUIStyle
            {
                font = _font,
                fontSize = SI(11),
                wordWrap = false,
                alignment = TextAnchor.MiddleCenter,
                fixedHeight = SF(22f),
                padding = new RectOffset(SI(8), SI(8), SI(0), SI(0)),
                margin = new RectOffset(0, 0, 0, 0),
                border = new RectOffset(1, 1, 1, 1),
                normal = { textColor = LightBlue, background = _btnNormal },
                hover = { textColor = LightBlue, background = _btnHover },
                active = { textColor = LightBlue, background = _btnActive },
                focused = { textColor = LightBlue, background = _btnHover }
            };

            _toggleOn = new GUIStyle(_buttonStyle)
            {
                fontStyle = FontStyle.Bold,
                normal = { textColor = LightBlue, background = _btnOn },
                hover = { textColor = LightBlue, background = _btnOn },
                active = { textColor = LightBlue, background = _btnActive },
                focused = { textColor = LightBlue, background = _btnOn }
            };

            _tabButton = new GUIStyle(_buttonStyle);

            _tabButtonActive = new GUIStyle(_buttonStyle)
            {
                fontStyle = FontStyle.Bold,
                normal = { textColor = LightBlue, background = _btnOn },
                hover = { textColor = LightBlue, background = _btnOn },
                active = { textColor = LightBlue, background = _btnActive },
                focused = { textColor = LightBlue, background = _btnOn }
            };

            _menuIcon = MakeMenuIcon();
            _skin = BuildSkin();
            _ready = true;
        }

        /// <summary>The current stock skin with Seamless's flat two-rectangle scrollbars.</summary>
        private static GUISkin BuildSkin()
        {
            var stock = HighLogic.Skin;
            return new GUISkin
            {
                font = stock.font,
                label = stock.label,
                box = stock.box,
                textField = stock.textField,
                button = stock.button,
                toggle = stock.toggle,
                window = stock.window,
                textArea = stock.textArea,
                horizontalSlider = stock.horizontalSlider,
                horizontalSliderThumb = stock.horizontalSliderThumb,
                verticalScrollbar = FlatScrollbar(stock.verticalScrollbar, false),
                horizontalScrollbar = FlatScrollbar(stock.horizontalScrollbar, true),
                verticalScrollbarThumb = FlatScrollbarThumb(),
                horizontalScrollbarThumb = FlatScrollbarThumb()
            };
        }

        private static GUIStyle FlatScrollbarThumb()
        {
            var s = new GUIStyle();
            s.border = new RectOffset(0, 0, 0, 0);
            s.margin = new RectOffset(0, 0, 0, 0);
            s.padding = new RectOffset(0, 0, 0, 0);
            s.fixedWidth = SF(10f);
            s.fixedHeight = SF(10f);
            s.normal.background = _scrollThumb;
            s.normal.textColor = White;
            s.hover.background = _scrollThumb;
            s.active.background = _scrollThumb;
            s.focused.background = _scrollThumb;
            return s;
        }

        private static GUIStyle FlatScrollbar(GUIStyle stock, bool horizontal)
        {
            var s = new GUIStyle();
            s.fontSize = stock.fontSize;
            s.border = new RectOffset(0, 0, 0, 0);
            s.margin = new RectOffset(0, 0, 0, 0);
            s.padding = new RectOffset(0, 0, 0, 0);
            s.fixedWidth = horizontal ? 0f : SF(10f);
            s.fixedHeight = horizontal ? SF(10f) : 0f;
            s.normal.background = _scrollTrack;
            s.normal.textColor = White;
            s.hover.background = _scrollTrack;
            s.active.background = _scrollTrack;
            s.focused.background = _scrollTrack;
            s.onNormal.background = _scrollTrack;
            s.onFocused.background = _scrollTrack;
            s.onHover.background = _scrollTrack;
            return s;
        }

        public static Texture2D MenuIcon { get { Ensure(); return _menuIcon; } }
        public static GUIStyle RowContainer { get { Ensure(); return _rowContainer; } }
        public static GUIStyle RowLabel { get { Ensure(); return _rowLabel; } }
        public static GUIStyle HintLabel { get { Ensure(); return _hintStyle; } }
        public static GUIStyle ButtonStyle { get { Ensure(); return _buttonStyle; } }

        // -- click-through ---------------------------------------------------
        private static MethodInfo _clickWindow;
        private static bool _clickResolved;

        /// <summary>ClickThroughBlocker's GUILayoutWindow, when that mod is installed; else null.</summary>
        private static MethodInfo ResolveClickWindow()
        {
            if (_clickResolved)
                return _clickWindow;
            _clickResolved = true;
            try
            {
                Type t = null;
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (a.GetName().Name != "ClickThroughBlocker") continue;
                    t = a.GetType("ClickThroughFix.ClickThruBlocker", false);
                    if (t != null) break;
                }
                if (t == null) t = Type.GetType("ClickThroughFix.ClickThruBlocker, ClickThroughBlocker", false);
                if (t != null)
                    _clickWindow = t.GetMethod("GUILayoutWindow", BindingFlags.Public | BindingFlags.Static, null,
                        new[] { typeof(int), typeof(Rect), typeof(GUI.WindowFunction), typeof(string), typeof(GUIStyle), typeof(GUILayoutOption[]) }, null);
            }
            catch (Exception) { }
            return _clickWindow;
        }

        private static Rect RawWindow(int id, Rect pos, GUI.WindowFunction func, string text, GUIStyle style)
        {
            MethodInfo m = ResolveClickWindow();
            if (m != null)
            {
                try { return (Rect)m.Invoke(null, new object[] { id, pos, func, text, style, new GUILayoutOption[0] }); }
                catch (Exception) { _clickWindow = null; }
            }
            return GUILayout.Window(id, pos, func, text, style);
        }

        // -- window helper ---------------------------------------------------
        /// <summary>Draws a Seamless window: stock chrome, title bar with close button, the
        /// content, right-click to close and screen clamping. Returns the window rect.</summary>
        public static Rect Window(int id, Rect pos, string title, Action content, Action onClose)
        {
            Ensure();
            GUISkin prev = GUI.skin;
            GUI.skin = _skin;
            try
            {
                Rect cur = pos;
                pos = RawWindow(id, pos, _ => DrawWindow(title, content, onClose, cur), string.Empty, _win);
            }
            finally
            {
                GUI.skin = prev;
            }

            if (pos.width > 1f)
            {
                if (pos.xMin < 0f) pos.x = 0f;
                if (pos.xMax > Screen.width) pos.x = Screen.width - pos.width;
                if (pos.yMin < 0f) pos.y = 0f;
                if (pos.yMax > Screen.height) pos.y = Screen.height - pos.height;
            }
            return pos;
        }

        private static void DrawWindow(string title, Action content, Action onClose, Rect winRect)
        {
            if (Event.current.type == EventType.MouseDown && Event.current.button == 1)
            {
                if (onClose != null)
                    onClose();
                Event.current.Use();
                return;
            }

            BeginTitleBar(title, onClose);

            if (content != null)
                content();

            if (!Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2))
                GUI.DragWindow(new Rect(0f, 0f, Screen.width, SF(20f)));
        }

        public static void BeginTitleBar(string title, Action onClose = null)
        {
            Ensure();
            float h = SF(20f);
            Rect r = GUILayoutUtility.GetRect(1f, h);
            float pad = SF(6f);
            if (!string.IsNullOrEmpty(title))
                GUI.Label(new Rect(r.x + pad, r.y, r.width - pad * 2f, h), title, _titleText);
            if (onClose != null)
            {
                Rect br = new Rect(r.xMax - SF(16f) - pad, r.y + (h - SF(14f)) / 2f, SF(16f), SF(14f));
                if (GUI.Button(br, "\u00D7", _closeButton))
                    onClose();
            }
            GUILayout.Space(SF(5f));
        }

        // -- content helpers -------------------------------------------------
        /// <summary>Section header: centered white text on a solid black bar.</summary>
        public static void Section(string title)
        {
            Ensure();
            GUILayout.Space(SF(4f));
            float h = SF(18f);
            Rect r = GUILayoutUtility.GetRect(1f, h);
            GUI.DrawTexture(r, _barBg, ScaleMode.StretchToFill);
            GUI.Label(new Rect(r.x + SF(4f), r.y, r.width - SF(8f), h), title, _sectionText);
            GUILayout.Space(SF(4f));
        }

        public static bool Button(string label, params GUILayoutOption[] options)
        {
            Ensure();
            return GUILayout.Button(label, _buttonStyle, options);
        }

        public static bool Button(string label, GUIStyle style, params GUILayoutOption[] options)
        {
            Ensure();
            return GUILayout.Button(label, style, options);
        }

        /// <summary>Button drawn in the on state when <paramref name="on"/> is true.</summary>
        public static bool ToggleButton(bool on, string label, params GUILayoutOption[] options)
        {
            Ensure();
            return GUILayout.Button(label, on ? _toggleOn : _buttonStyle, options);
        }

        /// <summary>Tab-style button: the active tab gets bold light blue text on the on face.</summary>
        public static bool TabButton(bool active, string label, params GUILayoutOption[] options)
        {
            Ensure();
            return GUILayout.Button(label, active ? _tabButtonActive : _tabButton, options);
        }
    }
}
