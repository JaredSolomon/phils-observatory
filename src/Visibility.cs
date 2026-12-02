using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Contracts;
using UnityEngine;

namespace PhilsObservatory
{
    // What the player can see of a body, from the share of its survey at KSC:
    //   0%        not on the map (KSP's Presence level)
    //   1% - 49%  a blurry dot with no name or orbit line (Appearance)
    //   50% +     everything: name, orbit line, targetable (Owned)
    // A known body, or one a ship has visited (entered its sphere of influence), shows everything.
    // ProgressiveCBMaps, if installed, draws the body blurry or sharp in steps.
    // These are KSP's own discovery levels, the same ResearchBodies used.
    public static class Visibility
    {
        public static DiscoveryLevels LevelFor(int shown, bool full) =>
            full || shown >= 50 ? DiscoveryLevels.Owned : shown >= 1 ? DiscoveryLevels.Appearance : DiscoveryLevels.Presence;

        // ProgressiveCBMaps' detail steps: 1 a dark, grey, blurred silhouette ... 6 full detail. Below 1% a
        // body gets 1, as ResearchBodies did. (Its level 0 was tried, 12-01: it stops blurring but KSP still
        // draws the sphere, so the body showed in full colour. Switching the sphere's renderer off didn't hide
        // it either. So a 0% body stays a dark silhouette with no name, icon or orbit line.)
        public static int Detail(int shown, bool full)
        {
            if (full || shown >= 90) return 6;
            if (shown >= 70) return 5;
            if (shown >= 50) return 4;
            if (shown >= 30) return 3;
            return shown >= 1 ? 2 : 1;
        }

        public static void Apply(CelestialBody b, int shown, bool full, Dictionary<string, int> savedWeights)
        {
            DiscoveryLevels level = LevelFor(shown, full);
            try
            {
                if (b.DiscoveryInfo != null && b.DiscoveryInfo.Level != level) b.DiscoveryInfo.SetLevel(level);
            }
            catch (Exception e) { Debug.LogWarning(ObservatoryConfig.Log + "Couldn't set " + b.name + "'s discovery level: " + e.Message); }
            Pcbm.Set(b, Detail(shown, full));
            ContractWeight(b, level == DiscoveryLevels.Owned, savedWeights);
        }

        // Everything back as KSP shows it: on the way to the main menu, and for a game Phil's Observatory
        // doesn't run in (sandbox, or ResearchBodies installed), since bodies are shared by every save.
        public static void ShowAll()
        {
            if (FlightGlobals.Bodies == null) return;
            foreach (CelestialBody b in FlightGlobals.Bodies)
            {
                if (b == null || !ObservatoryConfig.IsManaged(b)) continue;
                try { if (b.DiscoveryInfo != null && b.DiscoveryInfo.Level != DiscoveryLevels.Owned) b.DiscoveryInfo.SetLevel(DiscoveryLevels.Owned); } catch { }
                Pcbm.Set(b, 6);
            }
        }

        // KSP's own contracts stay off a body until its name is on the map. The weight it had is kept
        // (in the save) and given back when it opens.
        const int DefaultWeight = 30;

        static void ContractWeight(CelestialBody b, bool open, Dictionary<string, int> saved)
        {
            Dictionary<string, int> weights = ContractSystem.ContractWeights;
            if (weights == null || HighLogic.CurrentGame == null || HighLogic.CurrentGame.Mode != Game.Modes.CAREER) return;
            try
            {
                if (!open)
                {
                    if (!saved.ContainsKey(b.name))
                        saved[b.name] = weights.TryGetValue(b.name, out int w) && w > 0 ? w : DefaultWeight;
                    if (!weights.TryGetValue(b.name, out int now) || now != 0) ContractSystem.WeightAssignment(b.name, 0, true);
                }
                else if (saved.TryGetValue(b.name, out int back))
                {
                    ContractSystem.WeightAssignment(b.name, back, true);
                    saved.Remove(b.name);
                }
            }
            catch (Exception e) { Debug.LogWarning(ObservatoryConfig.Log + "Contract weight for " + b.name + ": " + e.Message); }
        }
    }

    // ProgressiveCBMaps through its public members, by reflection so it stays optional:
    // VisualMaps.Instance.CBVisualMapsInfo[body].setVisualLevel(n). It ignores a level it already has.
    static class Pcbm
    {
        static bool looked;
        static FieldInfo instance;
        static PropertyInfo infos;
        static MethodInfo setLevel;

        public static bool Present
        {
            get { Find(); return instance != null && infos != null && setLevel != null; }
        }

        static void Find()
        {
            if (looked) return;
            looked = true;
            foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
            {
                Type maps = a.assembly.GetType("ProgressiveCBMaps.VisualMaps", false);
                Type info = a.assembly.GetType("ProgressiveCBMaps.CelestialBodyInfo", false);
                if (maps == null || info == null) continue;
                instance = maps.GetField("Instance", BindingFlags.Public | BindingFlags.Static);
                infos = maps.GetProperty("CBVisualMapsInfo", BindingFlags.Public | BindingFlags.Instance);
                setLevel = info.GetMethod("setVisualLevel", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(int) }, null);
                Debug.Log(ObservatoryConfig.Log + "ProgressiveCBMaps " + (instance != null && infos != null && setLevel != null ? "found" : "found, but not its detail call"));
                return;
            }
            Debug.Log(ObservatoryConfig.Log + "ProgressiveCBMaps not installed: bodies won't be drawn blurry");
        }

        public static void Set(CelestialBody b, int level)
        {
            if (!Present) return;
            try
            {
                object maps = instance.GetValue(null);
                if (maps == null || !(infos.GetValue(maps, null) is IDictionary dict) || !dict.Contains(b)) return;
                object info = dict[b];
                if (info != null) setLevel.Invoke(info, new object[] { level });
            }
            catch (Exception e) { Debug.LogWarning(ObservatoryConfig.Log + "ProgressiveCBMaps detail for " + b.name + ": " + e.Message); }
        }
    }
}
