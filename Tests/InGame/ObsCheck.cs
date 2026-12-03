// ObsCheck: throwaway in-game check of Phil's Observatory. Not a mod; installed only for a test run.
// Does nothing unless <KSP>/ObsCheck/run.flag exists. One launch:
//   Main menu  every survey's science is scaled to the same 100 and its file is 5,000 MB.
//   Career     makes the career save "zz_ObsCheck" (Tracking Station level 1) and, at the Space Center:
//              the scenario runs; Minmus/Moho/Eve/Duna open, Ike and Jool locked; unstudied bodies
//              hidden (KSP's Presence level), Kerbin and the Mun shown; a 10% Minmus and a 55% Duna
//              (marked home with no science paid) show as a blurry dot and fully; contract weights;
//              the window's three tabs (screenshots).
//   Unloaded   a PO-1 spawned in a 300 km Kerbin orbit aimed at Minmus: Kerbalism's background run
//              records Minmus data and uses power at 1,000x; at 10,000x the drive fills and it says so;
//              recovering it brings the data home (Minmus % and science go up).
//   Flight     a second PO-1, flown: Ike refused (locked), Duna accepted from the picker, it observes
//              and uses power while loaded and under warp; the window and map view (screenshots);
//              moved into Minmus's sphere of influence, Minmus shows fully.
//   Looks      (run 7) bodies under 90% drawn with Phil's Observatory's own blurred material, also over
//              Parallax's, after a scene change and up close; the empty Telescopes tab; a ship saved before
//              Phil's Observatory (TB-75M with no telescope data) counted.
//   Contracts  (run 7) ResearchBodies contracts planted in the save (one accepted with a 75,000 penalty, one
//              finished), the save loaded with Contract Configurator: withdrawn, no error, no penalty.
//   Antenna    (runs 10-12, with RemoteTech) a PO-1 test copy with a 3 Mm omni, flown once, then left in a 100 km
//              orbit and warped at the Space Center: the survey is sent only while linked, Duna's % at KSC rises.
// Output: <KSP>/ObsCheck/results.log and *.png. Ends with [OBS-CHECK-DONE] and quits KSP.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Contracts;
using PhilsObservatory;
using UnityEngine;

[KSPAddon(KSPAddon.Startup.MainMenu, true)]
public class ObsCheck : MonoBehaviour
{
    const string SaveName = "zz_ObsCheck";
    static string Root => Path.Combine(KSPUtil.ApplicationRootPath, "ObsCheck");
    StreamWriter log;
    int pass, fail;
    readonly List<string> errors = new List<string>();
    readonly List<string> penalties = new List<string>();

    void Start()
    {
        if (!File.Exists(Path.Combine(Root, "run.flag"))) { Destroy(this); return; }
        DontDestroyOnLoad(gameObject);
        log = new StreamWriter(Path.Combine(Root, "results.log"), false) { AutoFlush = true };
        Application.logMessageReceived += OnLog;
        StartCoroutine(Guarded(Run()));
    }

    void OnLog(string cond, string stack, LogType type)
    {
        if (cond != null && cond.Contains("Penalizing")) penalties.Add("[" + HighLogic.LoadedScene + "] " + cond);
        if (type != LogType.Exception && type != LogType.Error) return;
        string first = string.IsNullOrEmpty(stack) ? "" : "  @ " + string.Join(" | ", stack.Split('\n').Take(3).Select(l => l.Trim()).ToArray());
        errors.Add("[" + HighLogic.LoadedScene + "] " + type + ": " + cond + first);
    }

    void W(string s) => log.WriteLine("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + s);
    void Check(bool ok, string what) { if (ok) pass++; else fail++; W((ok ? "PASS " : "FAIL ") + what); }

    IEnumerator Guarded(IEnumerator inner)
    {
        while (true)
        {
            object cur;
            try { if (!inner.MoveNext()) break; cur = inner.Current; }
            catch (Exception ex) { W("FATAL CHECK EXCEPTION: " + ex); fail++; break; }
            yield return cur;
        }
        W("Errors and exceptions logged during the check: " + errors.Count);
        foreach (string e in errors.Take(60)) W("  " + e);
        W($"[OBS-CHECK-DONE] {pass} pass, {fail} fail");
        yield return new WaitForSeconds(2f);
        Application.Quit();
    }

    IEnumerator Arrive(GameScenes scene, float settle)
    {
        float t0 = Time.realtimeSinceStartup;
        while (HighLogic.LoadedScene != scene && Time.realtimeSinceStartup - t0 < 120) yield return new WaitForSeconds(0.5f);
        W($"Arrived in {HighLogic.LoadedScene} after {Time.realtimeSinceStartup - t0:0}s");
        yield return new WaitForSeconds(settle);
    }

    IEnumerator Shot(string name)
    {
        // Close ClickThroughBlocker's one-time question if it's up anyway.
        foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
        {
            Type pop = a.assembly.GetType("ClickThroughFix.OneTimePopup", false);
            if (pop != null) foreach (UnityEngine.Object o in FindObjectsOfType(pop)) { Destroy(o); W("Closed ClickThroughBlocker's question"); }
        }
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(Root, name + ".png"));
        yield return new WaitForSeconds(1f);
        W("Screenshot " + name + ".png");
    }

    static CelestialBody B(string n) => FlightGlobals.GetBodyByName(n);
    static double Science => ResearchAndDevelopment.Instance != null ? ResearchAndDevelopment.Instance.Science : double.NaN;

    // The step Phil's Observatory draws a body at (6 = the body's own material), as text for the log.
    static int Step(CelestialBody b) => BodyLook.DrawnStep(b);
    string Looks(params string[] names) => string.Join("; ", names.Select(n => n + " " + BodyLook.Info(B(n))).ToArray());

