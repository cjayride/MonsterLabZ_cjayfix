# MonsterLabZ locations on existing worlds

## Goal
Explain missing SpiderCave01 (Frigga) / other MLZ ZoneSystem sites on the live world, or add a safe retrofit.

## Status
Overlay **1.0.10**: dry-land check uses sea Y **30 + MinLandAltitude**. StealSlots no longer overwrites a just-placed MLZ site (1.0.9 put Frigga then Balder stole the same zone → trail miss). Place at WorldGenerator height, not Y=0. (was comparing world height to 8, so ocean floors counted as land). HP multiplier default **3** (was 5). Overlay **1.0.11**.

## Status (prior)
Implemented 3.0.20 retrofit (ungenerated zones only). Documented root cause.

## Findings
- Location **types** register every session via `LocationManager.Location` in `MonsterLabZ.Locations` / `OceanLocations` (`dybassets`).
- Location **instances** are baked once. `ZoneSystem.GenerateLocationsIfNeeded` returns immediately when `LocationsGenerated` is true. Server log `_tmp_serverlog`: MLZ 3.0.17 loaded, `ZoneSystem.Load => Loaded 12,300 locations`, Jotunn `Injecting 9 custom locations` (EVA, not MLZ).
- SpiderCave01: Count=1, Black Forest, **500–1000 m from world center**. Vanilla placement **skips `IsZoneGenerated`**. Spawn ring is always generated on a played world → Frigga cannot appear without widening range + per-type generate.
- Full `GenerateLocations()` is unsafe (rebuilds the whole location set). Per-type `GenerateLocationsTimeSliced(ZoneLocation)` only `RegisterLocation`s into empty, ungenerated zones.
- cjayfix spawn-table changes: GreenSpider/TreeSpider → Black Forest, lightning storm → Plains, default creature biome None. **No location spawn-table edits** before 3.0.20. Surtr `LavaChamber` is not a ZoneLocation (altar on deposit prefab).

## Changes
- Patcher: SpiderCave01 SpawnDistance 2000–10000.
- Overlay `MissingLocationRetrofit` 1.0.2: `PlaceInGeneratedZones` (default true) spoofs `IsZoneGenerated` during per-type place, then `SpawnLocation` for unplaced copies in generated zones. Still skips zones that already have a location. Surtr/Kraken are not ZoneLocations.
- Pack cfg `cjayride.MLZHeroicAltars.cfg` `[World]` keys.

## Next
Install `Cjayride.MLZHeroicAltars.dll` + patched `MonsterLabZ.dll` on **server**, restart, grep log `MissingLocationRetrofit` / `Retrofit placing SpiderCave01`. Trail scroll should pin after ungenerated BF exists. If log says `type not registered`, asset bundle failed (not a bake issue).
