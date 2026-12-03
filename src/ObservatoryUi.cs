using System;
using System.Collections.Generic;
using System.Linq;
using KSP.UI.Screens;
using UnityEngine;

namespace PhilsObservatory
{
    // The toolbar button and its window (Bodies, Telescopes, How it works), and the target picker a
    // telescope's "Choose target…" opens. At the Space Center, in the Tracking Station and in flight.
    [KSPAddon(KSPAddon.Startup.AllGameScenes, false)]
    public class ObservatoryUi : MonoBehaviour
    {
        const string LockId = "PhilsObservatoryWindow";
        const float W = 650, H = 600, PW = 760, PH = 520, ListW = 250;

        static ObservatoryUi instance;
        static bool windowOpen;
        static Rect winRect = new Rect(-1, 80, W, H), pickRect = new Rect(-1, 120, PW, PH);
        static ModuleObservatoryTelescope pickerFor;
        static string selected;
        static int tab;

        ApplicationLauncherButton button;
        Vector2 listScroll, detailScroll, scopeScroll, helpScroll, pickScroll;
        List<Scope> scopes = new List<Scope>();
        float scopesAt = -10;
        bool locked;

        public static void OpenPicker(ModuleObservatoryTelescope m)
        {
            pickerFor = m;
            if (instance == null) Debug.LogWarning(ObservatoryConfig.Log + "Picker asked for with no window object");
        }

        public static bool WindowOpen => windowOpen;

        void Start()
        {
            GameScenes s = HighLogic.LoadedScene;
            if (s != GameScenes.SPACECENTER && s != GameScenes.TRACKSTATION && s != GameScenes.FLIGHT) { Destroy(this); return; }
            instance = this;
            ObservatoryConfig.Load();
            GameEvents.onGUIApplicationLauncherReady.Add(AddButton);
            GameEvents.onGUIApplicationLauncherDestroyed.Add(RemoveButton);
            if (ApplicationLauncher.Ready) AddButton();
            if (selected == null) selected = ObservatoryConfig.Order.FirstOrDefault();
        }

        void OnDestroy()
        {
            GameEvents.onGUIApplicationLauncherReady.Remove(AddButton);
            GameEvents.onGUIApplicationLauncherDestroyed.Remove(RemoveButton);
            RemoveButton();
            Unlock();
            pickerFor = null;
            if (instance == this) instance = null;
        }

        void AddButton()
        {
            if (button != null || ApplicationLauncher.Instance == null) return;
            Look.Init();
            button = ApplicationLauncher.Instance.AddModApplication(() => windowOpen = true, () => windowOpen = false, null, null, null, null,
                ApplicationLauncher.AppScenes.SPACECENTER | ApplicationLauncher.AppScenes.TRACKSTATION | ApplicationLauncher.AppScenes.FLIGHT | ApplicationLauncher.AppScenes.MAPVIEW,
                Look.ToolbarIcon);
            if (windowOpen) button.SetTrue(false);
        }

        void RemoveButton()
        {
            if (button != null && ApplicationLauncher.Instance != null) ApplicationLauncher.Instance.RemoveModApplication(button);
            button = null;
        }

        public void SetWindow(bool open)
        {
            windowOpen = open;
            if (button != null) { if (open) button.SetTrue(false); else button.SetFalse(false); }
        }

        public static ObservatoryUi Instance => instance;
        public static void Select(string body) { selected = body; tab = 0; }
        public static void ShowTab(int t) => tab = Mathf.Clamp(t, 0, 2);
        public static void ClosePicker() => pickerFor = null;
        public static bool PickerOpen => pickerFor != null;

        // ---- Telescopes in the game ----------------------------------------------------------------

        public class Scope
        {
            public string Vessel, Part, Target, Status;
            public double Days, Used, Capacity;
            public bool Unlimited, Linked, NeedsVisit;
            public double LinkRate;   // the ship's link to KSC, MB/s (Kerbalism's figure)
            public double SendRate;   // of the target's survey, being sent now, MB/s
            public double Waiting;    // of the target's survey, on the ship's drives, MB
            public ModuleObservatoryTelescope Module;
            public CelestialBody TargetBody => string.IsNullOrEmpty(Target) ? null : FlightGlobals.GetBodyByName(Target);
            public bool Working => Status == PhilsObservatory.Status.Observing || Status == PhilsObservatory.Status.DriveFull || Status == PhilsObservatory.Status.NoPower;
        }

