# Changelog

## Fork, unreleased

- Clicks on its windows no longer reach what's behind them, including the click that closes one.
- The Observatory window and the target picker use KSP's own graphics, font and text colors, so they look like other KSP windows and
  follow UI themes such as ZTheme.
- Plainer: no banner title bars, count badges or all-capitals labels. Every function is still there.
- A telescope with a long part name no longer runs over its own row.

## 0.1.2 (not released)

- The Telescopes tab shows each telescope's link to KSC, how fast its survey is
  being sent and how much is waiting, and the target's % at KSC to one decimal.
- Corrected "How it works": the antenna or relay, not the telescope, usually sets
  the pace (an HG-5 does not keep up with every telescope), and recovering the
  ship is the quick route. "Drives full" now says it's the ship's drives.
- Target choices are written to KSP.log.

## 0.1.1 (not released)

From the first play-test.

- Bodies under 90% are now drawn blurry by Phil's Observatory itself, so they
  stay blurry with Parallax Continued and Kopernicus installed (a 10% Minmus
  showed sharp). ProgressiveCBMaps isn't needed any more.
- ResearchBodies contracts left in a save no longer fail with a penalty and an
  error window: an accepted one is withdrawn (no penalty, no refund), finished
  ones stay in the history.
- The Telescopes tab counts a telescope on a ship saved before Phil's Observatory
  (a ResearchBodies TB-75M, now a PO-1) and says to switch to it once.
- The Telescopes tab's two texts no longer overlap when no telescope is in flight.

## 0.1.0 (not released)

First version. Replaces ResearchBodies.

- A toolbar window (Space Center, Tracking Station, flight): every planet and moon
  with its %, science, telescopes and what the map shows; every telescope in
  flight; and the rules.
- The Tracking Station level opens bodies: Minmus, Moho, Eve and Duna at level 1;
  Ike, Gilly and Dres at 2; Jool, its moons and Eeloo at 3.
- Three telescopes: PO-1 Spotter (60 days for a survey alone), PO-2 Survey (30)
  and PO-3 Deep Field (15). Choose a target in the part menu; no aiming. They work
  while you fly something else, and several on one body add up.
- Each body's survey is a 5 GB Kerbalism file worth 100 science, paid as it
  reaches KSC. The % at KSC decides what the map shows: a dark nameless shape, a blurry picture,
  then name, orbit and targeting at 50%. Entering a body's sphere of influence
  shows it fully at once.
- KSP's own contracts stay off a body until its name is on the map.
- A one-time starting point for saves that used ResearchBodies
  (PHILS_OBSERVATORY_START), counted as already home with no science paid.
