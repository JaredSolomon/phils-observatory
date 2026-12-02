using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PhilsObservatory
{
    // The look Phil's mods share: flat dark panels, PIP orange, Bahnschrift for names and numbers and
    // Segoe UI for text (both ship with Windows; elsewhere the system's sans-serif). Shapes are drawn
    // in code; the only picture shipped is the toolbar icon.
    static class Look
    {
        public static readonly Color Void = Hex(0x090c13), Panel = Hex(0x111725), Panel2 = Hex(0x171f31), Panel3 = Hex(0x1e2840),
            Line = Hex(0x263049), Line2 = Hex(0x334063), Ink = Hex(0xe8ecf5), Ink2 = Hex(0x9ba7c0), Ink3 = Hex(0x66718b),
            Amber = Hex(0xffa62b), AmberInk = Hex(0x2a1700), Good = Hex(0x5fd38a), Warn = Hex(0xffd24d), Bad = Hex(0xff6b5b), Data = Hex(0x6cb8ff);

        public static Color Wash(Color c, float a = 0.14f) => Color.Lerp(Panel, c, a);
        public static string Html(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
        public static string Paint(string text, Color c) => $"<color={Html(c)}>{text}</color>";

        public static Font Display, Body;
        public static Texture2D Icon, Lock, Cross, Ring;
        public static readonly Texture2D[] Disk = new Texture2D[7];   // by ProgressiveCBMaps detail level 2..6 (0,1 unused)
        public static GUIStyle Window, Title, TitleBold, Text, TextInk, Small, Faint, Eyebrow, Big, Num, NumRight, Button, ButtonOn, Tab, TabOn, Center, Pill;

        static bool ready;

        public static void Init()
        {
            if (ready) return;
            ready = true;
            Display = OsFont("Bahnschrift", "Segoe UI", "Helvetica Neue", "Arial", "Liberation Sans", "DejaVu Sans");
            Body = OsFont("Segoe UI", "Helvetica Neue", "Arial", "Liberation Sans", "DejaVu Sans");

            Icon = IconFile("Textures/ToolbarIcon.png") ?? Glyph(76, p => Circle(p, Vector2.zero, 0.6f));
            Lock = Glyph(32, p => Mathf.Min(Box(p, new Vector2(0, -0.25f), 0.55f, 0.42f, 0.1f),
                                             Mathf.Max(Mathf.Abs(Circle(p, new Vector2(0, 0.25f), 0.34f)) - 0.1f, -p.y + 0.2f)));
            Cross = Glyph(32, p => Mathf.Min(Segment(p, new Vector2(-0.6f, -0.6f), new Vector2(0.6f, 0.6f)),
                                              Segment(p, new Vector2(-0.6f, 0.6f), new Vector2(0.6f, -0.6f))) - 0.12f);
            Ring = Glyph(48, p => Mathf.Abs(Circle(p, Vector2.zero, 0.85f)) - 0.05f);
            // Body dots: a lit sphere, sharper as more of the survey is home.
            float[] soft = { 0, 0, 0.55f, 0.38f, 0.24f, 0.12f, 0.03f };
            for (int i = 2; i <= 6; i++) Disk[i] = Sphere(64, soft[i]);

            Window = new GUIStyle { normal = { background = Rounded(Panel, Line, 10) }, border = new RectOffset(11, 11, 11, 11), padding = new RectOffset(0, 0, 0, 0) };
            Title = Style(Display, 18, Ink3);
            TitleBold = Style(Display, 18, Ink, FontStyle.Bold);
            Text = Style(Body, 13, Ink2, wrap: true);
            TextInk = Style(Body, 13, Ink, wrap: true);
            Small = Style(Body, 12, Ink3, wrap: true);
            Faint = Style(Body, 12, Ink2, wrap: true);
            Eyebrow = Style(Body, 11, Ink3);
            Big = Style(Display, 28, Ink, FontStyle.Bold);
            Num = Style(Display, 14, Ink2);
            NumRight = Style(Display, 14, Ink2); NumRight.alignment = TextAnchor.MiddleRight;
            Center = Style(Body, 13, Ink2, wrap: true); Center.alignment = TextAnchor.MiddleCenter;
            Pill = Style(Body, 12, Ink2); Pill.alignment = TextAnchor.MiddleCenter;
            Tab = Style(Display, 15, Ink3); Tab.alignment = TextAnchor.MiddleCenter;
            TabOn = Style(Display, 15, Ink); TabOn.alignment = TextAnchor.MiddleCenter;
            Button = Style(Body, 13, Ink); Button.alignment = TextAnchor.MiddleCenter;
            ButtonOn = Style(Body, 13, AmberInk, FontStyle.Bold); ButtonOn.alignment = TextAnchor.MiddleCenter;
        }

        static GUIStyle Style(Font f, int size, Color c, FontStyle fs = FontStyle.Normal, bool wrap = false) => new GUIStyle
        {
            font = f, fontSize = size, fontStyle = fs, richText = true, wordWrap = wrap, alignment = TextAnchor.MiddleLeft,
            normal = { textColor = c }, hover = { textColor = c }, active = { textColor = c }, padding = new RectOffset(0, 0, 0, 0),
            margin = new RectOffset(0, 0, 0, 0), clipping = TextClipping.Clip
        };

        // ---- Drawing helpers (inside OnGUI) ----------------------------------------------------------

        public static void Fill(Rect r, Color c, float radius = 0) =>
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, radius);

        public static void Outline(Rect r, Color c, float radius = 0, float width = 1) =>
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, width, radius);

        public static void Picture(Rect r, Texture t, Color c) =>
            GUI.DrawTexture(r, t, ScaleMode.ScaleToFit, true, 0, c, 0, 0);

        // A rounded label pill; returns its width.
        public static float Chip(float x, float y, string text, Color ink, Color fill, bool right = false)
        {
            GUIStyle s = Small;
            float w = s.CalcSize(new GUIContent(text)).x + 16;
            if (right) x -= w;
            var r = new Rect(x, y, w, 20);
            Fill(r, fill, 10);
            var old = s.normal.textColor; s.normal.textColor = ink;
            s.alignment = TextAnchor.MiddleCenter;
            GUI.Label(r, text, s);
            s.alignment = TextAnchor.MiddleLeft; s.normal.textColor = old;
            return w;
        }

        public static void Dot(Rect r, CelestialBody b, int detail, bool locked)
        {
            if (locked || detail <= 1)
            {
                Picture(r, Ring, Line2);
                if (locked) Picture(new Rect(r.center.x - r.width * 0.25f, r.center.y - r.height * 0.25f, r.width * 0.5f, r.height * 0.5f), Lock, Ink3);
                else GUI.Label(r, Paint("?", Ink3), Center);
                return;
            }
            Picture(r, Disk[Mathf.Clamp(detail, 2, 6)], ObservatoryConfig.ColorFor(b));
        }

        // A flat button with the shared look. Returns true when clicked.
        public static bool Btn(Rect r, string text, bool on = false, bool enabled = true)
        {
            bool hover = enabled && r.Contains(Event.current.mousePosition);
            Color fill = on ? Amber : hover ? Panel3 : Panel2, edge = on ? Amber : hover ? Wash(Amber, 0.45f) : Line2;
            Fill(r, fill, 6);
            if (!on) Outline(r, edge, 6);
            GUIStyle s = on ? ButtonOn : Button;
            Color old = s.normal.textColor;
            if (!enabled) s.normal.textColor = Ink3;
            GUI.Label(r, text, s);
            s.normal.textColor = old;
            return enabled && GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        // ---- Textures ---------------------------------------------------------------------------------

        static Font OsFont(params string[] names)
        {
            try
            {
                var installed = new HashSet<string>(Font.GetOSInstalledFontNames());
                string[] have = names.Where(installed.Contains).ToArray();
                if (have.Length > 0)
                {
                    Font f = Font.CreateDynamicFontFromOSFont(have, 14);
                    if (f != null) { f.hideFlags = HideFlags.HideAndDontSave; return f; }
                }
            }
            catch (Exception e) { Debug.LogWarning(ObservatoryConfig.Log + "System fonts unavailable: " + e.Message); }
            return Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        static Texture2D IconFile(string path)
        {
            string file = System.IO.Path.Combine(KSPUtil.ApplicationRootPath, "GameData/PhilsObservatory/" + path);
            try
            {
                if (!System.IO.File.Exists(file)) return null;
                var t = new Texture2D(2, 2, TextureFormat.ARGB32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
                if (ImageConversion.LoadImage(t, System.IO.File.ReadAllBytes(file), false)) return t;
            }
            catch (Exception e) { Debug.LogWarning(ObservatoryConfig.Log + "Couldn't read " + path + ": " + e.Message); }
            return null;
        }

        public static Texture2D ToolbarIcon => Icon;

        static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        static Texture2D Make(int w, int h, Func<int, int, Color> pixel)
        {
            var t = new Texture2D(w, h, TextureFormat.ARGB32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) px[y * w + x] = pixel(x, y);
            t.SetPixels(px);
            t.Apply(false, true);
            return t;
        }

        static Texture2D Glyph(int size, Func<Vector2, float> distance)
        {
            float pixel = 2f / size;
            return Make(size, size, (x, y) =>
            {
                var p = new Vector2((x + 0.5f) * pixel - 1, (y + 0.5f) * pixel - 1);
                return new Color(1, 1, 1, Mathf.Clamp01(0.5f - distance(p) / pixel));
            });
        }

        // A white sphere lit from the top left, its edge softened by `soft` (0 sharp .. 0.6 very blurry).
        static Texture2D Sphere(int size, float soft)
        {
            float pixel = 2f / size;
            return Make(size, size, (x, y) =>
            {
                var p = new Vector2((x + 0.5f) * pixel - 1, (y + 0.5f) * pixel - 1);
                float r = 0.82f - soft * 0.35f;
                float d = p.magnitude - r;
                float a = Mathf.Clamp01(0.5f - d / Mathf.Max(pixel, soft * 0.9f));
                float light = Mathf.Clamp01(1.05f - (p - new Vector2(-0.3f, 0.35f)).magnitude * 0.6f);
                float v = Mathf.Lerp(0.55f, 1f, light);
                return new Color(v, v, v, a);
            });
        }

        // A rounded box texture with a 1-pixel edge, for nine-slicing as a GUIStyle background.
        static Texture2D Rounded(Color fill, Color edge, int radius)
        {
            int size = 2 * radius + 3;
            return Make(size, size, (x, y) =>
            {
                float half = size / 2f;
                float qx = Mathf.Abs(x + 0.5f - half) - (half - radius), qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
                float d = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
                Color c = Color.Lerp(fill, edge, Mathf.Clamp01(d + 1.5f));
                c.a *= Mathf.Clamp01(0.5f - d);
                return c;
            });
        }

        static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

        static float Box(Vector2 p, Vector2 c, float hx, float hy, float r)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x - c.x) - (hx - r), Mathf.Abs(p.y - c.y) - (hy - r));
            return new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - r;
        }

        static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + t * ab)).magnitude;
        }
    }
}
