# Phil's Observatory

> **This is a fork** of [phillipnutt/phils-observatory](https://github.com/phillipnutt/phils-observatory) with KSP-style windows,
> also written by Claude. The features are Phil Nutt's. It installs in place of the original, in the same folder,
> and uses the same saves; don't install both. On Linux, `Tools/build.sh` builds it.

> **This mod was written by an AI.** Every line of code and these docs were
> written by Claude, Anthropic's AI, at Phil Nutt's direction. Phil designed it
> and play-tests it, but he isn't a programmer and no human has reviewed the
> code.

A Kerbal Space Program 1.12 mod for finding and studying the planets and moons
in a career. It replaces ResearchBodies. There's no observatory building and no
aiming: your Tracking Station level decides which bodies you can study, and
telescopes in space collect a survey of each one. A body's % is how much of its
survey has reached the Space Center. It's one of Phil's mods, alongside
[Phil's Hangar](https://github.com/phillipnutt/phils-hangar) and
[Phil's Toolbar Sorter](https://github.com/phillipnutt/phils-toolbar-sorter),
and shares their look.

## How it plays

- **The window:** the toolbar button (an orange telescope, with the small rocket
  P all of Phil's mods carry) opens Phil's Observatory at the Space Center, in
  the Tracking Station and in flight. **Bodies** lists every planet and moon
  with its %, its science, the telescopes on it and what the map shows of it.
  **Telescopes** lists every telescope in flight, its target and what it's
  doing. **How it works** has the rules.
- **Pick a target in the telescope's right-click menu.** "Choose target…" opens
  a picker: each body's %, the other telescopes on it, and how many days it
  would take with this one added. There's no aiming.
- **A telescope observes whenever it's in space with power and room on the
  ship's drives,** even while you fly something else.
- **A body's % is how much of its 5 GB survey has reached KSC,** sent by antenna
  or brought home in a recovered craft. Data still on a telescope doesn't count
  yet. Kerbalism carries the survey as one of its own files, so it needs drive
  space, power and a connection like any other science.
- **Telescopes on the same body add up.** Two Survey telescopes finish a body in
  15 days instead of 30.
- **Your Tracking Station level decides what you can study.** Level 1: Minmus,
  Moho, Eve, Duna. Level 2 adds Ike, Gilly and Dres. Level 3 adds Jool, its five
  moons and Eeloo. The Sun, Kerbin and the Mun are known from the start. Any
  telescope can study any open body; bigger telescopes are faster.
- **Each body is worth 100 science,** paid as its data reaches KSC: 1 science for
  every 1%. Your career's science-reward setting scales it, as it does all
  science.
- **What the map shows grows with the %.** At 0% it's only a dark shape, with
  no name, icon or orbit line. From 1% it's a blurry picture, still unnamed. At
  50% you get its name and orbit line and can target it. It sharpens at 30, 50,
  70 and 90% (grey until 50%, colour after). KSP always draws the planet, so
  Phil's Observatory draws it with a blurred copy of the body's own colour map,
  or a plain ball of its colour until that map has loaded.
- **Flying into a body's sphere of influence puts it fully on the map at once.**
  Its science still comes only from telescope data.
- **The antenna or relay usually sets the pace, not the telescope.** A telescope
  collects 4 to 15 kB/s, but antennas send less: under Kerbalism and RemoteTech a
  Communotron 16 sends 3.2 kB/s and an HG-5 5.4 kB/s at full signal, less with
  distance, and nothing without a link. The survey waits on the ship's drives,
  and the telescope pauses when they're full. The Telescopes tab shows each
  telescope's link and what it's sending.
- **Recovering the ship is the quick route home:** everything on its drives
  reaches KSC at once.
- **When a body's whole survey is collected,** its telescopes stop and say so.
  Pick them a new target.
- KSP's own contracts stay off a body until its name is on the map.

## The telescopes

| Telescope | Full survey alone | Collects | Drive | Power | Tech | Price |
|---|---|---|---|---|---|---|
| PO-1 Spotter | 60 days | 3.9 kB/s | 250 MB | 0.3 EC/s | Space Exploration | 19,500 |
| PO-2 Survey | 30 days | 7.7 kB/s | 500 MB | 0.6 EC/s | Scientific Tech | 30,000 |
| PO-3 Deep Field | 15 days | 15.4 kB/s | 1 GB | 1.2 EC/s | Advanced Science Tech | 75,000 |

The PO-1 is a small probe of its own (probe core, reaction wheel, RCS; its
built-in antenna only reaches 3 km). The PO-2 and PO-3 go on a probe with power
and an antenna. Days are KSP days (6 hours on Kerbin time).

## Install

Copy `GameData/PhilsObservatory` into your KSP `GameData` folder.

- **Needs** [Kerbalism](https://github.com/Kerbalism/Kerbalism) 3.x with a
  science config (KerbalismConfig).
- **Works with** RemoteTech, Kopernicus and Parallax Continued. ProgressiveCBMaps
  isn't needed.
- **Replaces ResearchBodies: remove it.** While ResearchBodies is installed,
  Phil's Observatory leaves the bodies alone and says so. The PO-1 Spotter keeps
  the TB-75M's part name, so a TB-75M already in flight keeps flying once
  ResearchBodies is gone; it becomes a PO-1 with no target. Switch to it once,
  then choose a target.
- ResearchBodies contracts still in a save are cleaned up when it loads: an
  accepted one is withdrawn (no penalty, no refund), finished ones stay in the
  history.
- Doesn't need Tarsier Space Technology. Tarsier's own telescopes and their
  picture experiments keep working beside these.

## Settings

`GameData/PhilsObservatory/PhilsObservatory.cfg`: the survey size, the science
per body, the bodies known from the start, and the Tracking Station level that
opens each body. Each studyable body needs a survey experiment in
`Experiments/Surveys.cfg` (written by `Tools/Make-Surveys.ps1`).

A modpack can give a save that was already being played with ResearchBodies a
starting point, used once when Phil's Observatory first loads that save, for
example `PHILS_OBSERVATORY_START { Minmus = 10 }`. It counts as already at KSC
and pays no science. New games start from nothing.

## Under the hood

- The telescope part module records its target's Kerbalism file through
  Kerbalism's own hooks for other mods' parts (`ResourceUpdate` when the ship is
  loaded, `BackgroundUpdate` when it isn't), so Kerbalism handles power, drives,
  transmission, recovery and science. No Harmony patches.
- Each body has its own Kerbalism experiment, `PhilsObservatory_<body>`, whose
  only subject is the body in space. The plugin scales each one's science at the
  main menu so every body pays the same.
- What the map shows uses KSP's own body discovery levels, the same way
  ResearchBodies did. Under 90% the body's far-away sphere gets a material of
  Phil's Observatory's own with a blurred copy of its colour map; it's put back
  every frame if another mod (Parallax, Kopernicus) puts theirs back.
- When a save loads, before its contracts do, ResearchBodies' contract entries
  that only ResearchBodies could read are removed.

## Credits and licences

- Code: MIT, see [LICENSE](LICENSE).
- The three telescope models are borrowed and recolored. See
  [LICENSE-ART.md](LICENSE-ART.md): the TB-75M from ResearchBodies (simon56modder
  / Well, CC BY-NC-SA 4.0) and Tarsier Space Technology's Space Telescope and
  Deep Space Telescope (tobyb121, MIT).
- Thanks to JPLRepo for ResearchBodies and ProgressiveCBMaps, which showed how
  to hide and reveal bodies, and to the Kerbalism team.
