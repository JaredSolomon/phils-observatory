using System;
using System.Collections.Generic;
using UnityEngine;

namespace PhilsObservatory
{
    // A telescope. The player picks a target body in its part menu; no aiming. While it's in space with
    // power and drive space, it records that body's survey at its own rate: one telescope alone fills
    // the whole survey in daysAlone days. Several telescopes on one body add up.
    // Kerbalism runs it: ResourceUpdate when the ship is loaded, BackgroundUpdate when it isn't (both
    // found by name), and Kerbalism stores, sends and pays for the data.
    [KSPModule("Phil's Observatory Telescope")]
    public class ModuleObservatoryTelescope : PartModule
    {
        const string Group = "PhilsObservatory", GroupName = "Phil's Observatory";
        const string Broker = "telescope";

        [KSPField] public double daysAlone = 30;   // days for one telescope to collect a whole survey
        [KSPField] public double ecRate = 0.6;     // EC/s while observing

        [KSPField(isPersistant = true)] public string target = "";
        [KSPField(isPersistant = true)] public string status = Status.Idle;

        [KSPField(guiActive = true, guiActiveEditor = false, guiName = "Target", groupName = Group, groupDisplayName = GroupName)]
        public string uiTarget = "None";
        [KSPField(guiActive = true, guiName = "Status", groupName = Group, groupDisplayName = GroupName)]
        public string uiStatus = "";
        [KSPField(guiActive = true, guiName = "At KSC", groupName = Group, groupDisplayName = GroupName)]
        public string uiHome = "";
        [KSPField(guiActive = true, guiActiveEditor = true, guiName = "Full survey alone", groupName = Group, groupDisplayName = GroupName)]
        public string uiAlone = "";

        bool powered;
        double lastUT = -1;

        public double RateMBps => ObservatoryConfig.SurveyMB / (Math.Max(0.01, daysAlone) * ObservatoryConfig.DaySeconds);
        public CelestialBody TargetBody => string.IsNullOrEmpty(target) ? null : FlightGlobals.GetBodyByName(target);

        public override void OnStart(StartState state)
        {
            ObservatoryConfig.Load();
            uiAlone = $"{daysAlone:0.#} days · {RateMBps * 1000:0.0} kB/s";
            Refresh();
        }

        [KSPEvent(guiActive = true, guiName = "Choose target…", groupName = Group, groupDisplayName = GroupName)]
        public void ChooseTarget() => ObservatoryUi.OpenPicker(this);

        [KSPEvent(guiActive = true, guiName = "Stop observing", groupName = Group, groupDisplayName = GroupName)]
        public void StopObserving() => SetTarget(null);

        // Sets the target (null for none). A body the Tracking Station can't reach yet is refused.
        public bool SetTarget(CelestialBody b)
        {
            if (b != null && !ObservatoryConfig.IsOpen(b))
            {
                Debug.Log(ObservatoryConfig.Log + $"{vessel?.GetDisplayName()}: {part?.partInfo?.title} refused target {b.name} (Tracking Station level {ObservatoryConfig.TrackingLevel()})");
                return false;
            }
            Debug.Log(ObservatoryConfig.Log + $"{vessel?.GetDisplayName()}: {part?.partInfo?.title} target {(string.IsNullOrEmpty(target) ? "none" : target)} -> {(b == null ? "none" : b.name)}");
            target = b == null ? "" : b.name;
            status = b == null ? Status.Idle : Status.Observing;
            Refresh();
            return true;
        }

        void Refresh()
        {
            CelestialBody b = TargetBody;
            uiTarget = b == null ? "None" : ObservatoryConfig.Name(b);
            uiStatus = Status.Text(status, b);
            uiHome = b == null ? "" : $"{Survey.Shown(Survey.PercentHome(b))}% ({Survey.PercentHome(b) / 100 * Survey.SizeMB(b) / 1000:0.00} of {Survey.SizeMB(b) / 1000:0.00} GB)";
            if (Events != null)
            {
                BaseEvent stop = Events[nameof(StopObserving)];
                if (stop != null) stop.guiActive = b != null;
            }
        }

