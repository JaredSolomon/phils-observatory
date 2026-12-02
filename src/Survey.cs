using System;
using System.Collections.Generic;
using UnityEngine;

namespace PhilsObservatory
{
    // The link to Kerbalism. Each studyable body has one Kerbalism experiment, "PhilsObservatory_<body>",
    // with a single subject: the body itself, in space ("InSpaceHigh", no biomes). A telescope records
    // that subject's file wherever the telescope is, so the data is about the target, not about where
    // the ship is. Kerbalism stores it, sends it (RemoteTech included), recovers it and pays its science;
    // this class only reads how much has reached KSC.
    public static class Survey
    {
        public const string Prefix = "PhilsObservatory_";
        static readonly Dictionary<string, KERBALISM.SubjectData> cache = new Dictionary<string, KERBALISM.SubjectData>();

        public static string ExperimentId(CelestialBody b) => Prefix + b.name;

        public static void ClearCache() => cache.Clear();

        public static KERBALISM.SubjectData Subject(CelestialBody b)
        {
            if (b == null) return null;
            if (cache.TryGetValue(b.name, out KERBALISM.SubjectData s) && s != null) return s;
            try
            {
                KERBALISM.ExperimentInfo info = KERBALISM.ScienceDB.GetExperimentInfo(ExperimentId(b));
                if (info == null) return null;
                var where = new KERBALISM.Situation(b.flightGlobalsIndex, KERBALISM.ScienceSituation.InSpaceHigh, KERBALISM.Situation.agnosticBiomeIndex);
                s = KERBALISM.ScienceDB.GetSubjectData(info, where);
            }
            catch (Exception e)
            {
                Debug.LogWarning(ObservatoryConfig.Log + "No survey subject for " + b.name + ": " + e.Message);
                s = null;
            }
            if (s != null) cache[b.name] = s;
            return s;
        }

        static double Clamp(double v) => double.IsNaN(v) ? 0 : Math.Max(0, Math.Min(1, v));

        // Share of the survey that has reached KSC, 0..100.
        public static double PercentHome(CelestialBody b)
        {
            KERBALISM.SubjectData s = Subject(b);
            return s == null ? 0 : 100 * Clamp(s.PercentRetrieved);
        }

        // Share collected anywhere (at KSC plus on drives and in transit), 0..100.
        public static double PercentCollected(CelestialBody b)
        {
            KERBALISM.SubjectData s = Subject(b);
            return s == null ? 0 : 100 * Math.Max(Clamp(s.PercentCollectedTotal), Clamp(s.PercentRetrieved));
        }

        // The whole percentage shown to the player (never rounded up to a step not yet reached).
        public static int Shown(double percent) => (int)Math.Floor(percent + 1e-6);

        public static double SizeMB(CelestialBody b)
        {
            KERBALISM.SubjectData s = Subject(b);
            return s != null && s.ExpInfo.DataSize > 0 ? s.ExpInfo.DataSize : ObservatoryConfig.SurveyMB;
        }

        public static double ScienceHome(CelestialBody b) => Subject(b)?.ScienceRetrievedInKSC ?? 0;
        public static double ScienceMax(CelestialBody b) => Subject(b)?.ScienceMaxValue ?? ObservatoryConfig.SciencePerBody;

        // Kerbalism values a subject at scienceCap × the career's science multiplier × the body's
        // "in space high" multiplier. Each body is worth the same here, so each survey's cap is divided
        // by its body's multiplier. dataScale moves with it so the file stays SurveyMB in size, whichever
        // runs first (Kerbalism reads baseValue × dataScale once, at its start).
        public static bool Scaled { get; private set; }