    // A one-part ship (the PO-1 is a whole probe) in a circular orbit, with a huge battery so power isn't the question.
    // ahead: metres further along the same orbit (for parking parts beside another ship).
    // oldShip: saved as if before Phil's Observatory (a ResearchBodies TB-75M): no telescope data in the save.
    Vessel Spawn(string name, CelestialBody body, double alt, string target, string partName = "TrackBodiesTelescope", double ahead = 0, bool oldShip = false, Action<ConfigNode> tweak = null)
    {
        uint id = ShipConstruction.GetUniqueFlightID(HighLogic.CurrentGame.flightState);
        ConfigNode part = ProtoVessel.CreatePartNode(partName, id);
        foreach (ConfigNode m in part.GetNodes("MODULE").ToArray())
        {
            if (m.GetValue("name") != nameof(ModuleObservatoryTelescope)) continue;
            if (oldShip) part.RemoveNode(m);
            else m.SetValue("target", target ?? "", true);
        }
        foreach (ConfigNode r in part.GetNodes("RESOURCE"))
            if (r.GetValue("name") == "ElectricCharge") { r.SetValue("amount", "1000000", true); r.SetValue("maxAmount", "1000000", true); }
        tweak?.Invoke(part);
        var orbit = new Orbit(0, 0, body.Radius + alt, 0, 0, ahead / (body.Radius + alt), Planetarium.GetUniversalTime(), body);
        ConfigNode vn = ProtoVessel.CreateVesselNode(name, VesselType.Probe, orbit, 0, new[] { part });
        ProtoVessel pv = HighLogic.CurrentGame.AddVessel(vn);
        W($"Spawned {name} ({pv.vesselRef?.id}) at {alt / 1000:0} km over {body.name}, target '{target}'");
        return pv.vesselRef;
    }

    // Every part's saved modules, with the telescope's target and the RemoteTech antenna's state (runs 11-12).
    static string ProtoModules(Vessel v)
    {
        if (v?.protoVessel == null) return "no saved ship";
        return string.Join(" | ", v.protoVessel.protoPartSnapshots.Select(p => p.partName + ": " + string.Join(", ", p.modules.Select(m =>
            m.moduleName + (m.moduleName == nameof(ModuleObservatoryTelescope) ? $" (target '{m.moduleValues?.GetValue("target")}', {m.moduleValues?.GetValue("status")})"
            : m.moduleName == "ModuleRTAntenna" ? $" (active {m.moduleValues?.GetValue("IsRTActive")}, powered {m.moduleValues?.GetValue("IsRTPowered")}, omni {m.moduleValues?.GetValue("RTOmniRange")})"
            : "")).ToArray())).ToArray());
    }

    static string Field(object o, string name) => o?.GetType().GetField(name)?.GetValue(o)?.ToString() ?? "?";

    // RemoteTech's own answer, by reflection (its public API): does this ship have a link to KSC?
    static System.Reflection.MethodInfo rtKsc;
    static bool? RtLinked(Vessel v)
    {
        if (rtKsc == null) rtKsc = AssemblyLoader.loadedAssemblies.FirstOrDefault(a => a.name == "RemoteTech")?.assembly.GetType("RemoteTech.API.API")?.GetMethod("HasConnectionToKSC", new[] { typeof(Guid) });
        try { return rtKsc == null || v == null ? (bool?)null : (bool)rtKsc.Invoke(null, new object[] { v.id }); } catch { return null; }
    }

    static ProtoPartModuleSnapshot ScopeSnapshot(Vessel v) =>
        v.protoVessel.protoPartSnapshots.SelectMany(p => p.modules).FirstOrDefault(m => m.moduleName == nameof(ModuleObservatoryTelescope));

    static double ProtoEc(Vessel v) =>
        v.protoVessel.protoPartSnapshots.SelectMany(p => p.resources).Where(r => r.resourceName == "ElectricCharge").Sum(r => r.amount);

    // Kerbalism's own drives on the ship (its status totals are only refreshed now and then).
    static double DriveUsed(Vessel v)
    {
        try { return KERBALISM.Drive.GetDrives(v, true).Sum(d => d.FilesSize()); } catch { return -1; }
    }

    static double DriveCap(Vessel v)
    {
        try { return KERBALISM.Drive.GetDrives(v, true).Where(d => d.dataCapacity > 0).Sum(d => d.dataCapacity); } catch { return -1; }
    }

    // Whether KSP draws a body's own sphere (its scaled-space renderer).
    static bool SphereOn(CelestialBody b)
    {
        Renderer r = b?.scaledBody != null ? b.scaledBody.GetComponent<Renderer>() : null;
        return r != null && r.enabled;
    }

    // Map view centred on a body (or on the fallback, if the body isn't a map target), at a distance, then a picture.
    IEnumerator MapAt(object body, MapObject fallback, float distance, string shot)
    {
        MapObject t = body as MapObject ?? PlanetariumCamera.fetch.targets.FirstOrDefault(x => x != null && x.celestialBody == body as CelestialBody)
                      ?? (body as CelestialBody)?.MapObject;
        if (t == null) { W($"{(body as CelestialBody)?.name} isn't a map target; looking from {fallback?.name}"); t = fallback; }
        if (t == null) yield break;
        PlanetariumCamera.fetch.SetTarget(t);
        PlanetariumCamera.fetch.SetDistance(distance);
        yield return new WaitForSeconds(2f);
        yield return Shot(shot);
    }

    // The map camera's target from four sides (one of them shows the sunlit side).
    IEnumerator FourSides(string shot)
    {
        for (int h = 0; h < 4; h++)
        {
            PlanetariumCamera.fetch.camHdg = h * 1.5708f;
            PlanetariumCamera.fetch.camPitch = 0.3f;
            yield return new WaitForSeconds(1.5f);
            yield return Shot(shot + h);
        }
    }

    IEnumerator Warp(int index, float seconds)
    {
        double ut0 = Planetarium.GetUniversalTime();
        TimeWarp.SetRate(index, true);
        yield return new WaitForSeconds(seconds);
        TimeWarp.SetRate(0, true);
        yield return new WaitForSeconds(1.5f);
        W($"Warp index {index} for {seconds}s real: {Planetarium.GetUniversalTime() - ut0:0} s of game time");
    }

