using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PhilsObservatory
{
    // The Observatory's own styles and pictures, on KSP's own graphics (Skin.cs).
    static partial class Look
    {
        public static readonly Color Data = Hex(0x6cb8ff), Dark = new Color(0, 0, 0, 0.6f);

        public static string Paint(string text, Color c) => $"<color={Html(c)}>{text}</color>";

        public static Texture2D Icon, Lock, Cross, Ring;
        public static readonly Texture2D[] Disk = new Texture2D[7];   // by ProgressiveCBMaps detail level 2..6 (0,1 unused)
        public static GUIStyle Window, Title, Text, TextInk, Small, SmallLine, SmallRight, Faint, Heading, Big, Num, NumRight, Button, ButtonOn, ButtonOff, Close, Card, Center;

        static bool ready;

        public static void Init()
        {
            if (ready && Skin != null) return;
            ready = true;
            InitSkin();

            Icon = IconFile("Textures/ToolbarIcon.png") ?? Glyph(76, p => Circle(p, Vector2.zero, 0.6f));
            Lock = Glyph(32, p => Mathf.Min(RoundBox(p, new Vector2(0, -0.25f), 0.55f, 0.42f, 0.1f),
                                             Mathf.Max(Mathf.Abs(Circle(p, new Vector2(0, 0.25f), 0.34f)) - 0.1f, -p.y + 0.2f)));
            Cross = Glyph(32, p => Mathf.Min(Segment(p, new Vector2(-0.6f, -0.6f), new Vector2(0.6f, 0.6f)),
                                              Segment(p, new Vector2(-0.6f, 0.6f), new Vector2(0.6f, -0.6f))) - 0.12f);
            Ring = Glyph(48, p => Mathf.Abs(Circle(p, Vector2.zero, 0.85f)) - 0.05f);
            // Body dots: a lit sphere, sharper as more of the survey is home.
            float[] soft = { 0, 0, 0.55f, 0.38f, 0.24f, 0.12f, 0.03f };
            for (int i = 2; i <= 6; i++) Disk[i] = Sphere(64, soft[i]);

            Window = WindowStyle();
            Title = Style(16, Accent, FontStyle.Bold); Title.alignment = TextAnchor.MiddleCenter;
            Text = Style(13, Ink2, wrap: true);
            TextInk = Style(13, Ink, wrap: true);
            Small = Style(12, Ink3, wrap: true);
            SmallLine = Style(12, Ink3); SmallLine.clipping = TextClipping.Clip;
            SmallRight = Style(12, Ink2); SmallRight.alignment = TextAnchor.MiddleRight;
            Faint = Style(12, Ink2, wrap: true);
            Heading = Style(13, Accent, FontStyle.Bold);
            Big = Style(20, Ink, FontStyle.Bold);
            Num = Style(13, Ink2);
            NumRight = Style(13, Ink2); NumRight.alignment = TextAnchor.MiddleRight;
            Center = Style(13, Ink2, wrap: true); Center.alignment = TextAnchor.MiddleCenter;
            Button = KspButton(13);
            ButtonOn = KspButton(13, on: true);
            ButtonOff = KspButton(13, ink: Ink3);
            Close = KspButton(15);
            Close.padding = new RectOffset(0, 0, 0, 2);
            Card = KspBox(new RectOffset(0, 0, 0, 0));
        }

        static GUIStyle Style(int size, Color c, FontStyle fs = FontStyle.Normal, bool wrap = false) =>
            Words(new GUIStyle { wordWrap = wrap, clipping = TextClipping.Overflow }, size, c, fs, TextAnchor.MiddleLeft);

        // ---- Drawing helpers (inside OnGUI) ----------------------------------------------------------

        public static void Fill(Rect r, Color c, float radius = 0) =>
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c, 0, radius);

        // KSP's sunken box, with nothing in it.
        public static void Box(Rect r)
        {
            if (Event.current.type == EventType.Repaint) Card.Draw(r, false, false, false, false);
        }

        // Scrolls up and down only.
        public static Vector2 Scroll(Rect area, Vector2 at, Rect inside) =>
            GUI.BeginScrollView(area, at, inside, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);

        // The chosen row: a green wash.
        public static void Chosen(Rect r) => Fill(r, new Color(Accent.r, Accent.g, Accent.b, 0.14f), 4);

        public static void Picture(Rect r, Texture t, Color c) =>
            GUI.DrawTexture(r, t, ScaleMode.ScaleToFit, true, 0, c, 0, 0);

        // A short note in color, ending at `right`.
        public static void Note(float right, float y, string text, Color ink) =>
            GUI.Label(new Rect(right - 260, y, 260, 20), Paint(text, ink), SmallRight);

        public static void Dot(Rect r, CelestialBody b, int detail, bool locked)
        {
            if (locked || detail <= 1)
            {
                Picture(r, Ring, Ink3);
                if (locked) Picture(new Rect(r.center.x - r.width * 0.25f, r.center.y - r.height * 0.25f, r.width * 0.5f, r.height * 0.5f), Lock, Ink3);
                else GUI.Label(r, Paint("?", Ink3), Center);
                return;
            }
            Picture(r, Disk[Mathf.Clamp(detail, 2, 6)], ObservatoryConfig.ColorFor(b));
        }

        // One of KSP's buttons. Returns true when clicked.
        public static bool Btn(Rect r, string text, bool on = false, bool enabled = true) =>
            GUI.Button(r, text, !enabled ? ButtonOff : on ? ButtonOn : Button) && enabled;

        // ---- Textures ---------------------------------------------------------------------------------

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

        static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

        static float RoundBox(Vector2 p, Vector2 c, float hx, float hy, float r)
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