        public static void ScaleScience()
        {
            if (FlightGlobals.Bodies == null || FlightGlobals.Bodies.Count == 0) return;
            int done = 0;
            foreach (CelestialBody b in ObservatoryConfig.StudyableBodies())
            {
                ScienceExperiment exp = ResearchAndDevelopment.GetExperiment(ExperimentId(b));
                if (exp == null) { Debug.LogWarning(ObservatoryConfig.Log + "Missing experiment " + ExperimentId(b)); continue; }
                double mult = b.scienceValues != null && b.scienceValues.InSpaceHighDataValue > 0 ? b.scienceValues.InSpaceHighDataValue : 1;
                float cap = (float)(ObservatoryConfig.SciencePerBody / mult);
                exp.scienceCap = cap;
                exp.baseValue = cap;
                exp.dataScale = (float)(ObservatoryConfig.SurveyMB / cap);
                done++;
            }
            Scaled = done > 0;
            Debug.Log(ObservatoryConfig.Log + $"Science scaled for {done} surveys ({ObservatoryConfig.SciencePerBody} each before the career's multiplier)");
        }

        // Counts data as already at KSC without paying science for it (the one-time start for a save
        // that used ResearchBodies). Kerbalism's RetrieveScience moves the subject on; with crediting
        // switched off for the call, nothing is added to the R&D pool.
        public static void MarkHome(CelestialBody b, double percent)
        {
            KERBALISM.SubjectData s = Subject(b);
            if (s == null) { Debug.LogWarning(ObservatoryConfig.Log + "Can't start " + b.name + ": no survey subject"); return; }
            double want = s.ScienceMaxValue * percent / 100, have = s.ScienceRetrievedInKSC;
            if (want <= have + 1e-6) return;
            bool before = KERBALISM.API.preventScienceCrediting;
            try
            {
                KERBALISM.API.preventScienceCrediting = true;
                s.RetrieveScience(want - have, false, null, null);
            }
            finally { KERBALISM.API.preventScienceCrediting = before; }
            Debug.Log(ObservatoryConfig.Log + $"Start: {b.name} set to {percent}% at KSC (no science paid)");
        }

        // ---- Recording -----------------------------------------------------------------------------

        // Records dt seconds of a telescope's data about body onto the ship's drives. Returns the
        // status code: Observing when data went down, else why not.
        public static string Record(Vessel v, CelestialBody body, double rateMBps, double dt)
        {
            KERBALISM.SubjectData s = Subject(body);
            if (s == null) return Status.NoSurvey;
            double size = SizeMB(body);
            double left = size * (1 - Math.Max(Clamp(s.PercentCollectedTotal), Clamp(s.PercentRetrieved)));
            if (left <= 1e-6) return Clamp(s.PercentRetrieved) >= 1 - 1e-9 ? Status.Done : Status.Collected;
            if (!KERBALISM.DB.TryGetVesselData(v, out KERBALISM.VesselData vd) || vd == null) return Status.NoSurvey;
            double amount = Math.Min(rateMBps * dt, left);
            if (amount <= 0) return Status.Observing;
            KERBALISM.Drive drive = KERBALISM.Drive.FileDrive(vd, amount);
            if (drive == null) return Status.DriveFull;
            amount = Math.Min(amount, drive.FileCapacityAvailable());
            if (amount <= 1e-9) return Status.DriveFull;
            return drive.Record_file(s, amount, true, false) ? Status.Observing : Status.DriveFull;
        }
    }

    // Status codes a telescope keeps in its save, and what the player reads for each.
    public static class Status
    {
        public const string Idle = "idle", Observing = "observing", NoPower = "nopower", NotSpace = "notspace",
            DriveFull = "drivefull", Collected = "collected", Done = "done", Locked = "locked", NoSurvey = "nosurvey";

        public static string Text(string code, CelestialBody target)
        {
            string t = ObservatoryConfig.Name(target);
            switch (code)
            {
                case Observing: return "Observing " + t;
                case NoPower: return "No power";
                case NotSpace: return "Needs to be in space";
                case DriveFull: return "Drive full: waiting for the antenna";
                case Collected: return "All " + t + " data collected";
                case Done: return t + " survey complete";
                case Locked: return t + " needs Tracking Station level " + ObservatoryConfig.LevelFor(target);
                case NoSurvey: return "Survey not ready";
                default: return "Idle: choose a target";
            }
        }

        // The short form for lists, and whether it's good, waiting, or stopped.
        public static int Mood(string code)
        {
            switch (code)
            {
                case Observing: return 0;
                case DriveFull: case Collected: case Done: return 1;
                case Idle: return 3;
                default: return 2;
            }
        }
    }
}
