using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PhilsObservatory
{
    // How a body under 90% looks, drawn by Phil's Observatory itself. KSP draws a far-away body as a "scaled" sphere
    // (the one seen in the map, the Tracking Station and the sky). Below step 6 that sphere gets a material of ours,
    // with a small blurred copy of the body's own colour map:
    //   1  0%       a dark grey blur
    //   2  1-29%    a grey blur, 32 pixels tall
    //   3  30-49%   grey, 64 pixels
    //   4  50-69%   colour, 128 pixels
    //   5  70-89%   colour, 256 pixels
    //   6  90%+, or visited, or known: the body's own material, untouched
    // Why a material of our own: other mods own the body's material and keep putting theirs back. Parallax Continued
    // sets its material again at each scene start and reloads its textures when the body grows on screen, and
    // Kopernicus' on-demand loader writes the full colour map onto whatever material the body has. (ProgressiveCBMaps
    // only blurs the stock texture slot, so under Parallax a 10% Minmus showed sharp: play-test 12-02.)
    // So every frame Keep() compares references only (our material in its slot, our texture on it) and puts ours back;
    // nothing is allocated and no texture is made there. Making textures and copying colour maps happens in Set(),
    // which the scenario calls every 3 seconds.
    // The blurred copy comes from the body's colour map (Parallax's _ColorMap, else _MainTex) once one is loaded;
    // until then the body is a plain ball of its colour from PhilsObservatory.cfg.
    public static class BodyLook
    {
        const string MatName = "PhilsObservatory blur ";   // a clone of our material keeps this at the start of its name
        const int BaseH = 256;                              // our copy of a colour map: at most 512 x 256
        static readonly int[] StepH = { 0, 16, 32, 64, 128, 256 };
        static readonly int MainTex = Shader.PropertyToID("_MainTex"), BumpMap = Shader.PropertyToID("_BumpMap"),
            ColorMap = Shader.PropertyToID("_ColorMap"), ColorId = Shader.PropertyToID("_Color");

        class State
        {
            public CelestialBody Body;
            public Renderer R;
            public int Step = 6;                // wanted
            public Material Original, Mine;     // the body's own surface material; ours
            public bool MineHasBump;
            public Texture2D Tex;               // on ours
            public int TexStep;
            public bool TexFromMap;
            public Texture Pending;             // a full colour map another mod wrote onto ours: copied at the next Set()
            public Color32[] Base;              // our copy of the body's colour map
            public int BaseW, BaseHt;
            public Texture Tried;               // a colour map already tried: not tried again
            public bool Logged, Done;           // Done: back to the body's own material, nothing to watch
            public bool Broken;                 // drawing it failed: left to KSP for the rest of the session
        }

        static readonly Dictionary<CelestialBody, State> states = new Dictionary<CelestialBody, State>();
        static readonly List<Material> mats = new List<Material>();
        static Shader shader;

        // For the in-game check's cost comparison only: while true nothing is drawn or kept.
        public static bool Paused;

        // What a body should look like now (1-6): textures made or changed here, then put in place.
        public static void Set(CelestialBody b, int step)
        {
            if (Paused || b == null || b.scaledBody == null) return;
            if (!states.TryGetValue(b, out State s))
            {
                if (step >= 6) return;
                s = new State { Body = b };
                states[b] = s;
            }
            if (s.Broken) step = 6;
            if (s.Step != step) { Debug.Log(ObservatoryConfig.Log + $"{b.name} drawn at step {step}"); s.Done = false; }
            s.Step = step;
            try
            {
                if (s.R == null) s.R = b.scaledBody.GetComponent<MeshRenderer>();
                if (s.R == null) return;
                if (step >= 6) { Restore(s); return; }
                if (s.Mine == null)
                {
                    s.Mine = NewMaterial(b);
                    if (s.Mine == null) return;
                    s.MineHasBump = s.Mine.HasProperty(BumpMap);
                }
                Learn(s);
                Capture(s, s.Pending);
                s.Pending = null;
                if (s.Base == null && s.Original != null) Capture(s, ColourMapOf(s.Original));
                MakeTexture(s);
                Keep(s);
                if (!s.Logged)
                {
                    s.Logged = true;
                    Debug.Log(ObservatoryConfig.Log + $"{b.name}: drawn with our material over '{s.Original?.shader?.name}'");
                }
            }
            catch (Exception e) { Fail(s, e); }
        }

        // Every frame (the scenario's LateUpdate): our material and texture back where another mod replaced them.
        public static void Keep()
        {
            if (Paused) return;
            foreach (State s in states.Values) Keep(s);
        }

        // Every body back as KSP and its other mods draw it, and our textures freed.
        public static void ShowAll()
        {
            var gone = new List<CelestialBody>();
            foreach (State s in states.Values)
            {
                s.Step = 6; s.Done = false;
                Restore(s);
                if (!InUse(s))
                {
                    if (s.Mine != null) UnityEngine.Object.Destroy(s.Mine);
                    if (s.Tex != null) UnityEngine.Object.Destroy(s.Tex);
                    gone.Add(s.Body);
                }
            }
            foreach (CelestialBody b in gone) states.Remove(b);
        }

        // For the in-game check: the step the body is drawn at now (6 = its own material), and whether its picture
        // came from its colour map (false = the plain-colour stand-in).
        public static int DrawnStep(CelestialBody b) => b != null && states.TryGetValue(b, out State s) && InUse(s) ? s.Step : 6;
        public static bool FromMap(CelestialBody b) => b != null && states.TryGetValue(b, out State s) && s.TexFromMap;
        public static string OwnShader(CelestialBody b) => b != null && states.TryGetValue(b, out State s) ? s.Original?.shader?.name ?? "" : "";
        public static string Info(CelestialBody b) => b == null || !states.TryGetValue(b, out State s) ? "drawn by KSP (never by us)"
            : $"step {s.Step}, ours in place: {InUse(s)}, picture from {(s.TexFromMap ? "its colour map" : "its plain colour")}, its own shader '{s.Original?.shader?.name}'";

        static bool IsMine(Material m, State s) => m != null && (m == s.Mine || m.name.StartsWith(MatName, StringComparison.Ordinal));

        static bool InUse(State s)
        {
            if (s.R == null || s.Mine == null) return false;
            mats.Clear();
            s.R.GetSharedMaterials(mats);
            int i = SurfaceIndex(s);
            return i >= 0 && IsMine(mats[i], s);
        }

        // The body's surface material: the first that isn't Scatterer's or EVE's (the same rule Parallax uses).
        // Ours (the usual case) is found by reference, without reading names.
        static int SurfaceIndex(State s)
        {
            for (int i = 0; i < mats.Count; i++)
            {
                Material m = mats[i];
                if (m == null || m == s.Mine) return i;
                string n = m.name;
                if (!n.Contains("Scatterer/") && !n.Contains("Eve/")) return i;
            }
            return mats.Count > 0 ? 0 : -1;
        }

        // The frame check: references only. When something else is in our slot it's the body's own material (a mod
        // put it back) unless it's a copy of ours; ours goes back. A full texture written onto ours is noted for the
        // next Set() to copy, and ours goes back.
        static void Keep(State s)
        {
            if (s.Done || s.Step >= 6 || s.Mine == null || s.Tex == null || s.R == null) return;
            try
            {
                mats.Clear();
                s.R.GetSharedMaterials(mats);
                int i = SurfaceIndex(s);
                if (i < 0) return;
                Material cur = mats[i];
                if (cur != s.Mine)
                {
                    if (cur != null && !IsMine(cur, s)) s.Original = cur;
                    Put(s, i, s.Mine);
                }
                Texture t = s.Mine.GetTexture(MainTex);
                if (t != s.Tex)
                {
                    if (t != null) s.Pending = t;
                    s.Mine.SetTexture(MainTex, s.Tex);
                }
                if (s.MineHasBump && s.Mine.GetTexture(BumpMap) != null) s.Mine.SetTexture(BumpMap, null);
            }
            catch (Exception e) { Fail(s, e); }
        }

        // The body's own material: whatever is in the surface slot that isn't ours (first time, or a mod put it back).
        static void Learn(State s)
        {
            mats.Clear();
            s.R.GetSharedMaterials(mats);
            int i = SurfaceIndex(s);
            if (i >= 0 && mats[i] != null && mats[i] != s.Mine && !IsMine(mats[i], s)) s.Original = mats[i];
        }

        // The body's own material back in its slot.
        static void Restore(State s)
        {
            if (s.Done) return;
            try
            {
                if (s.R == null) { s.Done = true; return; }
                mats.Clear();
                s.R.GetSharedMaterials(mats);
                int i = SurfaceIndex(s);
                if (i >= 0 && IsMine(mats[i], s) && s.Original != null) Put(s, i, s.Original);
                s.Done = true;
            }
            catch (Exception e) { Fail(s, e); }
        }

        static void Fail(State s, Exception e)
        {
            if (!s.Broken) Debug.LogWarning(ObservatoryConfig.Log + $"Drawing {s.Body?.name} failed, left to KSP: {e}");
            bool again = s.Broken;
            s.Step = 6; s.Broken = true;
            if (again) { s.Done = true; return; }   // failing while putting the body's own back: stop trying
            s.Done = false;
            Restore(s);
        }

        static void Put(State s, int i, Material m)
        {
            Material[] arr = mats.ToArray();
            arr[i] = m;
            s.R.sharedMaterials = arr;
        }

        static Texture ColourMapOf(Material m)
        {
            if (m == null) return null;
            if (m.HasProperty(ColorMap) && m.GetTexture(ColorMap) != null) return m.GetTexture(ColorMap);
            return m.HasProperty(MainTex) ? m.GetTexture(MainTex) : null;
        }

        static Material NewMaterial(CelestialBody b)
        {
            if (shader == null) shader = Shader.Find("Terrain/Scaled Planet (Simple)") ?? Shader.Find("Legacy Shaders/Diffuse") ?? Shader.Find("Diffuse");
            if (shader == null) { Debug.LogWarning(ObservatoryConfig.Log + "No planet shader found: bodies drawn by KSP as they are"); return null; }
            var m = new Material(shader) { name = MatName + b.name };
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, Color.white);
            if (m.HasProperty("_SpecColor")) m.SetColor("_SpecColor", Color.black);
            if (m.HasProperty("_Shininess")) m.SetFloat("_Shininess", 0.01f);
            return m;
        }

        // A copy of the body's colour map, at most 512 x 256, halved step by step on the graphics card (each halving
        // averages 2 x 2 pixels, so the small copy is a true blur, not a sample).
        static void Capture(State s, Texture src)
        {
            if (s.Base != null || src == null || src == s.Tried || src.height < 64 || src.dimension != TextureDimension.Tex2D) return;
            s.Tried = src;
            RenderTexture prev = RenderTexture.active;
            RenderTexture cur = null;
            try
            {
                int h = src.height, w = h * 2;
                Texture from = src;
                do
                {
                    h = Math.Max(BaseH, h / 2); w = h * 2;
                    if (from != src && h >= from.height) break;
                    RenderTexture next = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
                    next.filterMode = FilterMode.Bilinear;
                    Graphics.Blit(from, next);
                    if (cur != null) RenderTexture.ReleaseTemporary(cur);
                    cur = next; from = next;
                } while (h > BaseH);
                RenderTexture.active = cur;
                var t = new Texture2D(cur.width, cur.height, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(0, 0, cur.width, cur.height), 0, 0, false);
                t.Apply(false);
                s.Base = t.GetPixels32(); s.BaseW = t.width; s.BaseHt = t.height;
                UnityEngine.Object.Destroy(t);
                Debug.Log(ObservatoryConfig.Log + $"{s.Body.name}: blurred copy made from its {src.width}x{src.height} colour map");
            }
            catch (Exception e) { Debug.LogWarning(ObservatoryConfig.Log + $"Couldn't copy {s.Body.name}'s colour map: {e.Message}"); }
            finally
            {
                RenderTexture.active = prev;
                if (cur != null) RenderTexture.ReleaseTemporary(cur);
            }
        }

        static void MakeTexture(State s)
        {
            bool fromMap = s.Base != null;
            if (s.Tex != null && s.TexStep == s.Step && s.TexFromMap == fromMap) return;
            int h = StepH[Mathf.Clamp(s.Step, 1, 5)], w = h * 2;
            var px = new Color32[w * h];
            if (fromMap)
            {
                // Box average of our copy down to w x h.
                int fx = Math.Max(1, s.BaseW / w), fy = Math.Max(1, s.BaseHt / h);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int r = 0, g = 0, bl = 0, n = 0;
                        int sx0 = x * s.BaseW / w, sy0 = y * s.BaseHt / h;
                        for (int yy = 0; yy < fy; yy++)
                            for (int xx = 0; xx < fx; xx++)
                            {
                                Color32 c = s.Base[Math.Min(s.BaseHt - 1, sy0 + yy) * s.BaseW + Math.Min(s.BaseW - 1, sx0 + xx)];
                                r += c.r; g += c.g; bl += c.b; n++;
                            }
                        px[y * w + x] = Tone(new Color32((byte)(r / n), (byte)(g / n), (byte)(bl / n), 255), s.Step);
                    }
            }
            else
            {
                Color32 c = Tone(ObservatoryConfig.ColorFor(s.Body), s.Step);
                for (int i = 0; i < px.Length; i++) px[i] = c;
            }
            if (s.Tex != null) UnityEngine.Object.Destroy(s.Tex);
            s.Tex = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                name = MatName + s.Body.name + " " + s.Step, wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear
            };
            s.Tex.SetPixels32(px);
            s.Tex.Apply(true, true);
            s.TexStep = s.Step; s.TexFromMap = fromMap;
        }

        // Steps 1-3 in grey; step 1 dark.
        static Color32 Tone(Color32 c, int step)
        {
            if (step > 3) return c;
            float g = (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) * (step == 1 ? 0.35f : 1f);
            byte v = (byte)Mathf.Clamp(g, 0, 255);
            return new Color32(v, v, v, 255);
        }
    }
}