        public static List<Scope> Gather()
        {
            var list = new List<Scope>();
            if (FlightGlobals.Vessels == null) return list;
            var sending = new Dictionary<KERBALISM.SubjectData, double>();
            var waiting = new Dictionary<KERBALISM.SubjectData, double>();
            foreach (Vessel v in FlightGlobals.Vessels)
            {
                if (v == null) continue;
                double used = 0, cap = 0, linkRate = 0;
                bool unlimited = false, linked = false;
                sending.Clear(); waiting.Clear();
                try
                {
                    // Kerbalism counts a drive below 0 as unlimited (and its free space as the largest number there is).
                    // Each file on a drive carries the rate Kerbalism is sending it at now.
                    foreach (KERBALISM.Drive d in KERBALISM.Drive.GetDrives(v, true))
                    {
                        used += d.FilesSize();
                        if (d.dataCapacity < 0) unlimited = true; else cap += d.dataCapacity;
                        foreach (KERBALISM.File f in d.files.Values)
                        {
                            if (f?.subjectData == null) continue;
                            sending.TryGetValue(f.subjectData, out double sr); sending[f.subjectData] = sr + f.transmitRate;
                            waiting.TryGetValue(f.subjectData, out double wt); waiting[f.subjectData] = wt + f.size;
                        }
                    }
                    linked = KERBALISM.API.VesselConnectionLinked(v);
                    linkRate = linked ? KERBALISM.API.VesselConnectionRate(v) : 0;
                }
                catch { }
                int first = list.Count;
                if (v.loaded)
                {
                    foreach (ModuleObservatoryTelescope m in v.FindPartModulesImplementing<ModuleObservatoryTelescope>())
                        list.Add(new Scope { Vessel = v.GetDisplayName(), Part = m.part.partInfo?.title ?? m.part.name, Target = m.target, Status = m.status, Days = m.daysAlone, Used = used, Capacity = cap, Unlimited = unlimited, Linked = linked, Module = m });
                }
                else if (v.protoVessel != null)
                {
                    foreach (ProtoPartSnapshot p in v.protoVessel.protoPartSnapshots)
                    {
                        var prefab = p.partInfo?.partPrefab?.FindModuleImplementing<ModuleObservatoryTelescope>();
                        if (prefab == null) continue;
                        // A ship saved before Phil's Observatory (a ResearchBodies TB-75M, now a PO-1) has no telescope
                        // data yet: KSP adds it the first time the ship is loaded.
                        ProtoPartModuleSnapshot pm = p.modules.FirstOrDefault(x => x.moduleName == nameof(ModuleObservatoryTelescope));
                        list.Add(new Scope
                        {
                            Vessel = v.GetDisplayName(), Part = p.partInfo?.title ?? p.partName, Target = pm?.moduleValues?.GetValue("target") ?? "",
                            Status = pm?.moduleValues?.GetValue("status") ?? PhilsObservatory.Status.Idle, Days = prefab.daysAlone, Used = used, Capacity = cap,
                            Unlimited = unlimited, Linked = linked, NeedsVisit = pm == null
                        });
                    }
                }
                for (int i = first; i < list.Count; i++)
                {
                    Scope s = list[i];
                    s.LinkRate = linkRate;
                    KERBALISM.SubjectData subject = Survey.Subject(s.TargetBody);
                    if (subject == null) continue;
                    sending.TryGetValue(subject, out s.SendRate);
                    waiting.TryGetValue(subject, out s.Waiting);
                }
            }
            return list;
        }

        // Combined survey speed in % per day of the telescopes working on a body.
        static double PercentPerDay(IEnumerable<Scope> on) => on.Sum(s => 100 / Math.Max(0.01, s.Days));

        static string Days(double d) => d >= 10 ? $"{d:0}" : $"{d:0.0}";

        // ---- Drawing -------------------------------------------------------------------------------

        void OnGUI()
        {
            bool showPicker = pickerFor != null && HighLogic.LoadedSceneIsFlight && pickerFor.vessel == FlightGlobals.ActiveVessel;
            if (pickerFor != null && !showPicker) pickerFor = null;
            if (!windowOpen && !showPicker) { Unlock(); return; }
            Look.Init();

            if (Time.realtimeSinceStartup - scopesAt > 1.5f) { scopes = Gather(); scopesAt = Time.realtimeSinceStartup; }

            float scale = Mathf.Max(0.5f, GameSettings.UI_SCALE);
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float sw = Screen.width / scale;
            float sh = Screen.height / scale;
            if (winRect.x < 0) winRect.x = sw - W - 70;
            if (pickRect.x < 0) pickRect.x = Mathf.Max(20, (sw - PW) / 2);
            winRect.x = Mathf.Clamp(winRect.x, 0, Mathf.Max(0, sw - W)); winRect.y = Mathf.Clamp(winRect.y, 0, Mathf.Max(0, sh - 60));
            pickRect.x = Mathf.Clamp(pickRect.x, 0, Mathf.Max(0, sw - PW)); pickRect.y = Mathf.Clamp(pickRect.y, 0, Mathf.Max(0, sh - 60));

            bool over = false;
            Vector2 mouse = Event.current.mousePosition;
            if (windowOpen)
            {
                winRect = GUI.Window(GetHashCode(), winRect, DrawWindow, GUIContent.none, Look.Window);
                over |= winRect.Contains(mouse);
            }
            if (showPicker)
            {
                pickRect = GUI.Window(GetHashCode() + 1, pickRect, DrawPicker, GUIContent.none, Look.Window);
                over |= pickRect.Contains(mouse);
            }
            GUI.matrix = old;

            if (over && !locked) { InputLockManager.SetControlLock(ControlTypes.All, LockId); locked = true; }
            else if (!over) Unlock();
        }

