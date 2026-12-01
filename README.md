# 🕷️ MonsterLabZ
### Community Compatibility Patch for Valheim 1.0.21

Explore Valheim with new monsters and encounters! This community-maintained patch updates **MonsterLabZFix 3.0.12** for compatibility with **Valheim 1.0.21**.

> **Important:** This is a compatibility patch, not a new content pack. All original creatures, locations, and assets belong to the original author.

## 🔗 Original Projects

- **Original Mod:** [MonsterLabZ](https://thunderstore.io/c/valheim/p/MonsterLabZ/MonsterLabZ/)
- **Previous Compatibility Patch:** [MonsterLabZFix](https://thunderstore.io/c/valheim/p/MonsterLabZFix/MonsterLabZ/)

**Original Author:** DefendYourBase  
All credit for the original mod and its assets goes to the original author.

## ✨ Features

### 🗺️ Zone locations on existing worlds (3.0.20)

Valheim bakes location instances once (`LocationsGenerated`). MLZ sites such as **SpiderCave01** (Frigga trail scroll) are then absent on worlds created without those types. Full `genloc` would wipe the location map. This patch:

- Widens SpiderCave01 from 500–1000 m of spawn (already generated on old worlds) to 2000–10000 m.
- On the **server**, `Cjayride.MLZHeroicAltars` places missing MLZ sites (Frigga/Balder/Ash Queen, etc.) including **generated** empty zones (`PlaceInGeneratedZones`, default true).

### 🐾 Creature Spawn Adjustments

- **Jumping Spider & Tree Spider** — Spawn in the Black Forest instead of the Meadows.
- **Lightning Storms** — Spawn in the Plains during thunderstorms instead of the Meadows.
- **Creature Manager** — Unset creature biomes default to `None`, preventing unintended spawns in the Meadows.

### 🛠️ Valheim 1.0.21 Compatibility

- Updated `ML_PlantGrow` to implement `Hoverable.GetHoverOffset()`, fixing script instantiation and prefab registration issues.
- Updated `EffectList.Create` calls for hit-area sound effects, plant growth, and ship water-force handling.
- Uses the current six-argument `EffectList.Create` method, including `ZDOID`.

### ⚔️ Fuling Ship (3.0.19)

- The boat is **`ML_GoblinShip`** (config section **`[Fuling Ship]`**).
- It can spawn after **Moder is dead**, by day, at the **edge of Plains** over **ocean depth 15–20**, in **MeadowsClearSkies** weather, max **1** ship, **10%** chance per spawn check, check interval **1000** seconds.
- Boarding Fulings now roll **0 / 1 / 2 stars** (50% / 35% / 15%). Starred crew have **2× or 3×** health.

### ⚡ Performance (3.0.18)

- Texture-scroll effects use `sharedMaterial` so they do not instance extra materials every time they run.
- Trigger scripts use `CompareTag` instead of allocating tag-string compares.
- Empty per-frame `Update` callbacks were removed.

### 🔊 Spider Sound Controls

Adjust spider hit and death sound volume—including sounds from Frigga and spider eggs—through `MonsterLabZ.cfg`.

- **Configuration section:** `Spider Sounds`
- **Default volume:** `0.35`

## 🔨 Building (maintainers)

The game loads **`MonsterLabZ.dll`** (assembly name `MonsterLabZ`, BepInEx GUID `MonsterLabZ`). Patches are applied with the Cecil tool under `Patcher/`, not by compiling `Cjayride.MonsterLabz_cjayfix.csproj` (that produces a tiny stub DLL and will not load in Valheim).

From the project root:

```powershell
.\build.ps1
```

Output: `MonsterLabZ.dll` and `dist\MonsterLabZ_cjayfix-3.0.19.zip`.

## 📦 Requirements

- **Valheim:** 1.0.21
- **BepInEx:** [BepInExPack Valheim 5.4.2360](https://thunderstore.io/c/valheim/p/denikson/BepInExPack_Valheim/)

## 📥 Installation

1. Install the mod on **both your client and dedicated server**.
2. Remove any other `MonsterLabZ` or `MonsterLabZFix` DLL files to prevent duplicate copies.
3. Launch Valheim and allow the configuration file to be generated.
4. Configure additional creature spawns as desired.

### ⚙️ Configuration

**Existing `MonsterLabZ.cfg` files:** Your existing biome settings are preserved.

To apply the updated biome defaults, remove the existing biome entries or delete the configuration file before launching the game again.

Only a selection of creatures is enabled by default. To configure additional spawns, use **Spawn That** or the official BepInEx Configuration Manager.

[**Official BepInEx Configuration Manager**](https://valheim.thunderstore.io/package/Azumatt/Official_BepInEx_ConfigurationManager/)

## ⚠️ Notes & Troubleshooting

**Missing prefab hash warnings**

Warnings may persist in existing worlds if objects were saved while the plugin was broken. Testing in a new world is the cleanest way to verify compatibility.

**Future compatibility**

This package is a community compatibility patch. If the original author releases an updated version of MonsterLabZ that supports Valheim 1.0, consider switching back to the original release.

---

*MonsterLabZ is the work of DefendYourBase. This community patch provides compatibility updates and does not claim ownership of the original content or assets.*
