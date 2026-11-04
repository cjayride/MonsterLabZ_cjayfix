# MonsterLabZ cjayfix

## Goal
Verify the patched MonsterLabZ DLL against the installed Valheim 1.0.21 build, then reduce load/runtime cost without changing creature content.

## Status
Completed. Version 3.0.18 is compatible with installed Valheim 1.0.21 and includes FPS IL patches.

## Findings
- Installed `valheim.exe` ProductVersion `6000.0.75f1`; `assembly_valheim.dll` last write 2026-10-28 (Patch 1.0.21).
- Patcher `check` on 3.0.18: 7668/7668 game refs resolved, vtable OK, RESULT COMPATIBLE.
- Load: `MonsterLabZ.Awake` still does all content registration; bundle cache already avoids repeat `FindObjectsOfTypeAll`.
- Runtime patches applied: `get_sharedMaterial` (3 sites), `CompareTag` (3 sites), empty `WaterSafing.Update` removed.

## Output
- DLL: `D:\AI-Agent-Projects\cjaycraft\Cjayride.MonsterLabz_cjayfix\MonsterLabZ.dll`
- ZIP: `D:\AI-Agent-Projects\cjaycraft\Cjayride.MonsterLabz_cjayfix\dist\MonsterLabZ_cjayfix-3.0.18.zip`

## Remaining
- Win32 FileVersion resource still reads 3.0.12; BepInPlugin / assembly name version is 3.0.18 (what Valheim uses).
- Custom `Ship.FixedUpdate` and tornado gravity remain the heaviest remaining tick scripts; rewriting them would change boat/VFX behavior.