        void Unlock()
        {
            if (!locked) return;
            InputLockManager.RemoveControlLock(LockId);
            locked = false;
        }

        // Title bar: icon, name, a pill, close.
        bool Header(float w, string left, string bold, string pill)
        {
            Look.Fill(new Rect(0, 0, w, 46), Look.Panel2, 10);
            Look.Fill(new Rect(0, 30, w, 16), Look.Panel2);
            Look.Fill(new Rect(0, 46, w, 1), Look.Line);
            GUI.DrawTexture(new Rect(12, 9, 28, 28), Look.Icon, ScaleMode.ScaleToFit, true);
            GUI.Label(new Rect(48, 0, 400, 46), Look.Paint(left, Look.Ink3) + "<b>" + Look.Paint(bold, Look.Ink) + "</b>", Look.Title);
            float pw = Look.Pill.CalcSize(new GUIContent(pill)).x + 26;
            var pr = new Rect(w - 46 - pw, 12, pw, 22);
            Look.Fill(pr, Look.Panel3, 11);
            GUI.Label(pr, pill, Look.Pill);
            var x = new Rect(w - 40, 8, 30, 30);
            bool hover = x.Contains(Event.current.mousePosition);
            if (hover) Look.Fill(x, Look.Panel3, 6);
            Look.Picture(new Rect(x.x + 9, x.y + 9, 12, 12), Look.Cross, hover ? Look.Ink : Look.Ink2);
            bool close = GUI.Button(x, GUIContent.none, GUIStyle.none);
            GUI.DragWindow(new Rect(0, 0, w - 50, 46));
            return close;
        }

        void DrawWindow(int id)
        {
            int ts = ObservatoryConfig.TrackingLevel();
            if (Header(W, "Phil's ", "Observatory", "Tracking Station level " + ts)) { SetWindow(false); return; }

            // Tabs.
            string[] names = { "Bodies", "Telescopes  " + Look.Paint(scopes.Count.ToString(), Look.Ink3), "How it works" };
            float tx = 10;
            for (int i = 0; i < names.Length; i++)
            {
                float tw = Look.Tab.CalcSize(new GUIContent(names[i])).x + 24;
                var r = new Rect(tx, 47, tw, 40);
                GUI.Label(r, names[i], tab == i ? Look.TabOn : Look.Tab);
                if (tab == i) Look.Fill(new Rect(r.x, r.yMax - 2, r.width, 2), Look.Amber);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) tab = i;
                tx += tw + 2;
            }
            Look.Fill(new Rect(0, 87, W, 1), Look.Line);

            var area = new Rect(0, 88, W, H - 88);
            if (ObservatoryScenario.Instance == null || ObservatoryScenario.Instance.StandingDown)
            {
                GUI.Label(new Rect(20, 110, W - 40, 80), ObservatoryScenario.Instance == null
                    ? "Load a career save to see your bodies and telescopes."
                    : HighLogic.CurrentGame?.Mode == Game.Modes.SANDBOX ? "Sandbox: every body is known, so there's nothing to research."
                    : "ResearchBodies is still installed. Remove it and Phil's Observatory takes over.", Look.Text);
                return;
            }
            if (tab == 0) Bodies(area, ts);
            else if (tab == 1) Telescopes(area);
            else Help(area);
        }

        // ---- Bodies tab ----------------------------------------------------------------------------

