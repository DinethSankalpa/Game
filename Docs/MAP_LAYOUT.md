# Subject 22: Map Layout (agreed 2026-12-05)

This replaces **Part 2.1 (Spatial Layout & Island Bearings)** and the island placement in
**Zones 5, 6 and 8** of the Master Game Design Document. Everything else in Part 2 still applies.

```
   ISLAND 1 (main)          BRIDGE           ISLAND 2 (islet)              ~1 km of open sky              ISLAND 3 (far)
   bunker, watchtower  =================  church terrace, church    . . . . . . . . . . . . . . . .   signalman's LIGHTHOUSE
   town, camp, cave        (sky gap)      bunker, depot (under                                          + ruined city
   freight yard                           the bridge)                                                   (unreachable)
```

## The rule that drives the layout

The stranger must be **visible but unreachable**. The Morse conversation and the post-credits
twist both depend on it. There is **one lighthouse in the game**, on Island 3. No bridge, ledge
or grapple point leads there.

## Islands

| Island | Playable? | Contents | Acts |
|---|---|---|---|
| **1 – Main** | Yes | Underground bunker and watchtower (Morse card on the gallery rail), town courtyard, playground and silent building, the woods, the camp, the irradiated hollow, the cave and its bypass, the rock shelter, the workshop, and the freight yard | I–III, V, VII |
| **2 – Church islet** | Yes | Church terrace and lookout, church bunker (dead woman, batteries, Crowbar), graveyard, and the depot on a maintenance ledge **under** the bridge | IV–VI |
| **3 – Lighthouse island** | No (scenery) | The signalman's lighthouse and gallery, plus ruined city buildings | Seen from Act I; full outline revealed from the church lookout in Act VI |

## The bridge (organizer prop)

- Spans the **sky gap** between Island 1 (rock shelter side) and Island 2 (church stairs).
- **Act IV:** the deck is missing a section. The spare boards are under the bridge stairs on the Island 1 side. The first eagle dives while the player lays the boards.
- **Act V:** the tremor jams the courtyard gate on Island 1. The bridge itself stays intact.
- **Act VI:** the player uses the grappling hook from the church ridge to reach the maintenance ledge under the deck, which leads to the depot gate.
- Falling off the bridge or the outer cliffs returns the player to the last stable ledge.

## Placement rules for whoever builds it

1. Put Island 3 at a bearing of about **60°** from the watchtower and roughly **1 km** away. If 1 km is too far to read on screen, a scaled-down distance is fine.
2. Keep a **clear line of sight** between the watchtower gallery and the lighthouse gallery. Nothing should block it at night.
3. From the church lookout (Island 2), Island 3's full outline should be visible once the morning cloud lifts in Act VI.
4. Island 3 is **low-detail**: simple meshes, no colliders, no gameplay. It only needs to read as a silhouette, plus a light at the gallery.
5. Hide the lighthouse light during the day. It flashes only at night.
6. All campsites and fast-travel points are on Islands 1 and 2.

## Campsites (unchanged, now with their islands)

1. Starting bunker – Island 1 (disabled after the Act V collapse)
2. Rock shelter near the cave – Island 1, at the bridge head
3. Church bunker – Island 2 (unlocks fast travel)
4. Watchtower gallery – Island 1
