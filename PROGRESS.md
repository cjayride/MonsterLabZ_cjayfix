# MonsterLabZ cjayfix

## Goal
Add Fuling Ship crew star-level variety and document spawn likelihood.

## Status
Completed. Version 3.0.19 patches boat crew `SetLevel` after spawn.

## Findings
- Prefab `ML_GoblinShip`, config `[Fuling Ship]`.
- Spawn: Plains edge, ocean depth 15-20, day, MeadowsClearSkies, KilledModer, chance 10, interval 1000s, max 1.
- Original crew spawn was always level 1 (no stars). Ship itself had Can have stars = On.
- Health = base * Character level (1/2/3).

## Output
- DLL: `D:\AI-Agent-Projects\cjaycraft\Cjayride.MonsterLabz_cjayfix\MonsterLabZ.dll`
- ZIP: `D:\AI-Agent-Projects\cjaycraft\Cjayride.MonsterLabz_cjayfix\dist\MonsterLabZ_cjayfix-3.0.19.zip`

## Next
- In-game: confirm starred Fulings on a Fuling Ship after Moder.