        void Bodies(Rect area, int ts)
        {
            ObservatoryScenario sc = ObservatoryScenario.Instance;
            List<CelestialBody> bodies = ObservatoryConfig.StudyableBodies().ToList();
            CelestialBody sel = bodies.FirstOrDefault(b => b.name == selected) ?? bodies.FirstOrDefault();

            // The list.
            var listArea = new Rect(area.x, area.y, ListW, area.height);
            Look.Fill(new Rect(listArea.xMax, listArea.y, 1, listArea.height), Look.Line);
            float rowsH = 40 + bodies.Count * 42 + ObservatoryConfig.MaxLevel * 30 + 20;
            listScroll = GUI.BeginScrollView(listArea, listScroll, new Rect(0, 0, ListW - 16, rowsH));
            float y = 6;
            GUI.Label(new Rect(14, y, 200, 22), "KNOWN FROM THE START", Look.Eyebrow);
            y += 22;
            float kx = 14;
            foreach (string k in ObservatoryConfig.Known)
            {
                CelestialBody kb = FlightGlobals.GetBodyByName(k);
                if (kb == null) continue;
                Look.Picture(new Rect(kx, y + 4, 12, 12), Look.Disk[6], ObservatoryConfig.ColorFor(kb));
                kx += 15;
            }
            GUI.Label(new Rect(kx + 4, y, 200, 20), string.Join(" · ", ObservatoryConfig.Known.Select(k => ObservatoryConfig.Name(FlightGlobals.GetBodyByName(k))).Where(n => n != "").ToArray()), Look.Faint);
            y += 26;
            for (int lvl = 1; lvl <= ObservatoryConfig.MaxLevel; lvl++)
            {
                bool locked = lvl > ts;
                GUI.Label(new Rect(14, y + 6, 200, 22), "TRACKING STATION " + lvl, Look.Eyebrow);
                if (locked) GUI.Label(new Rect(ListW - 80, y + 6, 54, 22), Look.Paint("locked", Look.Ink3), Look.Small);
                y += 30;
                foreach (CelestialBody b in bodies.Where(b => ObservatoryConfig.LevelFor(b) == lvl))
                {
                    var r = new Rect(6, y, ListW - 28, 40);
                    bool cur = sel == b, hover = r.Contains(Event.current.mousePosition);
                    if (cur || hover) Look.Fill(r, Look.Panel3, 7);
                    if (cur) Look.Outline(r, Look.Wash(Look.Amber, 0.5f), 7);
                    double pct = Survey.PercentHome(b);
                    int shown = Survey.Shown(pct);
                    bool full = sc.IsFull(b);
                    Look.Dot(new Rect(r.x + 8, r.y + 9, 22, 22), b, Visibility.Detail(shown, full), locked);
                    GUI.Label(new Rect(r.x + 38, r.y + 4, 120, 22), Look.Paint(ObservatoryConfig.Name(b), locked ? Look.Ink3 : Look.Ink), Look.TextInk);
                    if (!locked)
                    {
                        Look.Fill(new Rect(r.x + 38, r.y + 28, 110, 3), Look.Line, 1.5f);
                        Look.Fill(new Rect(r.x + 38, r.y + 28, 110 * (float)(pct / 100), 3), Look.Amber, 1.5f);
                        int n = scopes.Count(s => s.Target == b.name && s.Working);
                        if (n > 0) Look.Chip(r.x + 154, r.y + 10, n.ToString(), Look.Data, Look.Wash(Look.Data, 0.2f));
                        GUI.Label(new Rect(r.xMax - 50, r.y, 42, 40), shown + "%", Look.NumRight);
                    }
                    if (GUI.Button(r, GUIContent.none, GUIStyle.none)) selected = b.name;
                    y += 42;
                }
            }
            GUI.EndScrollView();

            // The selected body.
            if (sel == null) return;
            var d = new Rect(area.x + ListW + 1, area.y, area.width - ListW - 1, area.height);
            detailScroll = GUI.BeginScrollView(d, detailScroll, new Rect(0, 0, d.width - 16, 620));
            Detail(d.width - 16, sel, ts);
            GUI.EndScrollView();
        }