        public override string GetInfo()
        {
            ObservatoryConfig.Load();
            return $"Collects a planet's or moon's 5 GB survey for Phil's Observatory. No aiming: choose a target in its menu in flight.\n\n" +
                   $"<b>Full survey alone:</b> {daysAlone:0.#} days\n<b>Collects:</b> {RateMBps * 1000:0.0} kB/s\n<b>Power:</b> {ecRate:0.##} EC/s while observing\n" +
                   "Works in space. Its data goes home by antenna, like any Kerbalism data.";
        }

        public override string GetModuleDisplayName() => "Telescope";

        // Whether the telescope can observe now, power aside. why is the status when it can't.
        static bool CanObserve(Vessel v, string targetName, out CelestialBody body, out string why)
        {
            body = string.IsNullOrEmpty(targetName) ? null : FlightGlobals.GetBodyByName(targetName);
            if (body == null || !ObservatoryConfig.IsStudyable(body)) { why = Status.Idle; return false; }
            if (!ObservatoryConfig.IsOpen(body)) { why = Status.Locked; return false; }
            if (!InSpace(v)) { why = Status.NotSpace; return false; }
            double collected = Survey.PercentCollected(body);
            if (collected >= 100 - 1e-9) { why = Survey.PercentHome(body) >= 100 - 1e-9 ? Status.Done : Status.Collected; return false; }
            why = Status.Observing;
            return true;
        }

        public static bool InSpace(Vessel v)
        {
            if (v == null || v.mainBody == null || v.LandedOrSplashed || v.situation == Vessel.Situations.PRELAUNCH) return false;
            CelestialBody b = v.mainBody;
            double alt = v.loaded ? v.altitude : (v.orbit != null ? v.orbit.altitude : v.altitude);
            return !b.atmosphere || alt > b.atmosphereDepth;
        }

        // ---- Kerbalism, ship loaded ----------------------------------------------------------------

        // Called by Kerbalism every step for a loaded ship: asks for power while observing.
        public string ResourceUpdate(Dictionary<string, double> availableResources, List<KeyValuePair<string, double>> resourceChangeRequest)
        {
            if (!CanObserve(vessel, target, out _, out _)) { powered = false; return Broker; }
            availableResources.TryGetValue("ElectricCharge", out double ec);
            powered = ec > 1e-3;
            resourceChangeRequest.Add(new KeyValuePair<string, double>("ElectricCharge", -ecRate));
            return Broker;
        }

        void FixedUpdate()
        {
            if (!HighLogic.LoadedSceneIsFlight || vessel == null) return;
            double ut = Planetarium.GetUniversalTime();
            double dt = lastUT < 0 ? 0 : ut - lastUT;
            lastUT = ut;
            if (!CanObserve(vessel, target, out CelestialBody body, out string why)) status = why;
            else if (!powered) status = Status.NoPower;
            else if (dt > 0) status = Survey.Record(vessel, body, RateMBps, dt);
        }

        void Update()
        {
            if (HighLogic.LoadedSceneIsFlight && Time.frameCount % 15 == 0) Refresh();
        }

        // ---- Kerbalism, ship not loaded ------------------------------------------------------------

        // Found by Kerbalism by this exact signature; runs for unloaded ships with the time since the last call.
        public static string BackgroundUpdate(Vessel v, ProtoPartSnapshot part_snapshot, ProtoPartModuleSnapshot module_snapshot,
            PartModule proto_part_module, Part proto_part, Dictionary<string, double> availableResources,
            List<KeyValuePair<string, double>> resourceChangeRequest, double elapsed_s)
        {
            var prefab = proto_part_module as ModuleObservatoryTelescope;
            if (prefab == null || module_snapshot?.moduleValues == null) return Broker;
            string tgt = module_snapshot.moduleValues.GetValue("target") ?? "";
            string st;
            if (!CanObserve(v, tgt, out CelestialBody body, out string why)) st = why;
            else
            {
                availableResources.TryGetValue("ElectricCharge", out double ec);
                resourceChangeRequest.Add(new KeyValuePair<string, double>("ElectricCharge", -prefab.ecRate));
                st = ec > 1e-3 ? Survey.Record(v, body, prefab.RateMBps, elapsed_s) : Status.NoPower;
            }
            module_snapshot.moduleValues.SetValue("status", st, true);
            return Broker;
        }
    }
}
