using System;
using System.Linq;
using UnityEngine;

namespace PhilsObservatory
{
    // ResearchBodies' contracts in a save, once ResearchBodies is gone. Its four contract types (Contract
    // Configurator contracts) carry entries only ResearchBodies' code can read: its two behaviours and three
    // requirements. Contract Configurator reads those before it notices the contract type is gone, throws, shows its
    // error window and fails the contract, charging the failure penalty (play-test 12-02: -75,000 funds).
    // Even without the error, Contract Configurator fails an accepted contract whose type is gone, with the penalty.
    //
    // So when a save loads (after KSP has read it and before any of its parts load), this strips those entries,
    // and marks an accepted ResearchBodies contract as offered: Contract Configurator then withdraws it, as it does
    // any offered contract whose type is gone. No error window, no penalty, no refund. Finished ones stay in the
    // contract history. Nothing is done while ResearchBodies is installed.
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    public class ResearchBodiesContracts : MonoBehaviour
    {
        static readonly string[] Types = { "RB_TelescopeResearchBody", "RB_ResearchBody", "RB_SearchSkies", "RB_TeleScopeSearchSkies" };
        static readonly string[] Requirements = { "ObservatoryLevel", "RBUndiscoveredBodies", "RBResearchBodies" };

        void Awake()
        {
            if (AssemblyLoader.loadedAssemblies.Any(a => a.name == "ResearchBodies")) { Destroy(this); return; }
            DontDestroyOnLoad(this);
            GameEvents.onGameStateCreated.Add(OnGameCreated);
        }

        void OnDestroy() => GameEvents.onGameStateCreated.Remove(OnGameCreated);

        // An instance method: KSP's GameEvents need an object behind each handler.
        void OnGameCreated(Game game)
        {
            try
            {
                ConfigNode cs = game?.scenarios?.FirstOrDefault(p => p.moduleName == "ContractSystem")?.GetData();
                ConfigNode list = cs?.GetNode("CONTRACTS");
                if (list != null) Clean(list);
            }
            catch (Exception e) { Debug.LogWarning(ObservatoryConfig.Log + "ResearchBodies contracts: " + e.Message); }
        }

        // Public for the in-game check.
        public static int Clean(ConfigNode contracts)
        {
            int n = 0;
            foreach (ConfigNode c in contracts.nodes)
            {
                if (c.name != "CONTRACT" && c.name != "CONTRACT_FINISHED") continue;
                bool rb = c.GetValue("type") == "ConfiguredContract" && Types.Contains(c.GetValue("subtype"));
                bool rbParts = c.GetNodes("BEHAVIOUR").Any(IsRbBehaviour) || c.GetNodes("REQUIREMENT").Any(IsRbRequirement);
                if (!rb && !rbParts) continue;
                foreach (ConfigNode b in c.GetNodes("BEHAVIOUR").Where(IsRbBehaviour).ToArray()) c.RemoveNode(b);
                foreach (ConfigNode r in c.GetNodes("REQUIREMENT").Where(IsRbRequirement).ToArray()) c.RemoveNode(r);
                string state = c.GetValue("state");
                string what = $"ResearchBodies contract '{c.GetValue("subtype")}' ({state})";
                if (rb && state == "Active")
                {
                    c.SetValue("state", "Offered");
                    Debug.Log(ObservatoryConfig.Log + what + ": ResearchBodies is gone, so it will be withdrawn (no penalty)");
                }
                else Debug.Log(ObservatoryConfig.Log + what + ": removed the parts only ResearchBodies could read");
                n++;
            }
            return n;
        }

        static bool IsRbBehaviour(ConfigNode b) => (b.GetValue("type") ?? "").StartsWith("ResearchBodies.", StringComparison.Ordinal);
        static bool IsRbRequirement(ConfigNode r) => Requirements.Contains(r.GetValue("type"));
    }
}