        void Detail(float w, CelestialBody b, int ts)
        {
            ObservatoryScenario sc = ObservatoryScenario.Instance;
            bool locked = ObservatoryConfig.LevelFor(b) > ts, full = sc.IsFull(b);
            double pct = Survey.PercentHome(b), collected = Survey.PercentCollected(b);
            int shown = Survey.Shown(pct);
            float x = 18, y = 16;
            Look.Dot(new Rect(x, y, 52, 52), b, Visibility.Detail(shown, full), locked);
            GUI.Label(new Rect(x + 66, y + 2, 200, 30), ObservatoryConfig.Name(b), Look.Big);
            GUI.Label(new Rect(x + 66, y + 32, 200, 20), ObservatoryConfig.Kind(b), Look.Small);
            string chip; Color ci, cf;
            if (locked) { chip = "Needs level " + ObservatoryConfig.LevelFor(b); ci = Look.Ink3; cf = Look.Panel3; }
            else if (shown >= 100) { chip = "Complete"; ci = Look.Good; cf = Look.Wash(Look.Good); }
            else if (full) { chip = "Visited: fully on the map"; ci = Look.Good; cf = Look.Wash(Look.Good); }
            else if (shown >= 50) { chip = "Charted"; ci = Look.Good; cf = Look.Wash(Look.Good); }
            else if (shown >= 1) { chip = "Blurry, unnamed"; ci = Look.Amber; cf = Look.Wash(Look.Amber); }
            else { chip = "Dark, unnamed"; ci = Look.Ink2; cf = Look.Panel3; }
            Look.Chip(w - 12, y + 16, chip, ci, cf, right: true);
            y += 72;

            if (locked)
            {
                string same = string.Join(", ", ObservatoryConfig.StudyableBodies().Where(o => ObservatoryConfig.LevelFor(o) == ObservatoryConfig.LevelFor(b)).Select(ObservatoryConfig.Name).ToArray());
                var box = new Rect(x, y, w - 30, 92);
                Look.Outline(box, Look.Line2, 9);
                GUI.Label(new Rect(box.x + 14, box.y + 8, box.width - 28, box.height - 16),
                    $"<b>{Look.Paint("Needs Tracking Station level " + ObservatoryConfig.LevelFor(b) + ".", Look.Ink)}</b> Upgrade the Tracking Station at the Space Center and your telescopes can study {same}. Any telescope will do; bigger ones are faster.", Look.Text);
                y += 104;
                GUI.Label(new Rect(x, y, w - 30, 60), "You can still fly there. Entering its sphere of influence puts it fully on the map at once, and its science waits for telescope data.", Look.Faint);
                return;
            }

            // Survey at KSC.
            double size = Survey.SizeMB(b) / 1000, sci = Survey.ScienceHome(b), sciMax = Survey.ScienceMax(b);
            GUI.Label(new Rect(x, y, 300, 18), "SURVEY DATA AT KSC", Look.Eyebrow); y += 20;
            GUI.Label(new Rect(x, y, 90, 34), shown + "%", Look.Big);
            GUI.Label(new Rect(x + 86, y + 6, w - 120, 26), $"{pct / 100 * size:0.00} of {size:0.00} GB · {sci:0} of {sciMax:0} science", Look.Faint);
            y += 38;
            var bar = new Rect(x, y, w - 30, 10);
            Look.Fill(bar, Look.Line, 5);
            float inFlight = (float)Math.Max(0, collected - pct);
            Look.Fill(new Rect(bar.x, bar.y, bar.width * (float)(pct / 100), 10), Look.Amber, 5);
            if (inFlight > 0.05f) Look.Fill(new Rect(bar.x + bar.width * (float)(pct / 100), bar.y, bar.width * inFlight / 100, 10), Look.Wash(Look.Data, 0.75f), 0);
            y += 16;
            Look.Fill(new Rect(x, y + 5, 9, 9), Look.Amber, 2); GUI.Label(new Rect(x + 14, y, 80, 18), "At KSC", Look.Faint);
            Look.Fill(new Rect(x + 80, y + 5, 9, 9), Look.Data, 2);
            GUI.Label(new Rect(x + 94, y, w - 130, 18), $"Collected, not home yet ({inFlight / 100 * size * 1000:0} MB)", Look.Faint);
            y += 30;

            // Telescopes on it.
            GUI.Label(new Rect(x, y, 300, 18), "TELESCOPES ON " + ObservatoryConfig.Name(b).ToUpperInvariant(), Look.Eyebrow); y += 22;
            List<Scope> on = scopes.Where(s => s.Target == b.name && s.Status != Status.Idle).ToList();
            if (on.Count == 0)
            {
                GUI.Label(new Rect(x, y, w - 30, 40), shown >= 100 ? "None needed: the survey is complete." : $"None yet. Right-click a telescope in flight and choose {ObservatoryConfig.Name(b)} as its target.", Look.Faint);
                y += 44;
            }
            else
            {
                foreach (Scope s in on)
                {
                    var r = new Rect(x, y, w - 30, 40);
                    Look.Fill(r, Look.Panel2, 7);
                    GUI.Label(new Rect(r.x + 10, r.y + 3, r.width - 200, 20), Look.Paint(s.Vessel, Look.Ink), Look.TextInk);
                    GUI.Label(new Rect(r.x + 10, r.y + 20, r.width - 200, 18), $"{s.Part} · {s.Days:0.#} days alone", Look.Small);
                    StatusChip(r.xMax - 8, r.y + 10, s.Status, b, true, s.Linked);
                    y += 44;
                }
                List<Scope> working = on.Where(s => s.Working).ToList();
                double rate = PercentPerDay(working);
                if (rate > 0 && shown < 100)
                    GUI.Label(new Rect(x, y, w - 30, 40), $"Together they survey {ObservatoryConfig.Name(b)} in {Days(100 / rate)} days. <b>{Look.Paint("About " + Days((100 - pct) / rate) + " days left", Look.Ink)}</b> at their pace; the antennas are usually slower.", Look.Faint);
                y += 42;
            }

            // The map steps.
            GUI.Label(new Rect(x, y, 300, 18), "WHAT THE MAP SHOWS", Look.Eyebrow); y += 22;
            (int at, string what)[] steps =
            {
                (0, "A dark shape only: no name, icon or orbit line"), (1, "A blurry picture, still unnamed"), (30, "A little sharper"),
                (50, "Its name and orbit line, and you can target it"), (70, "Sharper"), (90, "Full detail"), (100, "Survey complete: all its science paid")
            };
            int cur = 0;
            for (int i = 0; i < steps.Length; i++) if (shown >= steps[i].at && (steps[i].at > 0 || shown == 0)) cur = i;
            for (int i = 0; i < steps.Length; i++)
            {
                var r = new Rect(x, y, w - 30, 22);
                if (i == cur) Look.Fill(r, Look.Wash(Look.Amber), 5);
                Color c = i == cur ? Look.Ink : i < cur ? Look.Ink2 : Look.Ink3;
                GUI.Label(new Rect(r.x + 8, r.y, 44, 22), Look.Paint(steps[i].at + "%", i == cur ? Look.Amber : c), Look.Num);
                GUI.Label(new Rect(r.x + 56, r.y, r.width - 60, 22), Look.Paint(steps[i].what, c), Look.Text);
                y += 23;
            }
            if (full && shown < 100)
                GUI.Label(new Rect(x, y + 6, w - 30, 40), "A ship has been in its sphere of influence, so the map already shows everything. The survey still pays its science.", Look.Faint);
        }

