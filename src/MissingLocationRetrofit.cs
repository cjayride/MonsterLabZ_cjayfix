using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace MonsterLabZ
{
    internal static class MissingLocationRetrofit
    {
        static readonly string[] LocationNames =
        {
            "SpiderCave01",
            "Balder_Altar",
            "AshHuldraQueen_Altar",
            "AshlandsCave_01",
            "AshlandsCave_02",
            "Mystical_Well0",
            "ML_ShipWreck02",
            "ML_ShipWreck03",
        };

        static bool _queued;
        static bool _ignoreGeneratedSkip;

        internal static void Register(Harmony harmony)
        {
            MethodInfo load = AccessTools.Method(typeof(ZoneSystem), "Load");
            if (load == null)
            {
                BepInEx.Logging.Logger.CreateLogSource("MonsterLabZ").LogWarning("MissingLocationRetrofit: ZoneSystem.Load not found.");
                return;
            }

            harmony.Patch(load, postfix: new HarmonyMethod(typeof(MissingLocationRetrofit), nameof(AfterLoad)));

            MethodInfo isGen = AccessTools.Method(typeof(ZoneSystem), "IsZoneGenerated");
            if (isGen != null)
            {
                harmony.Patch(isGen, prefix: new HarmonyMethod(typeof(MissingLocationRetrofit), nameof(SkipGeneratedCheck)));
            }
        }

        static bool SkipGeneratedCheck(ref bool __result)
        {
            if (!_ignoreGeneratedSkip)
            {
                return true;
            }

            __result = false;
            return false;
        }

        static void AfterLoad()
        {
            if (_queued || !HeroicAltarConfiguration.RetrofitMissingLocations)
            {
                return;
            }

            if (ZNet.instance != null && !ZNet.instance.IsServer())
            {
                return;
            }

            if (HeroicAltarPlugin.Instance == null)
            {
                return;
            }

            _queued = true;
            HeroicAltarPlugin.Instance.StartCoroutine(Run());
        }

        static IEnumerator Run()
        {
            yield return new WaitForSeconds(2f);

            ZoneSystem zs = ZoneSystem.instance;
            if (zs == null)
            {
                yield break;
            }

            WidenSpiderCave(zs);

            MethodInfo sliced = AccessTools.Method(
                typeof(ZoneSystem),
                "GenerateLocationsTimeSliced",
                new[] { typeof(ZoneSystem.ZoneLocation), typeof(Stopwatch), typeof(ZPackage) });
            MethodInfo countMethod = AccessTools.Method(typeof(ZoneSystem), "CountNrOfLocation", new[] { typeof(ZoneSystem.ZoneLocation) });
            if (sliced == null || countMethod == null)
            {
                Log("MissingLocationRetrofit: ZoneSystem location helpers not found.");
                yield break;
            }

            bool includeGenerated = HeroicAltarConfiguration.PlaceInGeneratedZones;
            var log = new List<string>();
            for (int i = 0; i < LocationNames.Length; i++)
            {
                string name = LocationNames[i];
                ZoneSystem.ZoneLocation loc = FindLocation(zs, name);
                if (loc == null || !loc.m_enable)
                {
                    log.Add(name + ": type not registered");
                    continue;
                }

                Heightmap.Biome nativeBiome = loc.m_biome;
                RelaxFilters(loc);
                loc.m_biome = nativeBiome;

                RemoveInvalidPlacements(zs, loc);

                int have = (int)countMethod.Invoke(zs, new object[] { loc });
                if (have >= loc.m_quantity)
                {
                    log.Add(name + ": already " + have + "/" + loc.m_quantity);
                    continue;
                }

                bool anywhere = HeroicAltarConfiguration.ForcePlaceAnywhere;
                Log("Retrofit placing " + name + " (" + have + "/" + loc.m_quantity + ")"
                    + (anywhere ? " ForcePlaceAnywhere (any biome/zone, steal slots)." : includeGenerated ? " generated empty zones." : " ungenerated only."));

                int stolen = 0;
                int spawned = 0;
                if (!anywhere)
                {
                    _ignoreGeneratedSkip = includeGenerated;
                    try
                    {
                        var sw = new Stopwatch();
                        var pkg = new ZPackage();
                        object routine = sliced.Invoke(zs, new object[] { loc, sw, pkg });
                        if (routine is IEnumerator enumerator)
                        {
                            yield return zs.StartCoroutine(enumerator);
                        }
                    }
                    finally
                    {
                        _ignoreGeneratedSkip = false;
                    }

                    spawned = SpawnUnpackedInGeneratedZones(zs, name);
                }

                int after = (int)countMethod.Invoke(zs, new object[] { loc });
                if (after < loc.m_quantity)
                {
                    stolen = StealSlots(zs, loc, loc.m_quantity - after, anywhere);
                    after = (int)countMethod.Invoke(zs, new object[] { loc });
                    spawned += SpawnUnpackedInGeneratedZones(zs, name);
                }

                log.Add(name + ": " + after + "/" + loc.m_quantity
                    + (after > have ? " placed" : " still missing")
                    + (stolen > 0 ? ", stole " + stolen + " unused/occupied zone slots" : "")
                    + (spawned > 0 ? ", spawned " + spawned + " into generated zones" : ""));
            }

            Log("MissingLocationRetrofit done. Surtr/Kraken have no ZoneLocation (Surtr is LavaChamber inside Ashlands content, Kraken is an ocean spawn). "
                + string.Join("; ", log.ToArray()));
        }

        static int SpawnUnpackedInGeneratedZones(ZoneSystem zs, string prefabName)
        {
            MethodInfo spawn = AccessTools.Method(typeof(ZoneSystem), "SpawnLocation");
            MethodInfo getZone = AccessTools.Method(typeof(ZoneSystem), "GetZone", new[] { typeof(Vector3) });
            MethodInfo isGen = AccessTools.Method(typeof(ZoneSystem), "IsZoneGenerated");
            FieldInfo dictField = AccessTools.Field(typeof(ZoneSystem), "m_locationInstances");
            if (spawn == null || getZone == null || isGen == null || dictField == null)
            {
                return 0;
            }

            if (!(dictField.GetValue(zs) is IDictionary dict))
            {
                return 0;
            }

            Type spawnModeType = AccessTools.Inner(typeof(ZoneSystem), "SpawnMode");
            object full = spawnModeType == null ? 0 : Enum.ToObject(spawnModeType, 0);
            int n = 0;
            var keys = new ArrayList(dict.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                object key = keys[i];
                object boxed = dict[key];
                if (!(boxed is ZoneSystem.LocationInstance inst))
                {
                    continue;
                }

                if (inst.m_placed || inst.m_location == null || inst.m_location.m_prefabName != prefabName)
                {
                    continue;
                }

                object zoneId = getZone.IsStatic
                    ? getZone.Invoke(null, new object[] { inst.m_position })
                    : getZone.Invoke(zs, new object[] { inst.m_position });

                bool generated = zoneId != null && (bool)isGen.Invoke(zs, new object[] { zoneId });
                if (!generated)
                {
                    continue;
                }

                if (IsLandBossLocation(prefabName) && !IsDryLand(zs, inst.m_position))
                {
                    continue;
                }

                if (TooCloseToOtherHeroic(dict, inst.m_position, prefabName))
                {
                    continue;
                }

                int seed = UnityEngine.Random.Range(0, 99999);
                spawn.Invoke(zs, new object[]
                {
                    inst.m_location,
                    seed,
                    inst.m_position,
                    Quaternion.identity,
                    full,
                    new List<GameObject>(),
                    true
                });
                inst.m_placed = true;
                dict[key] = inst;
                n++;
            }

            return n;
        }

        static int StealSlots(ZoneSystem zs, ZoneSystem.ZoneLocation loc, int need, bool anywhere)
        {
            if (need <= 0 || loc == null)
            {
                return 0;
            }

            MethodInfo getZone = AccessTools.Method(typeof(ZoneSystem), "GetZone", new[] { typeof(Vector3) });
            MethodInfo register = AccessTools.Method(typeof(ZoneSystem), "RegisterLocation");
            FieldInfo dictField = AccessTools.Field(typeof(ZoneSystem), "m_locationInstances");
            if (getZone == null || register == null || dictField == null || !(dictField.GetValue(zs) is IDictionary dict))
            {
                return 0;
            }

            float min = HeroicAltarConfiguration.MinDistanceFromWorldCenter;
            if (min < 500f)
            {
                min = 500f;
            }

            float max = 20000f;
            int placed = 0;
            placed += StealPass(zs, loc, dict, getZone, register, min, max, need, unplacedOnly: true, anywhere: false);
            if (placed < need)
            {
                placed += StealPass(zs, loc, dict, getZone, register, min, max, need - placed, unplacedOnly: false, anywhere: false);
            }

            if (placed < need && anywhere)
            {
                placed += StealPass(zs, loc, dict, getZone, register, min, max, need - placed, unplacedOnly: true, anywhere: true);
                if (placed < need)
                {
                    placed += StealPass(zs, loc, dict, getZone, register, min, max, need - placed, unplacedOnly: false, anywhere: true);
                }
            }

            return placed;
        }

        static int StealPass(
            ZoneSystem zs,
            ZoneSystem.ZoneLocation loc,
            IDictionary dict,
            MethodInfo getZone,
            MethodInfo register,
            float min,
            float max,
            int need,
            bool unplacedOnly,
            bool anywhere)
        {
            int placed = 0;
            const int extent = 170;
            const float zone = 64f;
            int startR = (int)(min / zone);
            if (startR < 1)
            {
                startR = 1;
            }

            for (int r = startR; r <= extent && placed < need; r++)
            {
                for (int ix = -r; ix <= r && placed < need; ix++)
                {
                    TryStealCell(zs, loc, dict, getZone, register, min, max, anywhere, unplacedOnly, ix, -r, zone, ref placed, need);
                    if (r != 0)
                    {
                        TryStealCell(zs, loc, dict, getZone, register, min, max, anywhere, unplacedOnly, ix, r, zone, ref placed, need);
                    }
                }

                for (int iy = -r + 1; iy <= r - 1 && placed < need; iy++)
                {
                    TryStealCell(zs, loc, dict, getZone, register, min, max, anywhere, unplacedOnly, -r, iy, zone, ref placed, need);
                    TryStealCell(zs, loc, dict, getZone, register, min, max, anywhere, unplacedOnly, r, iy, zone, ref placed, need);
                }
            }

            return placed;
        }

        static void TryStealCell(
            ZoneSystem zs,
            ZoneSystem.ZoneLocation loc,
            IDictionary dict,
            MethodInfo getZone,
            MethodInfo register,
            float min,
            float max,
            bool anywhere,
            bool unplacedOnly,
            int ix,
            int iy,
            float zone,
            ref int placed,
            int need)
        {
            if (placed >= need)
            {
                return;
            }

            Vector3 pos = new Vector3(ix * zone + zone * 0.5f, 0f, iy * zone + zone * 0.5f);
            float dist = new Vector2(pos.x, pos.z).magnitude;
            if (dist < min || dist > max)
            {
                return;
            }

            if (!anywhere && WorldGenerator.instance != null)
            {
                Heightmap.Biome biome = WorldGenerator.instance.GetBiome(pos);
                if ((biome & loc.m_biome) == 0)
                {
                    return;
                }
            }

            if (HasPlayerBuild(pos) || (IsLandBossLocation(loc.m_prefabName) && !IsDryLand(zs, pos)))
            {
                return;
            }

            if (TooCloseToOtherHeroic(dict, pos, loc.m_prefabName))
            {
                return;
            }

            object zoneId = getZone.IsStatic
                ? getZone.Invoke(null, new object[] { pos })
                : getZone.Invoke(zs, new object[] { pos });
            if (zoneId == null)
            {
                return;
            }

            if (dict.Contains(zoneId))
            {
                object boxed = dict[zoneId];
                if (!(boxed is ZoneSystem.LocationInstance inst))
                {
                    return;
                }

                if (inst.m_location != null && inst.m_location.m_prefabName == loc.m_prefabName)
                {
                    return;
                }

                if (IsManagedLocation(inst.m_location != null ? inst.m_location.m_prefabName : null))
                {
                    return;
                }

                if (unplacedOnly && inst.m_placed)
                {
                    return;
                }

                dict.Remove(zoneId);
            }

            SetLandHeight(zs, ref pos);
            register.Invoke(zs, new object[] { loc, pos, false });
            placed++;
            Log("Retrofit assigned " + loc.m_prefabName + " at " + pos.ToString("F0")
                + (anywhere ? " (ForcePlaceAnywhere)" : unplacedOnly ? " (unplaced slot)" : " (replaced slot)"));
        }

        static bool IsManagedLocation(string prefabName)
        {
            if (string.IsNullOrEmpty(prefabName))
            {
                return false;
            }

            for (int i = 0; i < LocationNames.Length; i++)
            {
                if (LocationNames[i] == prefabName)
                {
                    return true;
                }
            }

            return false;
        }

        static bool IsUniqueHeroic(string prefabName)
        {
            return prefabName == "SpiderCave01"
                || prefabName == "Balder_Altar"
                || prefabName == "AshHuldraQueen_Altar";
        }

        static int UniquePriority(string prefabName)
        {
            if (prefabName == "SpiderCave01")
            {
                return 0;
            }

            if (prefabName == "Balder_Altar")
            {
                return 1;
            }

            if (prefabName == "AshHuldraQueen_Altar")
            {
                return 2;
            }

            return 10;
        }

        static float SpacingFor(string a, string b)
        {
            if (IsUniqueHeroic(a) && IsUniqueHeroic(b))
            {
                return HeroicAltarConfiguration.MinDistanceBetweenHeroicSites;
            }

            if (IsLandBossLocation(a) && IsLandBossLocation(b))
            {
                return Mathf.Max(400f, HeroicAltarConfiguration.MinDistanceBetweenHeroicSites * 0.5f);
            }

            return 0f;
        }

        static bool TooCloseToOtherHeroic(IDictionary dict, Vector3 pos, string selfName)
        {
            if (dict == null || !IsLandBossLocation(selfName))
            {
                return false;
            }

            foreach (object boxed in dict.Values)
            {
                if (!(boxed is ZoneSystem.LocationInstance inst) || inst.m_location == null)
                {
                    continue;
                }

                string other = inst.m_location.m_prefabName;
                if (other == selfName)
                {
                    continue;
                }

                float need = SpacingFor(selfName, other);
                if (need <= 0f)
                {
                    continue;
                }

                float d = Vector2.Distance(
                    new Vector2(pos.x, pos.z),
                    new Vector2(inst.m_position.x, inst.m_position.z));
                if (d < need)
                {
                    return true;
                }
            }

            return false;
        }

        static bool TooCloseToHigherPriorityHeroic(IDictionary dict, Vector3 pos, string selfName)
        {
            if (dict == null || !IsLandBossLocation(selfName))
            {
                return false;
            }

            int selfPri = UniquePriority(selfName);
            foreach (object boxed in dict.Values)
            {
                if (!(boxed is ZoneSystem.LocationInstance inst) || inst.m_location == null)
                {
                    continue;
                }

                string other = inst.m_location.m_prefabName;
                if (other == selfName)
                {
                    continue;
                }

                if (UniquePriority(other) >= selfPri)
                {
                    continue;
                }

                float need = SpacingFor(selfName, other);
                if (need <= 0f)
                {
                    continue;
                }

                float d = Vector2.Distance(
                    new Vector2(pos.x, pos.z),
                    new Vector2(inst.m_position.x, inst.m_position.z));
                if (d < need)
                {
                    return true;
                }
            }

            return false;
        }

        static void DespawnLoadedLocation(Vector3 pos, string prefabName)
        {
            if (HasPlayerBuild(pos))
            {
                Log("Left spawned " + prefabName + " in place (player builds nearby).");
                return;
            }

            Location loc = Location.GetZoneLocation(pos);
            if (loc == null)
            {
                loc = Location.GetLocation(pos, true);
            }

            if (loc == null)
            {
                return;
            }

            string n = loc.gameObject.name;
            if (n.IndexOf(prefabName, StringComparison.OrdinalIgnoreCase) < 0)
            {
                return;
            }

            UnityEngine.Object.Destroy(loc.gameObject);
            Log("Despawned loaded " + prefabName + " so it can be relocated.");
        }

        static bool IsLandBossLocation(string prefabName)
        {
            if (string.IsNullOrEmpty(prefabName))
            {
                return false;
            }

            return prefabName == "SpiderCave01"
                || prefabName == "Balder_Altar"
                || prefabName == "AshHuldraQueen_Altar"
                || prefabName == "AshlandsCave_01"
                || prefabName == "AshlandsCave_02"
                || prefabName == "Mystical_Well0";
        }

        static void SetLandHeight(ZoneSystem zs, ref Vector3 pos)
        {
            float gen = 0f;
            if (WorldGenerator.instance != null)
            {
                gen = WorldGenerator.instance.GetHeight(pos.x, pos.z);
            }

            float ground = zs != null ? zs.GetGroundHeight(pos) : gen;
            pos.y = ground > 1f ? Mathf.Max(ground, gen) : gen;
        }

        static bool IsDryLand(ZoneSystem zs, Vector3 pos)
        {
            float[] ox = { 0f, 32f, -32f, 0f, 0f, 48f, -48f, 32f, -32f };
            float[] oz = { 0f, 0f, 0f, 32f, -32f, 0f, 0f, 32f, -32f };
            for (int i = 0; i < ox.Length; i++)
            {
                Vector3 sample = new Vector3(pos.x + ox[i], pos.y, pos.z + oz[i]);
                if (!IsDrySample(zs, sample))
                {
                    return false;
                }
            }

            return true;
        }

        static bool IsDrySample(ZoneSystem zs, Vector3 pos)
        {
            if (WorldGenerator.instance != null)
            {
                Heightmap.Biome biome = WorldGenerator.instance.GetBiome(pos);
                if (biome == Heightmap.Biome.Ocean)
                {
                    return false;
                }
            }

            float water = 30f;
            if (zs != null)
            {
                water = zs.m_waterLevel;
            }

            float minY = water + HeroicAltarConfiguration.MinLandAltitude;
            float gen = 0f;
            if (WorldGenerator.instance != null)
            {
                gen = WorldGenerator.instance.GetHeight(pos.x, pos.z);
            }

            float ground = zs != null ? zs.GetGroundHeight(pos) : gen;
            float y = gen;
            if (ground > 1f)
            {
                y = Mathf.Max(ground, gen);
            }

            return y >= minY;
        }

        static void RemoveInvalidPlacements(ZoneSystem zs, ZoneSystem.ZoneLocation loc)
        {
            FieldInfo dictField = AccessTools.Field(typeof(ZoneSystem), "m_locationInstances");
            if (loc == null || dictField == null || !(dictField.GetValue(zs) is IDictionary dict))
            {
                return;
            }

            float min = HeroicAltarConfiguration.MinDistanceFromWorldCenter;
            var drop = new ArrayList();
            foreach (object key in dict.Keys)
            {
                object boxed = dict[key];
                if (!(boxed is ZoneSystem.LocationInstance inst) || inst.m_location == null)
                {
                    continue;
                }

                if (inst.m_location.m_prefabName != loc.m_prefabName)
                {
                    continue;
                }

                float dist = new Vector2(inst.m_position.x, inst.m_position.z).magnitude;
                bool wet = IsLandBossLocation(loc.m_prefabName) && !IsDryLand(zs, inst.m_position);
                bool stacked = TooCloseToHigherPriorityHeroic(dict, inst.m_position, loc.m_prefabName);
                if (dist < min || wet || stacked)
                {
                    drop.Add(key);
                    string why = wet
                        ? " underwater/ocean"
                        : stacked
                            ? " overlapping another MLZ heroic"
                            : " too close to spawn (" + dist.ToString("0") + " m)";
                    Log("Removing " + loc.m_prefabName + why);
                    DespawnLoadedLocation(inst.m_position, loc.m_prefabName);
                }
            }

            for (int i = 0; i < drop.Count; i++)
            {
                dict.Remove(drop[i]);
            }
        }

        static bool HasPlayerBuild(Vector3 pos)
        {
            if (!HeroicAltarConfiguration.SkipPlayerBuiltZones)
            {
                return false;
            }

            Collider[] hits = Physics.OverlapSphere(pos, 40f);
            if (hits == null)
            {
                return false;
            }

            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i] == null)
                {
                    continue;
                }

                if (hits[i].GetComponentInParent<PrivateArea>() != null
                    || hits[i].GetComponentInParent<CraftingStation>() != null
                    || hits[i].GetComponentInParent<Bed>() != null)
                {
                    return true;
                }

                Piece piece = hits[i].GetComponentInParent<Piece>();
                if (piece != null && piece.GetCreator() != 0L)
                {
                    return true;
                }
            }

            return false;
        }

        static void RelaxFilters(ZoneSystem.ZoneLocation loc)
        {
            if (loc == null || !HeroicAltarConfiguration.ForcePlaceAnywhere)
            {
                return;
            }

            loc.m_biomeArea = (Heightmap.BiomeArea)3;
            loc.m_minDistanceFromCenter = 0f;
            loc.m_maxDistanceFromCenter = 20000f;
            loc.m_minDistance = 0f;
            loc.m_maxDistance = 20000f;
            loc.m_minAltitude = HeroicAltarConfiguration.MinLandAltitude;
            loc.m_maxAltitude = 5000f;
            loc.m_minDistanceFromSimilar = IsUniqueHeroic(loc.m_prefabName)
                ? HeroicAltarConfiguration.MinDistanceBetweenHeroicSites
                : 400f;
            loc.m_inForest = false;
            loc.m_minTerrainDelta = 0f;
            loc.m_maxTerrainDelta = 9999f;
            loc.m_surroundCheckVegetation = false;
            loc.m_unique = false;
        }

        static void WidenSpiderCave(ZoneSystem zs)
        {
            ZoneSystem.ZoneLocation loc = FindLocation(zs, "SpiderCave01");
            if (loc == null)
            {
                return;
            }

            float min = HeroicAltarConfiguration.SpiderCaveMinDistance;
            float max = HeroicAltarConfiguration.SpiderCaveMaxDistance;
            loc.m_minDistanceFromCenter = min;
            loc.m_maxDistanceFromCenter = max;
            loc.m_minDistance = min;
            loc.m_maxDistance = max;
        }

        static ZoneSystem.ZoneLocation FindLocation(ZoneSystem zs, string prefabName)
        {
            List<ZoneSystem.ZoneLocation> locs = zs.m_locations;
            if (locs == null)
            {
                return null;
            }

            for (int i = 0; i < locs.Count; i++)
            {
                ZoneSystem.ZoneLocation loc = locs[i];
                if (loc != null && loc.m_prefabName == prefabName)
                {
                    return loc;
                }
            }

            return null;
        }

        static void Log(string msg)
        {
            BepInEx.Logging.Logger.CreateLogSource("MonsterLabZ").LogInfo(msg);
        }
    }
}