    IEnumerator Run()
    {
        yield return new WaitForSeconds(3f);

        // ---- Main menu ----
        W("Main menu. Survey experiments:");
        foreach (CelestialBody b in ObservatoryConfig.StudyableBodies())
        {
            ScienceExperiment exp = ResearchAndDevelopment.GetExperiment(Survey.ExperimentId(b));
            double mult = b.scienceValues.InSpaceHighDataValue;
            Check(exp != null && Math.Abs(exp.scienceCap * mult - 100) < 0.01 && Math.Abs(exp.baseValue * exp.dataScale - 5000) < 1,
                $"{b.name}: cap {exp?.scienceCap:0.###} x body {mult} = {exp?.scienceCap * mult:0.##} science, file {exp?.baseValue * exp?.dataScale:0} MB");
        }

        // Parallax installed for the run but not running means the planets didn't build (run 7): stop, rather than
        // test a broken game.
        bool parallax = Directory.Exists(Path.Combine(KSPUtil.ApplicationRootPath, "GameData", "ParallaxContinued"));
        bool parallaxLoaded = AssemblyLoader.loadedAssemblies.Any(a => a.name == "Parallax");
        int bodies = FlightGlobals.Bodies?.Count ?? 0;
        W($"Parallax installed {parallax}, loaded {parallaxLoaded}; {bodies} bodies");
        if (parallax && (!parallaxLoaded || bodies != 17)) { Check(false, "planets built with Parallax: no, STOPPING the check"); yield break; }

        // ---- Career, Space Center ----
        GameParameters gp = GameParameters.GetDefaultParameters(Game.Modes.CAREER, GameParameters.Preset.Normal);
        // ClickThroughBlocker asks once per save which focus model to use, in a window over the middle of the screen.
        foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
        {
            Type ctb = a.assembly.GetType("ClickThroughFix.CTB", false);
            if (ctb == null) continue;
            object node = typeof(GameParameters).GetMethod("CustomParams", new[] { typeof(Type) })?.Invoke(gp, new object[] { ctb });
            FieldInfo f = ctb.GetField("showPopup", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (node != null && f != null) { f.SetValue(node, false); W("ClickThroughBlocker's per-save question switched off"); }
        }
        Game g = GamePersistence.CreateNewGame(SaveName, Game.Modes.CAREER, gp, "Squad/Flags/default", GameScenes.SPACECENTER, EditorFacility.VAB);
        HighLogic.CurrentGame = g;
        HighLogic.SaveFolder = SaveName;
        g.startScene = GameScenes.SPACECENTER;
        g.Start();
        W("Created career save " + SaveName);
        yield return Arrive(GameScenes.SPACECENTER, 6f);

        ObservatoryScenario sc = ObservatoryScenario.Instance;
        Check(sc != null && !sc.StandingDown, "scenario running (not standing down)");
        int ts = ObservatoryConfig.TrackingLevel();
        Check(ts == 1, "Tracking Station level 1 in a new career: " + ts);
        Check(ObservatoryConfig.IsOpen(B("Minmus")) && ObservatoryConfig.IsOpen(B("Duna")) && !ObservatoryConfig.IsOpen(B("Ike")) && !ObservatoryConfig.IsOpen(B("Jool")),
            "level 1 opens Minmus and Duna, not Ike or Jool");
        double gain = HighLogic.CurrentGame.Parameters.Career.ScienceGainMultiplier;
        foreach (CelestialBody b in ObservatoryConfig.StudyableBodies())
        {
            KERBALISM.SubjectData s = Survey.Subject(b);
            Check(s != null && Math.Abs(s.ScienceMaxValue - 100 * gain) < 0.05 && Math.Abs(s.ExpInfo.DataSize - 5000) < 0.5,
                $"{b.name} survey: {s?.Id} worth {s?.ScienceMaxValue:0.##} (100 x career {gain}), {s?.ExpInfo.DataSize:0} MB");
        }
        Check(B("Minmus").DiscoveryInfo.Level == DiscoveryLevels.Presence && B("Jool").DiscoveryInfo.Level == DiscoveryLevels.Presence,
            $"unstudied bodies hidden: Minmus {B("Minmus").DiscoveryInfo.Level}, Jool {B("Jool").DiscoveryInfo.Level}");
        Check(B("Kerbin").DiscoveryInfo.Level == DiscoveryLevels.Owned && B("Mun").DiscoveryInfo.Level == DiscoveryLevels.Owned,
            $"known bodies shown: Kerbin {B("Kerbin").DiscoveryInfo.Level}, Mun {B("Mun").DiscoveryInfo.Level}");
        W("Drawn now: " + Looks("Minmus", "Eve", "Kerbin"));
        Check(Step(B("Minmus")) == 1 && Step(B("Eve")) == 1 && Step(B("Kerbin")) == 6, $"0% bodies drawn dark (step 1) by us, Kerbin by KSP: Minmus {Step(B("Minmus"))}, Eve {Step(B("Eve"))}, Kerbin {Step(B("Kerbin"))}");
        if (ContractSystem.ContractWeights != null)
            Check(ContractSystem.ContractWeights.TryGetValue("Minmus", out int wm) && wm == 0, "KSP contracts kept off hidden Minmus (weight 0)");

        // The Telescopes tab with none in flight: its two texts one under the other (play-test 12-02: drawn on top of each other).
        ObservatoryUi.Instance?.SetWindow(true);
        ObservatoryUi.ShowTab(1);
        yield return new WaitForSeconds(3f);
        yield return Shot("ksc-telescopes-empty");
        // A ship saved before Phil's Observatory: a TB-75M (now a PO-1) with no telescope data. Counted, with a note.
        Spawn("zz Obs Old TB-75M", B("Kerbin"), 900000, "", oldShip: true);
        yield return new WaitForSeconds(3f);
        ObservatoryUi.Scope old = ObservatoryUi.Gather().FirstOrDefault(x => x.Vessel == "zz Obs Old TB-75M");
        Check(old != null && old.NeedsVisit && old.Status == Status.Idle, $"old TB-75M ship counted in the Telescopes tab: {(old == null ? "missing" : old.Part + ", needs a visit " + old.NeedsVisit + ", " + old.Status)}");
        yield return Shot("ksc-telescopes-old-tb75m");
        // A telescope with a target on a ship Kerbalism has no data for (made mid-scene at the Space Center, as in
        // run 2): its row and link line must draw without errors.
        Vessel nd = Spawn("zz Obs No Link Data", B("Kerbin"), 1200000, "Minmus");
        yield return new WaitForSeconds(3f);
        int errsNd = errors.Count;
        ObservatoryUi.Scope ndRow = ObservatoryUi.Gather().FirstOrDefault(x => x.Vessel == "zz Obs No Link Data");
        string ndLine = ndRow == null ? null : ObservatoryUi.LinkLine(ndRow);
        bool known = KERBALISM.DB.TryGetVesselData(nd, out KERBALISM.VesselData ndVd) && ndVd != null;
        yield return new WaitForSeconds(2f);   // the window redraws the tab with this row
        yield return Shot("ksc-telescopes-no-link-data");
        Check(ndRow != null && ndLine != null && errors.Count == errsNd,
            $"a ship without Kerbalism link data (Kerbalism knows it: {known}): listed, link line '{ndLine}', {errors.Count - errsNd} new errors");
        nd?.Die();
        ObservatoryUi.ShowTab(0);
        ObservatoryUi.Instance?.SetWindow(false);

        // Marked home with no science paid: Minmus 10% (as a ResearchBodies save would start), Duna 55%.
        double sci0 = Science;
        Survey.MarkHome(B("Minmus"), 10);
        Survey.MarkHome(B("Duna"), 55);
        yield return new WaitForSeconds(5f);   // Kerbalism credits science every few seconds; the scenario ticks every 3
        Check(Survey.Shown(Survey.PercentHome(B("Minmus"))) == 10 && Survey.Shown(Survey.PercentHome(B("Duna"))) == 55,
            $"marked home: Minmus {Survey.PercentHome(B("Minmus")):0.##}%, Duna {Survey.PercentHome(B("Duna")):0.##}%");
        Check(Math.Abs(Science - sci0) < 0.01, $"no science paid for it: {sci0:0.##} -> {Science:0.##}");
        Check(B("Minmus").DiscoveryInfo.Level == DiscoveryLevels.Appearance, "Minmus at 10%: a blurry dot (Appearance): " + B("Minmus").DiscoveryInfo.Level);
        Check(B("Duna").DiscoveryInfo.Level == DiscoveryLevels.Owned, "Duna at 55%: name, orbit, targetable (Owned): " + B("Duna").DiscoveryInfo.Level);
        W("Drawn now: " + Looks("Minmus", "Duna", "Eve", "Jool"));
        Check(Step(B("Minmus")) == 2 && Step(B("Duna")) == 4 && Step(B("Eve")) == 1 && Step(B("Jool")) == 1,
            $"drawn by us: Minmus (10%) step {Step(B("Minmus"))} (want 2), Duna (55%) {Step(B("Duna"))} (want 4), Eve and Jool (0%) {Step(B("Eve"))}, {Step(B("Jool"))} (want 1)");
        if (ContractSystem.ContractWeights != null)
            Check(ContractSystem.ContractWeights.TryGetValue("Duna", out int wd) && wd > 0, "Duna's contract weight given back at 50%: " + wd);

        // The window at the Space Center.
        Check(ObservatoryUi.Instance != null, "window object present at the Space Center");
        ObservatoryUi.Instance?.SetWindow(true);
        ObservatoryUi.Select("Duna");
        yield return new WaitForSeconds(1f);
        yield return Shot("ksc-bodies-duna");
        ObservatoryUi.Select("Ike");
        yield return Shot("ksc-bodies-ike-locked");
        ObservatoryUi.ShowTab(2);
        yield return Shot("ksc-how-it-works");

        ObservatoryUi.Instance?.SetWindow(false);

        // ---- A telescope in flight ----
        Vessel fl = Spawn("zz Obs Flight", B("Kerbin"), 300000, "");
        GamePersistence.SaveGame("persistent", SaveName, SaveMode.OVERWRITE);
        int idx = HighLogic.CurrentGame.flightState.protoVessels.FindIndex(p => p.vesselName == "zz Obs Flight");
        FlightDriver.StartAndFocusVessel("persistent", idx);
        yield return Arrive(GameScenes.FLIGHT, 5f);
        float t0 = Time.realtimeSinceStartup;
        while ((FlightGlobals.ActiveVessel == null || FlightGlobals.ActiveVessel.packed) && Time.realtimeSinceStartup - t0 < 30) yield return new WaitForSeconds(0.5f);
        Vessel v = FlightGlobals.ActiveVessel;
        // Parallax puts its own material back on each body at the start of the flight scene: ours must be back.
        W("Drawn in flight: " + Looks("Minmus", "Duna", "Eve"));
        if (parallax)
        {
            // Parallax sets its own planet material at the start of the flight scene; we must have drawn over it.
            bool px = BodyLook.OwnShader(B("Minmus")).Contains("Parallax");
            Check(px, "Minmus's own material in flight is Parallax's (as on main): '" + BodyLook.OwnShader(B("Minmus")) + "'" + (px ? "" : "; STOPPING the check"));
            if (!px) yield break;
        }
        Check(Step(B("Minmus")) == 2 && Step(B("Duna")) == 4 && Step(B("Eve")) == 1, $"after the scene change still drawn by us: Minmus {Step(B("Minmus"))}, Duna {Step(B("Duna"))}, Eve {Step(B("Eve"))}");
        ModuleObservatoryTelescope m = v?.FindPartModuleImplementing<ModuleObservatoryTelescope>();
        Check(m != null, "flying the PO-1: telescope module present on " + v?.vesselName);
        if (m == null) yield break;
        Check(m.Events["ChooseTarget"] != null && m.Events["ChooseTarget"].guiActive, "part menu has Choose target…");
        m.ChooseTarget();
        yield return new WaitForSeconds(1f);
        Check(ObservatoryUi.PickerOpen, "picker opens");
        yield return Shot("flight-picker");
        Check(!m.SetTarget(B("Ike")), "Ike refused at Tracking Station level 1");
        Check(m.SetTarget(B("Duna")) && m.target == "Duna", "Duna accepted");
        yield return new WaitForSeconds(1f);
        yield return Shot("flight-picker-duna");
        ObservatoryUi.ClosePicker();
        double d0 = Survey.PercentCollected(B("Duna")), u0 = DriveUsed(v);
        double ecA = v.parts.Sum(p => p.Resources.Contains("ElectricCharge") ? p.Resources["ElectricCharge"].amount : 0);
        yield return new WaitForSeconds(6f);
        Check(m.status == Status.Observing, "loaded telescope observing: " + m.status);
        double ecB = v.parts.Sum(p => p.Resources.Contains("ElectricCharge") ? p.Resources["ElectricCharge"].amount : 0);
        Check(ecB < ecA - 0.5, $"loaded telescope used power: {ecA:0.#} -> {ecB:0.#} EC");
        yield return Warp(4, 6f);   // 100x, on rails
        double d1 = Survey.PercentCollected(B("Duna")), u1 = DriveUsed(v);
        Check(d1 > d0 + 0.001, $"loaded telescope recorded Duna data: {d0:0.####}% -> {d1:0.####}% (drive {u0:0.###} -> {u1:0.###} MB)");
        W("Part menu: target " + m.uiTarget + " | status " + m.uiStatus + " | at KSC " + m.uiHome + " | alone " + m.uiAlone);

        // Before/after picture: the three originals (test-only parts) and Phil's Observatory's three, parked in a
        // line along the flown ship's orbit. Warp until the ship is in sunlight, then look from three sides.
        Orbit o = v.orbit;
        double alt = o.semiMajorAxis - o.referenceBody.Radius;
        // Where the flown ship is now, as a distance along a circular orbit measured the way Spawn's orbits are
        // (no LAN, no argument of periapsis): its true longitude times the radius.
        double ahead0 = ((o.LAN + o.argumentOfPeriapsis) * Math.PI / 180 + o.trueAnomaly) * o.semiMajorAxis;
        // One pair per telescope, 40 m apart along the orbit: the original (test-only part) and ours, 5 m apart.
        string[,] pairs = { { "ObsCheckBeforePO1", "TrackBodiesTelescope" }, { "ObsCheckBeforePO2", "PhilsObservatory.PO2" }, { "ObsCheckBeforePO3", "PhilsObservatory.PO3" } };
        var pairShips = new List<Vessel>();
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 2; j++)
            {
                string pn = pairs[i, j];
                if (PartLoader.getPartInfoByName(pn) == null) { W("No part " + pn + " for the picture"); continue; }
                Vessel lv = Spawn($"zz Obs Look {i}{(j == 0 ? "a" : "b")}", o.referenceBody, alt, "", pn, ahead0 + 40 + 40 * i + 5 * j);
                if (j == 0) pairShips.Add(lv);
            }
        float tSun = Time.realtimeSinceStartup;
        while (!KERBALISM.API.InSunlight(v) && Time.realtimeSinceStartup - tSun < 60) { TimeWarp.SetRate(3, true); yield return new WaitForSeconds(0.5f); }
        TimeWarp.SetRate(0, true);
        yield return new WaitForSeconds(4f);
        W($"In sunlight: {KERBALISM.API.InSunlight(v)}; loaded ships nearby: {FlightGlobals.VesselsLoaded.Count}");
        string[] pairNames = { "po1", "po2", "po3" };
        float[] hdgs = { 0f, 1.5708f, 3.1416f, 4.7124f };
        for (int i = 0; i < pairShips.Count; i++)
        {
            Vessel lv = pairShips[i];
            if (lv == null || lv.transform == null) continue;
            FlightCamera.fetch.SetTargetTransform(lv.transform);
            FlightCamera.fetch.SetDistanceImmediate(14f);
            for (int h = 0; h < hdgs.Length; h++)
            {
                FlightCamera.CamHdg = hdgs[h]; FlightCamera.CamPitch = 0.2f;
                yield return new WaitForSeconds(1.2f);
                yield return Shot($"before-after-{pairNames[i]}-{h}");
            }
        }
        FlightCamera.fetch.SetTargetVessel(v);
        foreach (Vessel lv in FlightGlobals.Vessels.Where(x => x.vesselName.StartsWith("zz Obs Look")).ToList()) lv.Die();

        ObservatoryUi.Instance?.SetWindow(true);
        ObservatoryUi.Select("Duna");
        yield return new WaitForSeconds(1f);
        yield return Shot("flight-window-duna");
        ObservatoryUi.Instance?.SetWindow(false);
        MapView.EnterMapView();
        yield return new WaitForSeconds(3f);
        yield return Shot("map-view");
        // The inner planets from above the Sun: Duna (55%) charted with its orbit; Minmus (10%) a dot with no name.
        MapObject sun = PlanetariumCamera.fetch.targets.FirstOrDefault(t => t != null && t.celestialBody == B("Sun"));
        if (sun != null)
        {
            PlanetariumCamera.fetch.SetTarget(sun);
            PlanetariumCamera.fetch.SetDistance(3.2e7f);
            yield return new WaitForSeconds(2f);
            yield return Shot("map-inner-planets");
            MapObject kerbin = PlanetariumCamera.fetch.targets.FirstOrDefault(t => t != null && t.celestialBody == B("Kerbin"));
            if (kerbin != null) { PlanetariumCamera.fetch.SetTarget(kerbin); PlanetariumCamera.fetch.SetDistance(1.2e5f); yield return new WaitForSeconds(2f); yield return Shot("map-kerbin-minmus"); }

            // The bodies themselves, up close: Eve and Jool at 0% a dark grey blur, Minmus (10%) a grey blur,
            // Duna (55%) a blurred colour picture. Close enough that Parallax loads its colour maps, which we copy.
            CelestialBody eve = B("Eve"), jool = B("Jool");
            yield return MapAt(sun, sun, 3.2e7f, "map-inner-planets-0pct");
            yield return MapAt(eve, sun, 2000f, "map-near-eve-0pct");
            yield return MapAt(jool, sun, 1.5e4f, "map-near-jool-0pct");
            yield return MapAt(B("Minmus"), sun, 60f, "map-near-minmus-10pct-close");
            yield return new WaitForSeconds(3f);
            yield return MapAt(B("Minmus"), sun, 200f, "map-near-minmus-10pct");
            yield return FourSides("map-near-minmus-10pct-side");
            yield return MapAt(B("Duna"), sun, 500f, "map-near-duna-55pct-close");
            yield return new WaitForSeconds(3f);
            yield return MapAt(B("Duna"), sun, 1200f, "map-near-duna-55pct");
            W("Drawn up close: " + Looks("Minmus", "Duna", "Eve", "Jool"));
            Check(Step(eve) == 1 && Step(jool) == 1 && Step(B("Minmus")) == 2 && Step(B("Duna")) == 4,
                $"up close still drawn by us: Eve {Step(eve)}, Jool {Step(jool)}, Minmus {Step(B("Minmus"))}, Duna {Step(B("Duna"))}");
            Check(BodyLook.FromMap(B("Minmus")) && BodyLook.FromMap(B("Duna")), $"blurred from the bodies' own colour maps: Minmus {BodyLook.FromMap(B("Minmus"))}, Duna {BodyLook.FromMap(B("Duna"))}");

            // What keeping our material in place costs. The frame check alone, 10,000 times: time and memory.
            var sw = System.Diagnostics.Stopwatch.StartNew();
            long mem0 = GC.GetTotalMemory(false);
            for (int k = 0; k < 10000; k++) BodyLook.Keep();
            sw.Stop();
            long mem1 = GC.GetTotalMemory(false);
            double us = sw.Elapsed.TotalMilliseconds * 1000 / 10000;
            Check(us < 50 && mem1 - mem0 < 65536, $"frame check: {us:0.0} microseconds a frame, managed memory {mem1 - mem0:+0;-0} bytes over 10,000 runs");
            // Frame times in map view (the inner planets, Moho, Eve and Minmus hidden): with our drawing, then
            // with every body back to KSP's and the frame check off.
            PlanetariumCamera.fetch.SetTarget(sun);
            PlanetariumCamera.fetch.SetDistance(3.2e7f);
            yield return new WaitForSeconds(2f);
            double withMs = 0, withoutMs = 0;
            for (int k = 0; k < 300; k++) { yield return null; withMs += Time.unscaledDeltaTime * 1000; }
            BodyLook.ShowAll();
            BodyLook.Paused = true;
            yield return new WaitForSeconds(2f);
            for (int k = 0; k < 300; k++) { yield return null; withoutMs += Time.unscaledDeltaTime * 1000; }
            BodyLook.Paused = false;
            ObservatoryScenario.Instance?.Refresh();
            W($"Map view frame time over 300 frames: {withMs / 300:0.00} ms with Phil's Observatory drawing, {withoutMs / 300:0.00} ms without");
            yield return new WaitForSeconds(1f);
            Check(Step(B("Minmus")) == 2 && Step(eve) == 1, $"drawn by us again after the comparison: Minmus {Step(B("Minmus"))}, Eve {Step(eve)}");
            PlanetariumCamera.fetch.SetTarget(FlightGlobals.ActiveVessel.mapObject);
        }

        // Into Minmus's sphere of influence: fully on the map at once.
        Check(!sc.Visited.Contains("Minmus") || true, "before the move: Minmus visited = " + ObservatoryScenario.Instance.Visited.Contains("Minmus"));
        CelestialBody minmus = B("Minmus");
        FlightGlobals.fetch.SetShipOrbit(minmus.flightGlobalsIndex, 0, minmus.Radius + 60000, 0, 0, 0, 0, 0);
        yield return new WaitForSeconds(6f);
        Check(ObservatoryScenario.Instance.Visited.Contains("Minmus"), "entering Minmus's sphere of influence counts as a visit");
        Check(minmus.DiscoveryInfo.Level == DiscoveryLevels.Owned, "visited Minmus fully on the map: " + minmus.DiscoveryInfo.Level);
        Check(Step(minmus) == 6, "visited Minmus back to its own material: " + BodyLook.Info(minmus));
        yield return Shot("map-at-minmus");
        PlanetariumCamera.fetch.SetTarget(minmus.MapObject);
        PlanetariumCamera.fetch.SetDistance(200f);
        yield return new WaitForSeconds(3f);
        yield return Shot("map-near-minmus-visited");
        yield return FourSides("map-near-minmus-visited-side");
        MapView.ExitMapView();
        W($"Flown telescope before leaving it: target {m.target}, drives {DriveUsed(v):0.###} of {DriveCap(v):0.#} MB");

        // ---- Left behind: back to the Space Center, the telescope keeps working unloaded ----
        GamePersistence.SaveGame("persistent", SaveName, SaveMode.OVERWRITE);
        HighLogic.LoadScene(GameScenes.SPACECENTER);
        yield return Arrive(GameScenes.SPACECENTER, 6f);
        Vessel bg = FlightGlobals.Vessels.FirstOrDefault(x => x.vesselName == "zz Obs Flight");
        Check(bg != null && !bg.loaded, "the flown telescope is now unloaded at the Space Center");
        if (bg == null) yield break;
        double c0 = Survey.PercentCollected(B("Duna")), ec0 = ProtoEc(bg), u0b = DriveUsed(bg);
        W($"Unloaded telescope: drives {u0b:0.###} of {DriveCap(bg):0.#} MB, EC {ec0:0}, Duna collected {c0:0.###}%");
        yield return Warp(5, 8f);   // 1,000x
        double c1 = Survey.PercentCollected(B("Duna")), ec1 = ProtoEc(bg);
        string st1 = ScopeSnapshot(bg)?.moduleValues.GetValue("status");
        Check(st1 == Status.Observing, "unloaded telescope observing: " + st1);
        Check(c1 > c0 + 0.1, $"Duna data collected unloaded: {c0:0.###}% -> {c1:0.###}% ({(c1 - c0) / 100 * 5000:0.#} MB); drives {DriveUsed(bg):0.#} MB");
        Check(ec1 < ec0 - 100, $"unloaded telescope used power: {ec0:0} -> {ec1:0} EC");
        ObservatoryUi.Scope row = ObservatoryUi.Gather().FirstOrDefault(x => x.Vessel == "zz Obs Flight");
        W($"Telescopes tab row: linked {row?.Linked}, link {ObservatoryUi.Kbps(row?.LinkRate ?? 0)}, sending {ObservatoryUi.Kbps(row?.SendRate ?? 0)}, waiting {row?.Waiting:0.#} MB");
        Check(row != null && row.Waiting > 1, $"Telescopes tab counts the survey waiting on the ship's drives: {row?.Waiting:0.#} MB");
        ObservatoryUi.Instance?.SetWindow(true);
        ObservatoryUi.ShowTab(1);
        yield return new WaitForSeconds(1f);
        yield return Shot("ksc-telescopes");
        yield return Warp(6, 15f);  // 10,000x: more than the drive holds
        string st2 = ScopeSnapshot(bg)?.moduleValues.GetValue("status");
        Check(st2 == Status.DriveFull, $"drive full and it says so: {st2}; drives {DriveUsed(bg):0.#} of {DriveCap(bg):0.#} MB; Duna collected {Survey.PercentCollected(B("Duna")):0.###}%");
        yield return Shot("ksc-telescopes-drive-full");
        ObservatoryUi.Instance?.SetWindow(false);

        // Recovered: Kerbalism pays for the data on its drives.
        double home0 = Survey.PercentHome(B("Duna")), sciR = Science;
        ShipConstruction.RecoverVesselFromFlight(bg.protoVessel, HighLogic.CurrentGame.flightState, true);
        yield return new WaitForSeconds(6f);
        double home1 = Survey.PercentHome(B("Duna"));
        Check(home1 > home0 + 0.5, $"recovering it brought the data home: Duna {home0:0.##}% -> {home1:0.##}%");
        Check(Science > sciR + 0.1, $"and paid its science: {sciR:0.##} -> {Science:0.##}");
        foreach (var d in FindObjectsOfType<KSP.UI.Screens.MissionRecoveryDialog>()) Destroy(d.gameObject);
        GamePersistence.SaveGame("persistent", SaveName, SaveMode.OVERWRITE);
        yield return new WaitForSeconds(1f);

        // ---- Sending home by antenna, with RemoteTech (runs 10-12; never proven before) ----
        // A PO-1 with an active 3 Mm omni in a 100 km equatorial orbit passes over KSC every orbit (about 17% of it
        // in view). Flown once first, as a player launches a ship: RemoteTech fills in an antenna's range, power and
        // packet rate only on a loaded ship, and picks up a new ship only at a scene load (run 11: a ship spawned at
        // the Space Center never got a link). Then left at the Space Center, unloaded, at 100x: the survey must be
        // sent only while linked, and Duna's % at KSC must rise.
        if (AssemblyLoader.loadedAssemblies.Any(a => a.name == "RemoteTech") && PartLoader.getPartInfoByName("ObsCheckPO1RT") != null)
        {
            Vessel rt = Spawn("zz Obs RT", B("Kerbin"), 100000, "Duna", "ObsCheckPO1RT", tweak: p =>
            {
                foreach (ConfigNode m in p.GetNodes("MODULE"))
                    if (m.GetValue("name") == "ModuleRTAntenna") m.SetValue("IsRTActive", "True", true);
            });
            // Run 11: the Telescopes tab listed this ship as "saved before Phil's Observatory" (no telescope data found).
            W("RemoteTech ship as spawned: " + ProtoModules(rt));
            GamePersistence.SaveGame("persistent", SaveName, SaveMode.OVERWRITE);
            int ri = HighLogic.CurrentGame.flightState.protoVessels.FindIndex(p => p.vesselName == "zz Obs RT");
            FlightDriver.StartAndFocusVessel("persistent", ri);
            yield return Arrive(GameScenes.FLIGHT, 5f);
            float rf = Time.realtimeSinceStartup;
            while ((FlightGlobals.ActiveVessel == null || FlightGlobals.ActiveVessel.packed) && Time.realtimeSinceStartup - rf < 30) yield return new WaitForSeconds(0.5f);
            Vessel rv = FlightGlobals.ActiveVessel;
            Check(rv != null && rv.vesselName == "zz Obs RT", "flying the RemoteTech test ship: " + rv?.vesselName);
            if (rv == null || rv.vesselName != "zz Obs RT") yield break;
            ModuleObservatoryTelescope rm = rv.FindPartModuleImplementing<ModuleObservatoryTelescope>();
            PartModule ant = rv.parts.SelectMany(p => p.Modules.Cast<PartModule>()).FirstOrDefault(x => x.moduleName == "ModuleRTAntenna");
            System.Reflection.PropertyInfo act = ant?.GetType().GetProperty("Activated");
            bool act0 = act != null && (bool)act.GetValue(ant, null);
            if (act != null && !act0) act.SetValue(ant, true, null);
            if (rm != null && rm.target != "Duna") W("Target set on the flown ship: " + rm.SetTarget(B("Duna")));
            yield return new WaitForSeconds(5f);
            W($"RemoteTech ship flown: telescope module {(rm == null ? "MISSING" : "target '" + rm.target + "', " + rm.status)}; antenna {(ant == null ? "MISSING" : $"active {act0} -> {Field(ant, "IsRTActive")}, powered {Field(ant, "IsRTPowered")}, omni {Field(ant, "RTOmniRange")} m, packet {Field(ant, "RTPacketSize")} MB / {Field(ant, "RTPacketInterval")} s")}; RemoteTech link to KSC now {RtLinked(rv)}");
            Check(rm != null && rm.target == "Duna" && ant != null && Field(ant, "IsRTActive") == "True", "flown RemoteTech ship: telescope on Duna, antenna active");
            GamePersistence.SaveGame("persistent", SaveName, SaveMode.OVERWRITE);
            HighLogic.LoadScene(GameScenes.SPACECENTER);
            yield return Arrive(GameScenes.SPACECENTER, 6f);
            rt = FlightGlobals.Vessels.FirstOrDefault(x => x.vesselName == "zz Obs RT");
            Check(rt != null && !rt.loaded, "the RemoteTech test ship is now unloaded at the Space Center");
            if (rt == null) yield break;
            W("RemoteTech ship left at the Space Center: " + ProtoModules(rt));
            double rtHome0 = Survey.PercentHome(B("Duna"));
            int linkedSamples = 0, sendingSamples = 0, sendingUnlinked = 0, rtApiLinked = 0;
            double maxSend = 0, maxLink = 0;
            bool shot = false;
            ObservatoryUi.Instance?.SetWindow(true);
            ObservatoryUi.ShowTab(1);
            TimeWarp.SetRate(4, true);   // 100x
            float rtT0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - rtT0 < 75)
            {
                yield return new WaitForSeconds(0.5f);
                if (RtLinked(rt) == true) rtApiLinked++;
                ObservatoryUi.Scope s = ObservatoryUi.Gather().FirstOrDefault(x => x.Vessel == "zz Obs RT");
                if (s == null) continue;
                if (s.Linked) { linkedSamples++; maxLink = Math.Max(maxLink, s.LinkRate); }
                if (s.SendRate > 1e-9) { sendingSamples++; maxSend = Math.Max(maxSend, s.SendRate); if (!s.Linked) sendingUnlinked++; }
                if (!shot && s.Linked && s.SendRate > 1e-9) { shot = true; yield return Shot("ksc-telescopes-rt-sending"); }
            }
            TimeWarp.SetRate(0, true);
            yield return new WaitForSeconds(2f);
            yield return Shot("ksc-telescopes-rt-after");
            ObservatoryUi.Instance?.SetWindow(false);
            double rtHome1 = Survey.PercentHome(B("Duna"));
            ObservatoryUi.Scope sEnd = ObservatoryUi.Gather().FirstOrDefault(x => x.Vessel == "zz Obs RT");
            W($"Telescopes tab row at the end: needs a visit {sEnd?.NeedsVisit}, target '{sEnd?.Target}', status {sEnd?.Status}, waiting {sEnd?.Waiting:0.#} MB; RemoteTech itself said linked in {rtApiLinked} samples");
            W($"RemoteTech pass test: {linkedSamples} linked and {sendingSamples} sending samples of 150; best link {ObservatoryUi.Kbps(maxLink)}, best send {ObservatoryUi.Kbps(maxSend)}; Duna at KSC {rtHome0:0.###}% -> {rtHome1:0.###}%");
            Check(linkedSamples > 0, "the RemoteTech test ship got a link to KSC on its passes: " + linkedSamples + " samples");
            Check(sendingSamples > 0 && sendingUnlinked == 0, $"the survey was sent while linked, never while unlinked: {sendingSamples} sending, {sendingUnlinked} unlinked");
            Check(rtHome1 > rtHome0 + 0.001, $"data sent by antenna reached KSC: Duna {rtHome0:0.###}% -> {rtHome1:0.###}%");
            rt?.Die();
        }
        else W("RemoteTech not loaded: sending by antenna not tested in this run");

