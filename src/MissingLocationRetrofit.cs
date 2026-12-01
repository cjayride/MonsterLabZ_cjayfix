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

                int have = (int)countMethod.Invoke(zs, new object[] { loc });
                if (have >= loc.m_quantity)
                {
                    log.Add(name + ": already " + have + "/" + loc.m_quantity);
                    continue;
                }

                Log("Retrofit placing " + name + " (" + have + "/" + loc.m_quantity + ")"
                    + (includeGenerated ? " including generated zones that have no location yet." : " ungenerated zones only."));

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

                int spawned = SpawnUnpackedInGeneratedZones(zs, name);
                int after = (int)countMethod.Invoke(zs, new object[] { loc });
                log.Add(name + ": " + after + "/" + loc.m_quantity
                    + (after > have ? " placed" : " still missing")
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
