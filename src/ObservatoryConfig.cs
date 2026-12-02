using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using KSP.Localization;
using UnityEngine;

[assembly: KSPAssembly("PhilsObservatory", 0, 1)]
[assembly: KSPAssemblyDependency("Kerbalism", 3, 0)]

namespace PhilsObservatory
{
    // What GameData/PhilsObservatory/PhilsObservatory.cfg says: the survey's size and science, the
    // bodies known from the start, and the Tracking Station level that opens each other body.
    // Bodies in neither list are left alone (shown as KSP shows them).
    public static class ObservatoryConfig
    {
        public const string Log = "[PhilsObservatory] ";

        public static double SurveyMB = 5000;
        public static double SciencePerBody = 100;
        public static readonly List<string> Known = new List<string>();
        public static readonly List<string> Order = new List<string>();                        // studyable bodies, in list order
        public static readonly Dictionary<string, int> Levels = new Dictionary<string, int>();  // body → Tracking Station level
        public static readonly Dictionary<string, Color> Colors = new Dictionary<string, Color>();
        // One-time starting percentages for a save that used ResearchBodies (PHILS_OBSERVATORY_START).
        public static readonly Dictionary<string, double> Start = new Dictionary<string, double>();

        static bool loaded;

        public static void Load()
        {
            if (loaded || GameDatabase.Instance == null) return;
            loaded = true;
            foreach (ConfigNode n in GameDatabase.Instance.GetConfigNodes("PHILS_OBSERVATORY"))
            {
                SurveyMB = Num(n, "surveyMB", SurveyMB);
                SciencePerBody = Num(n, "sciencePerBody", SciencePerBody);
                foreach (string k in n.GetValues("KNOWN"))
                    if (!Known.Contains(k.Trim())) Known.Add(k.Trim());
                foreach (ConfigNode b in n.GetNodes("BODY"))
                {
                    string name = b.GetValue("name")?.Trim();
                    if (string.IsNullOrEmpty(name)) continue;
                    if (!Order.Contains(name)) Order.Add(name);
                    Levels[name] = Math.Max(1, (int)Num(b, "level", 1));
                    if (b.HasValue("color") && ColorUtility.TryParseHtmlString(b.GetValue("color").Trim(), out Color c)) Colors[name] = c;
                }
            }
            foreach (ConfigNode n in GameDatabase.Instance.GetConfigNodes("PHILS_OBSERVATORY_START"))
                foreach (ConfigNode.Value v in n.values)
                    if (double.TryParse(v.value, NumberStyles.Float, CultureInfo.InvariantCulture, out double pct))
                        Start[v.name.Trim()] = Math.Max(0, Math.Min(100, pct));
            Debug.Log(Log + $"Settings: survey {SurveyMB} MB and {SciencePerBody} science per body; known {string.Join(", ", Known.ToArray())}; " +
                      $"{Order.Count} studyable bodies; {Start.Count} starting values");
        }

        static double Num(ConfigNode n, string key, double fallback) =>
            n.HasValue(key) && double.TryParse(n.GetValue(key), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fallback;

        public static bool IsKnown(CelestialBody b) => b != null && Known.Contains(b.name);
        public static bool IsStudyable(CelestialBody b) => b != null && Levels.ContainsKey(b.name);
        public static bool IsManaged(CelestialBody b) => IsKnown(b) || IsStudyable(b);
        public static int LevelFor(CelestialBody b) => b != null && Levels.TryGetValue(b.name, out int l) ? l : int.MaxValue;
        public static int MaxLevel => Levels.Count == 0 ? 1 : Levels.Values.Max();

        public static IEnumerable<CelestialBody> StudyableBodies()
        {
            foreach (string name in Order)
            {
                CelestialBody b = FlightGlobals.GetBodyByName(name);
                if (b != null) yield return b;
            }
        }

        public static Color ColorFor(CelestialBody b) => b != null && Colors.TryGetValue(b.name, out Color c) ? c : new Color(0.75f, 0.78f, 0.84f);

        // The Tracking Station's level, 1 to 3. Outside career every body is open.
        public static int TrackingLevel()
        {
            Game g = HighLogic.CurrentGame;
            if (g == null || g.Mode != Game.Modes.CAREER) return MaxLevel;
            try
            {
                float f = ScenarioUpgradeableFacilities.GetFacilityLevel(SpaceCenterFacility.TrackingStation);
                int steps = ScenarioUpgradeableFacilities.GetFacilityLevelCount(SpaceCenterFacility.TrackingStation);
                return Math.Max(1, Mathf.RoundToInt(f * steps) + 1);
            }
            catch (Exception e)
            {
                Debug.LogWarning(Log + "Couldn't read the Tracking Station level: " + e.Message);
                return 1;
            }
        }

        public static bool IsOpen(CelestialBody b) => IsStudyable(b) && LevelFor(b) <= TrackingLevel();

        // KSP's day (6 hours on Kerbin time, 24 on Earth time).
        public static double DaySeconds
        {
            get
            {
                try { return KSPUtil.dateTimeFormatter != null ? Math.Max(1, KSPUtil.dateTimeFormatter.Day) : 21600; }
                catch { return 21600; }
            }
        }

        // "Moon of Kerbin", "Planet", "Dwarf planet" is too fine to tell from orbits, so just planet or moon.
        public static string Kind(CelestialBody b)
        {
            if (b == null) return "";
            if (b.referenceBody == null || b.referenceBody == b) return "Star";
            return b.referenceBody.referenceBody == b.referenceBody ? "Planet" : "Moon of " + b.referenceBody.displayName.LocalizeRemoveGender();
        }

        public static string Name(CelestialBody b) => b == null ? "" : b.displayName.LocalizeRemoveGender();
    }
}
