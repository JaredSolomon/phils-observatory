using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PhilsObservatory
{
    // KSP's own window look: the window, button, box, toggle and scrollbar graphics come from the game's
    // skin, so a theme that swaps those textures (HUDReplacer with ZTheme, say) changes these windows too.
    // This file is the same in Phil's Observatory and Phil's Hangar; each mod's own styles are in Look.cs.
    static partial class Look
    {
        // The text colors in KSP's own skin: green labels and titles, white values, pale blue buttons.
        public static readonly Color Ink = Hex(0xe6e6e6), Ink2 = Hex(0xb7fe00), Ink3 = Hex(0xb1b1b1),
            Accent = Hex(0xb7fe00), Good = Hex(0xb7fe00), Warn = Hex(0xfdcf00), ButtonInk = Hex(0xd4f4fd), ButtonOnInk = Color.white, Bad = Hex(0xff8a7a), Line = new Color(1, 1, 1, 0.14f);

        public static GUISkin Skin { get; private set; }
        static Font font;
        static GUIStyle stockButton, stockOn, stockBox;

        static void InitSkin()
        {
            GUISkin ksp = HighLogic.Skin;
            font = ksp.font;    // the one every ordinary mod window is in
            Skin = UnityEngine.Object.Instantiate(ksp);
            Skin.hideFlags = HideFlags.HideAndDontSave;
            Skin.font = font;
            Skin.scrollView = new GUIStyle();
            Skin.verticalScrollbar.fixedWidth = 14;
            Skin.verticalScrollbar.margin = new RectOffset(2, 0, 0, 0);
            Skin.verticalScrollbarThumb.fixedWidth = 14;

            stockBox = new GUIStyle { border = ksp.box.border, normal = { background = ksp.box.normal.background } };
            stockButton = new GUIStyle(ksp.button) { padding = new RectOffset(8, 8, 0, 0), margin = new RectOffset(2, 2, 2, 2), fixedHeight = 0, fixedWidth = 0, richText = true };
            stockOn = new GUIStyle(stockButton);
            Texture2D down = ksp.button.active.background ?? ksp.button.onNormal.background ?? ksp.button.normal.background;
            stockOn.normal.background = stockOn.hover.background = stockOn.active.background = down;
        }

        static GUIStyle WindowStyle()
        {
            GUIStyle w = HighLogic.Skin.window;
            var s = new GUIStyle { border = w.border, padding = new RectOffset(0, 0, 0, 0) };
            s.normal.background = s.onNormal.background = Darkened(w.normal.background);
            return s;
        }

        // KSP's window graphic is see-through; the same graphic over a dark sheet keeps the text readable.
        static Texture2D Darkened(Texture2D t)
        {
            Color back = Hex(0x1b1d22);
            back.a = 0.55f;
            if (t == null) return Round(back, Line, 6);
            RenderTexture rt = RenderTexture.GetTemporary(t.width, t.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB), was = RenderTexture.active;
            Graphics.Blit(t, rt);
            RenderTexture.active = rt;
            var read = new Texture2D(t.width, t.height, TextureFormat.ARGB32, false);
            read.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0);
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);
            Color[] px = read.GetPixels();
            UnityEngine.Object.Destroy(read);
            float most = Mathf.Max(0.01f, px.Max(p => p.a));
            return Make(t.width, t.height, (x, y) =>
            {
                Color c = px[y * t.width + x];
                float under = back.a * Mathf.Clamp01(c.a / most), a = c.a + under * (1 - c.a);     // nothing behind its clear corners
                if (a <= 0) return Color.clear;
                Color r = (c * c.a + back * (under * (1 - c.a))) / a;
                r.a = a;
                return r;
            });
        }

        // Sizes are given as they'd look in most fonts; KSP's Calibri is small for its size, so it's drawn at KSP's own 16.
        static GUIStyle Words(GUIStyle s, int size, Color c, FontStyle style = FontStyle.Normal, TextAnchor align = TextAnchor.MiddleCenter)
        {
            size = size <= 11 ? 14 : size <= 16 ? 16 : size + 2;
            s = new GUIStyle(s) { font = font, fontSize = size, fontStyle = style, alignment = align, richText = true };
            s.normal.textColor = s.hover.textColor = s.active.textColor = s.focused.textColor = s.onNormal.textColor = s.onHover.textColor = c;
            return s;
        }

        // KSP's button, or the same held down.
        static GUIStyle KspButton(int size, bool on = false, Color? ink = null) =>
            Words(on ? stockOn : stockButton, size, ink ?? (on ? ButtonOnInk : ButtonInk), FontStyle.Bold);

        static GUIStyle KspBox(RectOffset padding) => new GUIStyle(stockBox) { padding = padding };

        public static string Html(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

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

        // A rounded rectangle with a 1-pixel border, for nine-slicing (border = radius + 1).
        static Texture2D Round(Color fill, Color border, int radius)
        {
            int size = 2 * radius + 3;
            float half = size / 2f;
            return Make(size, size, (x, y) =>
            {
                float qx = Mathf.Abs(x + 0.5f - half) - (half - radius), qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
                float d = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
                Color c = Color.Lerp(fill, border, Mathf.Clamp01(d + 1.5f));
                c.a *= Mathf.Clamp01(0.5f - d);
                return c;
            });
        }
    }
}