        float StatusChip(float right, float y, string code, CelestialBody b, bool alignRight, bool linked = true)
        {
            string text;
            switch (code)
            {
                case Status.Observing: text = linked ? "Observing · sending home" : "Observing · storing (no link)"; break;
                case Status.DriveFull: text = "Ship's drives full · waiting to send"; break;
                case Status.NoPower: text = "No power"; break;
                case Status.NotSpace: text = "Needs to be in space"; break;
                case Status.Collected: text = "All data collected"; break;
                case Status.Done: text = "Survey complete"; break;
                case Status.Locked: text = "Needs a better Tracking Station"; break;
                default: text = "Idle · choose a target"; break;
            }
            int mood = Status.Mood(code);
            Color ink = mood == 0 ? Look.Good : mood == 1 ? Look.Warn : mood == 2 ? Look.Bad : Look.Ink2;
            Color fill = mood == 3 ? Look.Panel3 : Look.Wash(ink, 0.16f);
            return Look.Chip(right, y, text, ink, fill, alignRight);
        }

        // ---- Telescopes tab ------------------------------------------------------------------------

        void Telescopes(Rect area)
        {
            float rowH = 84, innerH = Math.Max(area.height, 20 + scopes.Count * (rowH + 8) + 60);
            scopeScroll = GUI.BeginScrollView(area, scopeScroll, new Rect(0, 0, area.width - 16, innerH));
            float x = 14, y = 12, w = area.width - 44;
            if (scopes.Count == 0)
            {
                GUI.Label(new Rect(x, y, w, 60), "No telescopes in flight yet. The PO-1 Spotter, PO-2 Survey and PO-3 Deep Field telescopes are in the Science parts once you've researched them.", Look.Text);
                y += 64;
            }
            foreach (Scope s in scopes)
            {
                var r = new Rect(x, y, w, rowH);
                Look.Fill(r, Look.Panel2, 9);
                GUI.Label(new Rect(r.x + 12, r.y + 6, w - 230, 22), "<b>" + Look.Paint(s.Vessel, Look.Ink) + "</b>  " + Look.Paint(s.Part, Look.Ink3), Look.TextInk);
                StatusChip(r.xMax - 10, r.y + 8, s.Status, s.TargetBody, true, s.Linked);
                CelestialBody t = s.TargetBody;
                double rate = s.Status == Status.Observing ? ObservatoryConfig.SurveyMB / (s.Days * ObservatoryConfig.DaySeconds) * 1000 : 0;
                string drive = s.Unlimited ? $"Ship's drives {s.Used:0} MB (no limit)" : s.Capacity > 0 ? $"Ship's drives {s.Used:N0} / {s.Capacity:N0} MB" : "No drive";
                string target = t == null ? "none" : $"{ObservatoryConfig.Name(t)} · {Math.Floor(Survey.PercentHome(t) * 10) / 10:0.0}% at KSC";
                GUI.Label(new Rect(r.x + 12, r.y + 34, w - 24, 22), s.NeedsVisit
                    ? "Saved before Phil's Observatory: switch to this ship once, then choose a target."
                    : $"Target: {Look.Paint(target, Look.Ink)}     Collecting {rate:0.0} kB/s     {drive}", Look.Faint);
                if (!s.NeedsVisit && t != null)
                    GUI.Label(new Rect(r.x + 12, r.y + 56, w - 24, 22), LinkLine(s), Look.Faint);
                y += rowH + 8;
            }
            GUI.Label(new Rect(x, y + 4, w, 40), "Telescopes keep working on ships you aren't flying: Kerbalism runs them in the background, the same way it runs everything else.", Look.Small);
            GUI.EndScrollView();
        }