        // ---- ResearchBodies contracts left in a save (play-test 12-02: Contract Configurator's error, -75,000) ----
        // Planted in the save file, copying a real contract's format: one accepted with a 75,000 failure penalty,
        // one finished. Then the save is loaded again, as after removing ResearchBodies mid-career.
        bool cc = AssemblyLoader.loadedAssemblies.Any(a => a.name == "ContractConfigurator");
        W("Contract Configurator installed: " + cc);
        string file = Path.Combine(KSPUtil.ApplicationRootPath, "saves", SaveName, "persistent.sfs");
        ConfigNode root = ConfigNode.Load(file);
        ConfigNode list = root?.GetNode("GAME")?.GetNodes("SCENARIO").FirstOrDefault(n => n.GetValue("name") == "ContractSystem")?.GetNode("CONTRACTS");
        ConfigNode template = list?.GetNodes("CONTRACT").FirstOrDefault() ?? list?.GetNodes("CONTRACT_FINISHED").FirstOrDefault();
        Check(template != null, "a contract in the save to copy the format from: " + template?.GetValue("type"));
        if (template == null) yield break;
        Guid active = Guid.NewGuid(), done = Guid.NewGuid();
        list.AddNode(RbContract(template, "CONTRACT", active, "Active", "RB_TelescopeResearchBody", "ResearchBodies.RBResearchBodiesBehaviour"));
        list.AddNode(RbContract(template, "CONTRACT_FINISHED", done, "Completed", "RB_SearchSkies", "ResearchBodies.RBSearchSkiesBehaviour"));
        root.Save(file);
        double f0 = Funding.Instance != null ? Funding.Instance.Funds : double.NaN;
        int e0 = errors.Count, p0 = penalties.Count;
        W($"Planted 2 ResearchBodies contracts ({active}, {done}); funds {f0:0}. Loading the save again.");
        ObservatoryScenario before = ObservatoryScenario.Instance;
        Game lg = GamePersistence.LoadGame("persistent", SaveName, true, false);
        HighLogic.CurrentGame = lg;
        HighLogic.SaveFolder = SaveName;
        lg.startScene = GameScenes.SPACECENTER;
        lg.Start();
        float tl = Time.realtimeSinceStartup;
        while ((ObservatoryScenario.Instance == null || ObservatoryScenario.Instance == before || HighLogic.LoadedScene != GameScenes.SPACECENTER) && Time.realtimeSinceStartup - tl < 120)
            yield return new WaitForSeconds(0.5f);
        yield return new WaitForSeconds(6f);
        W($"Save loaded again after {Time.realtimeSinceStartup - tl:0}s");
        ContractSystem csys = ContractSystem.Instance;
        IEnumerable<Contract> all = csys == null ? Enumerable.Empty<Contract>() : csys.Contracts.Concat(csys.ContractsFinished);
        Contract ca = all.FirstOrDefault(c => c.ContractGuid == active), cd = all.FirstOrDefault(c => c.ContractGuid == done);
        W($"Accepted one: {(ca == null ? "not in the contract lists" : ca.ContractState + " (" + ca.GetType().Name + ")")}; finished one: {(cd == null ? "not in the lists" : cd.ContractState.ToString())}");
        // Contract Configurator withdraws it on load; KSP then keeps no record of it (run 9): gone is fine, active or failed isn't.
        Check(ca == null || ca.ContractState == Contract.State.Withdrawn, "accepted ResearchBodies contract withdrawn: " + (ca == null ? "gone from the contract lists" : ca.ContractState.ToString()));
        Check(cd == null || cd.ContractState == Contract.State.Completed, "finished one left as it was: " + cd?.ContractState);
        double f1 = Funding.Instance != null ? Funding.Instance.Funds : double.NaN;
        Check(Math.Abs(f1 - f0) < 1, $"no penalty: funds {f0:0} -> {f1:0}");
        var newErrors = errors.Skip(e0).ToList();
        Check(!newErrors.Any(x => x.Contains("ContractBehaviour") || x.Contains("ContractRequirement") || x.Contains("Error loading contract")),
            "no Contract Configurator load error: " + (newErrors.FirstOrDefault(x => x.Contains("ontract")) ?? "none"));
        Check(penalties.Count == p0, "no 'Penalizing' line: " + (penalties.Skip(p0).FirstOrDefault() ?? "none"));
        yield return Shot("ksc-after-rb-contracts");
    }

    // A ResearchBodies contract as Contract Configurator saves one, on a real contract's format.
    static ConfigNode RbContract(ConfigNode template, string nodeName, Guid id, string state, string subtype, string behaviour)
    {
        ConfigNode c = template.CreateCopy();
        c.name = nodeName;
        c.SetValue("guid", id.ToString(), true);
        c.SetValue("type", "ConfiguredContract", true);
        c.SetValue("state", state, true);
        string[] v = (c.GetValue("values") ?? "").Split(',');
        if (v.Length >= 5) { v[2] = "0"; v[4] = "75000"; c.SetValue("values", string.Join(",", v), true); }   // advance 0, failure 75,000
        c.RemoveNodes("PARAM");
        c.SetValue("subtype", subtype, true);
        c.SetValue("title", "Research a Celestial Body with a Telescope (planted by the check)", true);
        ConfigNode b = c.AddNode("BEHAVIOUR");
        b.AddValue("name", "RBResearchBodyBehaviourRB");
        b.AddValue("type", behaviour);
        // No REQUIREMENT nodes: Contract Configurator 2.14 never writes them (its save skips an empty node), and on
        // load it can't take any (its requirement list doesn't exist yet: run 8 planted some and got its own error).
        return c;
    }
}
