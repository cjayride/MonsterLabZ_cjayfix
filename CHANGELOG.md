# 3.0.22
- `Cjayride.MLZHeroicAltars` **1.0.12**: unique heroics (Frigga, Balder, Ash Queen altar) must be **1500 m** apart. Overlapping Balder/Frigga from the same retrofit ring is relocated; a loaded overlapping altar is despawned if no player builds.

# 3.0.21
- `Cjayride.MLZHeroicAltars` **1.0.11**: land placement uses sea level (Y 30) + `MinLandAltitude`; retrofit won't overwrite another MLZ location; placement uses terrain height. Default heroic boss HP **3×** regional vanilla (was 5×). Heroic boss HP overlay included in package.

# 3.0.20
- SpiderCave01 (Frigga) spawn ring widened from 500–1000 m to 2000–10000 m so it can land in unexplored Black Forest.
- `Cjayride.MLZHeroicAltars` 1.0.3: if vanilla placement finds no empty zone, **steal** an unused (then occupied) location slot in the right biome so Frigga/Balder/Ash sites still appear on old worlds.
- `Cjayride.MLZHeroicAltars` 1.0.2: on dedicated/server load, missing MLZ ZoneSystem instances are placed (Frigga/Balder/Ash Queen caves+altar, well, wrecks). **Generated empty zones included** (`PlaceInGeneratedZones`, default true); zones that already have a location are still skipped. Unplaced copies in generated zones are spawned immediately. Does not call full `genloc`.
- cjayfix still does not rewrite MLZ creature spawn tables except the existing spider/storm Meadows redirects.

# 3.0.19
- Fuling Ship boarding crew (`DwarfGoblin` boat prefabs) now roll star levels: 50% 0-star, 35% 1-star, 15% 2-star. Health scales with level (1x / 2x / 3x).

# 3.0.18
- Confirmed compatible with installed Valheim 1.0.21 (assembly dated 2026-10-28).
- FPS: use `Renderer.sharedMaterial` instead of `Renderer.material` for texture-scroll effects, so each billboard does not create a unique material instance (extra draw calls).
- FPS: replace per-physics-tick `collider.tag == "..."` with `CompareTag`.
- FPS: remove empty `WaterSafing.Update` so Unity does not invoke a no-op every frame.

# 3.0.17
- Changelog update.(beautify).

# 3.0.16
- Valheim 1.0.21 compatibility: `Hoverable.GetHoverOffset` and current `EffectList.Create` (6-arg, ZDOID).
- BepInEx dependency set to `denikson-BepInExPack_Valheim-5.4.2360`.
- Jumping Spider and Tree Spider no longer spawn in Meadows; they spawn in the Black Forest.
- Lightning storms no longer spawn in Meadows; they spawn in the Plains during thunderstorms.
- Creature Manager default biome is None instead of Meadows, so unset creatures do not leak into Meadows.

# 3.0.15
- Spider hit and death sounds, including Frigga and spider eggs, can be turned down in `MonsterLabZ.cfg` under Spider Sounds. Default volume is 0.35.
- `HitAreaSFX`, plant growth, and ship wave impact now call the current `EffectList.Create` method.

# 3.0.14
- Readme file update.

# 3.0.13
- Valheim 1.0 fix: `MonsterLabZ.ML_PlantGrow` now implements `Hoverable.GetHoverOffset()`, which stops `VTable setup of type MonsterLabZ.ML_PlantGrow failed` / `The script 'MonsterLabZ.ML_PlantGrow' could not be instantiated!`
- This was the cause of prefabs failing to register and the repeating `Missing prefab hash` warnings.

# 3.0.12
- patch 0.221.10

# 3.0.11
- translations encoding fixed
- link to original mod added

# 3.0.10
- Initial fixed version release