        // What's going home for this telescope's target, in Kerbalism's own figures.
        public static string LinkLine(Scope s)
        {
            if (!s.Linked) return $"No link to KSC: the survey waits on the ship's drives ({s.Waiting:N0} MB waiting).";
            if (s.SendRate > 1e-9) return $"Sending {Look.Paint(Kbps(s.SendRate), Look.Ink)} home (link {Kbps(s.LinkRate)}), {s.Waiting:N0} MB waiting.";
            if (s.Waiting > 1e-3) return $"Link {Kbps(s.LinkRate)}: sending other data first, {s.Waiting:N0} MB of the survey waiting.";
            return $"Link {Kbps(s.LinkRate)}: nothing of the survey waiting to send.";
        }

        // Kerbalism's rates are MB/s; its sizes go up in 1000s.
        public static string Kbps(double mbPerSecond)
        {
            double kb = mbPerSecond * 1000;
            return (kb < 10 ? kb.ToString("0.00") : kb.ToString("0.0")) + " kB/s";
        }

        // ---- How it works tab ----------------------------------------------------------------------

        static readonly string[] rules =
        {
            "<b>Pick a target in the telescope's right-click menu.</b> There's no aiming and no button to press after that.",
            "<b>A telescope observes whenever it's in space with power and room on the ship's drives,</b> even while you fly something else.",
            "<b>A body's % is how much of its 5 GB survey has reached KSC,</b> sent by antenna or brought home in a recovered craft. Data still on a telescope doesn't count yet.",
            "<b>Telescopes on the same body add up.</b> Two Survey telescopes finish a body in 15 days instead of 30.",
            "<b>Your Tracking Station level decides what you can study.</b> Level 1: Minmus, Moho, Eve, Duna. Level 2 adds Ike, Gilly, Dres. Level 3 adds Jool, its five moons and Eeloo. Any telescope can study any of them; bigger telescopes are faster.",
            "<b>Each body is worth 100 science,</b> paid as its data reaches KSC: 1 science for every 1%. Your career's science-reward setting scales it, as it does all science.",
            "<b>What the map shows grows with the %.</b> At 0% it's only a dark shape, with no name, icon or orbit line. From 1% it's a blurry picture, still unnamed. At 50% you get its name and orbit line and can target it. It sharpens at 30, 50, 70 and 90%.",
            "<b>Flying into a body's sphere of influence puts it fully on the map at once.</b> Its 100 science still comes only from telescope data.",
            "<b>The antenna or relay usually sets the pace, not the telescope.</b> A telescope collects 4 to 15 kB/s, but antennas send less: with Kerbalism and RemoteTech a Communotron 16 sends 3.2 kB/s and an HG-5 5.4 kB/s at full signal, less with distance, and nothing without a link. The survey waits on the ship's drives, and the telescope pauses when they're full. The Telescopes tab shows what each one is sending.",
            "<b>Recovering the ship is the quick route home.</b> Everything on its drives reaches KSC at once.",
            "<b>When a body's whole survey is collected,</b> its telescopes stop and tell you. Pick them a new target."
        };

        void Help(Rect area)
        {
            float w = area.width - 60, y = 14;
            float innerH = 20;
            foreach (string r in rules) innerH += Look.Text.CalcHeight(new GUIContent(r), w) + 10;
            helpScroll = GUI.BeginScrollView(area, helpScroll, new Rect(0, 0, area.width - 16, Math.Max(area.height, innerH)));
            foreach (string r in rules)
            {
                float h = Look.Text.CalcHeight(new GUIContent(r), w);
                Look.Fill(new Rect(18, y + 7, 6, 6), Look.Amber, 3);
                GUI.Label(new Rect(32, y, w, h), r.Replace("<b>", "<b><color=" + Look.Html(Look.Ink) + ">").Replace("</b>", "</color></b>"), Look.Text);
                y += h + 10;
            }
            GUI.EndScrollView();
        }

        // ---- Target picker ---------------------------------------------------------------------------

