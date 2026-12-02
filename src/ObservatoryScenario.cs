using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace PhilsObservatory
{
    // Phil's Observatory's part of a save: which bodies a ship has visited, the contract weights it
    // set aside, the last whole % it announced for each body, and whether the one-time start ran.
    // Every few seconds it reads each body's survey from Kerbalism and sets what the map shows.
    [KSPScenario(ScenarioCreationOptions.AddToAllGames, GameScenes.SPACECENTER, GameScenes.TRACKSTATION, GameScenes.FLIGHT, GameScenes.EDITOR)]
    public class ObservatoryScenario : ScenarioModule
    {
        public static ObservatoryScenario Instance { get; private set; }

        public readonly HashSet<string> Visited = new HashSet<string>();
        readonly Dictionary<string, int> savedWeights = new Dictionary<string, int>();
        readonly Dictionary<string, int> announced = new Dictionary<string, int>();
        bool startDone;
        public bool StandingDown { get; private set; }   // ResearchBodies is installed: leave bodies alone

        static readonly VesselType[] notShips =
        {
            VesselType.Debris, VesselType.SpaceObject, VesselType.Unknown, VesselType.Flag,
            VesselType.DeployedScienceController, VesselType.DeployedSciencePart, VesselType.DroppedPart
        };

        public override void OnLoad(ConfigNode node)
        {
            Visited.Clear(); savedWeights.Clear(); announced.Clear();
            startDone = node.HasValue("startDone") && bool.TryParse(node.GetValue("startDone"), out bool sd) && sd;
            foreach (string v in node.GetValues("visited")) Visited.Add(v);
            ConfigNode w = node.GetNode("CONTRACT_WEIGHTS");
            if (w != null)
                foreach (ConfigNode.Value v in w.values)
                    if (int.TryParse(v.value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)) savedWeights[v.name] = n;
            ConfigNode a = node.GetNode("ANNOUNCED");
            if (a != null)
                foreach (ConfigNode.Value v in a.values)
                    if (int.TryParse(v.value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)) announced[v.name] = n;
        }

        public override void OnSave(ConfigNode node)
        {
            node.AddValue("startDone", startDone);
            foreach (string v in Visited.OrderBy(x => x)) node.AddValue("visited", v);
            ConfigNode w = node.AddNode("CONTRACT_WEIGHTS");
            foreach (KeyValuePair<string, int> kv in savedWeights) w.AddValue(kv.Key, kv.Value);
            ConfigNode a = node.AddNode("ANNOUNCED");
            foreach (KeyValuePair<string, int> kv in announced) a.AddValue(kv.Key, kv.Value);
        }

        public override void OnAwake()
        {
            Instance = this;
            ObservatoryConfig.Load();
            Survey.ClearCache();
            if (!Survey.Scaled) Survey.ScaleScience();
        }

        void Start()
        {
            if (HighLogic.CurrentGame != null && HighLogic.CurrentGame.Mode == Game.Modes.SANDBOX)
            {
                StandingDown = true;   // nothing to research in sandbox: every body as KSP shows it
                Visibility.ShowAll();  // (bodies are shared by every save: undo what a career set)
                return;
            }
            if (AssemblyLoader.loadedAssemblies.Any(a => a.name == "ResearchBodies"))
            {
                StandingDown = true;
                Debug.LogWarning(ObservatoryConfig.Log + "ResearchBodies is installed: Phil's Observatory leaves bodies alone until it's removed");
                ScreenMessages.PostScreenMessage("Phil's Observatory: ResearchBodies is still installed. Remove it, or the two will fight over which planets you can see.", 12f, ScreenMessageStyle.UPPER_CENTER);
                return;
            }
            GameEvents.onVesselSOIChanged.Add(OnSoi);
            GameEvents.onGameSceneLoadRequested.Add(OnSceneRequested);
            StartCoroutine(Begin());
        }

        void OnDestroy()
        {
            GameEvents.onVesselSOIChanged.Remove(OnSoi);
            GameEvents.onGameSceneLoadRequested.Remove(OnSceneRequested);
            if (Instance == this) Instance = null;
        }

        // Other mods put their own material back on a body (Parallax at each scene start, Kopernicus when it loads a
        // texture): ours goes back on the same frame.
        void LateUpdate() => BodyLook.Keep();

        // Leaving the game: every body back as KSP shows it, for the main menu and whatever save comes next.
        // (An instance method: KSP's GameEvents need an object behind each handler.)
        void OnSceneRequested(GameScenes to)
        {
            if (to == GameScenes.MAINMENU) Visibility.ShowAll();
        }

        // Applies what the map shows now (also used by the in-game check).
        public void Refresh() => Tick(false);

        IEnumerator Begin()
        {
            // Kerbalism loads its science database with the save; give it a moment.
            yield return null;
            yield return null;
            if (!startDone) RunStart();
            Tick(false);
            InvokeRepeating(nameof(TickRepeating), 3f, 3f);
        }

        void TickRepeating() => Tick(true);

        // The one-time start (PHILS_OBSERVATORY_START): only for a save that was already being played
        // with ResearchBodies, or one older than a day of game time. A new game starts with nothing.
        void RunStart()
        {
            if (ObservatoryConfig.Start.Count == 0) { startDone = true; return; }
            Game g = HighLogic.CurrentGame;
            bool hadRb = g != null && g.scenarios.Any(p => p.moduleName == "ResearchBodies");
            bool old = Planetarium.GetUniversalTime() > ObservatoryConfig.DaySeconds;
            if (!hadRb && !old)
            {
                startDone = true;
                Debug.Log(ObservatoryConfig.Log + "Start: new game, starting values not used");
                return;
            }
            // Kerbalism's science database must be loaded first; if a survey isn't there yet, try again next time.
            foreach (string name in ObservatoryConfig.Start.Keys)
            {
                CelestialBody sb = FlightGlobals.GetBodyByName(name);
                if (sb != null && ObservatoryConfig.IsStudyable(sb) && Survey.Subject(sb) == null) return;
            }
            startDone = true;
            foreach (KeyValuePair<string, double> kv in ObservatoryConfig.Start)
            {
                CelestialBody b = FlightGlobals.GetBodyByName(kv.Key);
                if (b != null && ObservatoryConfig.IsStudyable(b)) Survey.MarkHome(b, kv.Value);
                if (b != null) announced[b.name] = Survey.Shown(Survey.PercentHome(b));
            }
            Debug.Log(ObservatoryConfig.Log + $"Start done (had ResearchBodies: {hadRb})");
        }

        void OnSoi(GameEvents.HostedFromToAction<Vessel, CelestialBody> e)
        {
            if (e.host == null || e.to == null || notShips.Contains(e.host.vesselType)) return;
            Visit(e.to, e.host);
        }

        void Visit(CelestialBody b, Vessel by)
        {
            if (!ObservatoryConfig.IsStudyable(b) || Visited.Contains(b.name)) return;
            Visited.Add(b.name);
            Visibility.Apply(b, Survey.Shown(Survey.PercentHome(b)), true, savedWeights);
            string n = ObservatoryConfig.Name(b);
            Message($"{by?.GetDisplayName() ?? "A ship"} reached {n}'s sphere of influence: {n} is fully on the map now. Its 100 science still comes from telescope data.");
        }

        public bool IsFull(CelestialBody b) => ObservatoryConfig.IsKnown(b) || Visited.Contains(b.name);

        void Tick(bool announce)
        {
            if (StandingDown || FlightGlobals.Bodies == null) return;
            if (!startDone) RunStart();
            // Any ship sitting in a body's sphere of influence counts as a visit, loaded or not.
            if (FlightGlobals.Vessels != null)
                foreach (Vessel v in FlightGlobals.Vessels)
                    if (v != null && v.mainBody != null && !notShips.Contains(v.vesselType) && v.situation != Vessel.Situations.PRELAUNCH)
                        Visit(v.mainBody, v);

            foreach (CelestialBody b in FlightGlobals.Bodies)
            {
                if (!ObservatoryConfig.IsManaged(b)) continue;
                bool full = IsFull(b);
                int shown = ObservatoryConfig.IsStudyable(b) ? Survey.Shown(Survey.PercentHome(b)) : 0;
                Visibility.Apply(b, shown, full, savedWeights);
                if (!ObservatoryConfig.IsStudyable(b)) continue;
                announced.TryGetValue(b.name, out int was);
                if (shown > was)
                {
                    if (announce) Announce(b, was, shown, full);
                    announced[b.name] = shown;
                }
            }
        }

        void Announce(CelestialBody b, int was, int now, bool full)
        {
            string n = ObservatoryConfig.Name(b);
            if (was < 100 && now >= 100) Message($"{n} survey complete: all of it has reached KSC, and its science is paid.");
            else if (was < 50 && now >= 50 && !full) Message($"Half of the {n} survey is home: its name and orbit are on the map now, and you can target it.");
            else if (was < 1 && now >= 1 && !full) Message($"The first {n} survey data reached KSC: it shows on the map as a blurry dot.");
        }

        static void Message(string text)
        {
            ScreenMessages.PostScreenMessage(text, 8f, ScreenMessageStyle.UPPER_CENTER);
            Debug.Log(ObservatoryConfig.Log + text);
        }
    }

    // Scales each survey's science at the main menu, once a session, as soon as the bodies exist.
    // (The scenario does it again when a save loads, in case it couldn't here.)
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class ObservatoryBoot : MonoBehaviour
    {
        IEnumerator Start()
        {
            ObservatoryConfig.Load();
            float t0 = Time.realtimeSinceStartup;
            while ((FlightGlobals.Bodies == null || FlightGlobals.Bodies.Count == 0) && Time.realtimeSinceStartup - t0 < 30) yield return null;
            if (FlightGlobals.Bodies != null && FlightGlobals.Bodies.Count > 0) Survey.ScaleScience();
            Destroy(this);
        }
    }
}
