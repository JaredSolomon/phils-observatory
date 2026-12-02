using System;
using System.Collections.Generic;
using Contracts;
using UnityEngine;

namespace PhilsObservatory
{
    // What the player can see of a body, from the share of its survey at KSC:
    //   0%        not on the map (KSP's Presence level)
    //   1% - 49%  a blurry dot with no name or orbit line (Appearance)
    //   50% +     everything: name, orbit line, targetable (Owned)
    // A known body, or one a ship has visited (entered its sphere of influence), shows everything.
    // BodyLook draws the body itself blurry or sharp in steps.
    // These are KSP's own discovery levels, the same ResearchBodies used.
    public static class Visibility
    {
        public static DiscoveryLevels LevelFor(int shown, bool full) =>
            full || shown >= 50 ? DiscoveryLevels.Owned : shown >= 1 ? DiscoveryLevels.Appearance : DiscoveryLevels.Presence;

        // Detail steps (BodyLook): 1 a dark grey blur ... 6 the body as KSP draws it. A 0% body gets 1: KSP always
        // draws the sphere, so it stays a dark shape with no name, icon or orbit line.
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
            BodyLook.Set(b, Detail(shown, full));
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
            }
            BodyLook.ShowAll();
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

}