        void DrawPicker(int id)
        {
            ModuleObservatoryTelescope me = pickerFor;
            if (me == null) return;
            string title = me.part.partInfo?.title ?? "Telescope";
            if (Header(PW, "Choose a target · ", me.vessel.GetDisplayName(), $"{title} · {me.daysAlone:0.#} days alone")) { pickerFor = null; return; }

            float[] cols = { 16, 54, 236, 312, 470, 620 };
            float y = 54;
            string[] heads = { "", "BODY", "AT KSC", "OTHER TELESCOPES", "DONE WITH THIS ONE", "" };
            for (int i = 0; i < heads.Length; i++) GUI.Label(new Rect(cols[i], y, 150, 20), heads[i], Look.Eyebrow);
            y += 24;
            Look.Fill(new Rect(0, y, PW, 1), Look.Line);

            int ts = ObservatoryConfig.TrackingLevel();
            List<CelestialBody> open = ObservatoryConfig.StudyableBodies().Where(b => ObservatoryConfig.LevelFor(b) <= ts).ToList();
            var listArea = new Rect(0, y + 1, PW, PH - y - 1 - 44);
            pickScroll = GUI.BeginScrollView(listArea, pickScroll, new Rect(0, 0, PW - 16, 10 + open.Count * 52 + 3 * 40));
            float ry = 6;
            foreach (CelestialBody b in open)
            {
                var r = new Rect(8, ry, PW - 32, 48);
                bool cur = me.target == b.name;
                if (cur) { Look.Fill(r, Look.Wash(Look.Amber), 8); Look.Outline(r, Look.Wash(Look.Amber, 0.5f), 8); }
                else if (r.Contains(Event.current.mousePosition)) Look.Fill(r, Look.Panel2, 8);
                double pct = Survey.PercentHome(b), collected = Survey.PercentCollected(b);
                int shown = Survey.Shown(pct);
                bool full = ObservatoryScenario.Instance != null && ObservatoryScenario.Instance.IsFull(b);
                Look.Dot(new Rect(cols[0], ry + 11, 26, 26), b, Visibility.Detail(shown, full), false);
                string state = shown >= 100 ? "Complete" : full ? "Visited: fully on the map" : shown >= 50 ? "Charted" : shown >= 1 ? "Blurry, unnamed" : "Dark, unnamed";
                GUI.Label(new Rect(cols[1], ry + 5, 180, 22), Look.Paint(ObservatoryConfig.Name(b), Look.Ink), Look.TextInk);
                GUI.Label(new Rect(cols[1], ry + 25, 180, 18), state, Look.Small);
                GUI.Label(new Rect(cols[2], ry, 56, 48), shown + "%", Look.NumRight);
                List<Scope> others = scopes.Where(s => s.Target == b.name && s.Working && s.Module != me).ToList();
                GUI.Label(new Rect(cols[3], ry, 150, 48), others.Count == 0 ? "None" : string.Join(", ", others.Select(s => s.Vessel).ToArray()), Look.Faint);
                bool done = collected >= 100 - 1e-9;
                double rate = PercentPerDay(others) + 100 / Math.Max(0.01, me.daysAlone);
                GUI.Label(new Rect(cols[4], ry, 150, 48), done ? (shown >= 100 ? "Complete" : "All collected") : $"<b>{Look.Paint(Days((100 - pct) / rate), Look.Ink)}</b> days", Look.Faint);
                if (Look.Btn(new Rect(cols[5], ry + 9, 110, 30), cur ? "Observing" : "Observe", cur, !done))
                {
                    me.SetTarget(cur ? null : b);
                    selected = b.name;
                }
                ry += 52;
            }
            for (int lvl = ts + 1; lvl <= ObservatoryConfig.MaxLevel; lvl++)
            {
                string names = string.Join(", ", ObservatoryConfig.StudyableBodies().Where(b => ObservatoryConfig.LevelFor(b) == lvl).Select(ObservatoryConfig.Name).ToArray());
                if (names == "") continue;
                Look.Fill(new Rect(8, ry + 2, PW - 32, 1), Look.Line);
                Look.Picture(new Rect(cols[0] + 5, ry + 13, 16, 16), Look.Lock, Look.Ink3);
                GUI.Label(new Rect(cols[1], ry + 4, PW - 120, 36), Look.Paint($"{names} · need Tracking Station level {lvl}", Look.Ink3), Look.Text);
                ry += 40;
            }
            GUI.EndScrollView();
            Look.Fill(new Rect(0, PH - 44, PW, 1), Look.Line);
            GUI.Label(new Rect(16, PH - 44, PW - 32, 44), "Bodies known from the start aren't listed. Days are game days at the telescopes' pace; the antenna or relay is usually slower.", Look.Small);
        }
    }
}
