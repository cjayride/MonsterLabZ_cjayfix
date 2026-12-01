using HarmonyLib;
using UnityEngine;

namespace MonsterLabZ
{
    internal static class HeroicBossHealth
    {
        internal static void Register(Harmony harmony)
        {
            harmony.Patch(
                AccessTools.Method(typeof(ZNetScene), "Awake"),
                postfix: new HarmonyMethod(typeof(HeroicBossHealth), nameof(AfterScene)));
            harmony.Patch(
                AccessTools.Method(typeof(Character), "Awake"),
                postfix: new HarmonyMethod(typeof(HeroicBossHealth), nameof(AfterCharacter)));
        }

        static void AfterScene()
        {
            ApplyPrefabs();
        }

        static void AfterCharacter(Character __instance)
        {
            if (__instance == null)
            {
                return;
            }

            TrySet(__instance, PrefabName(__instance.gameObject));
        }

        static void ApplyPrefabs()
        {
            if (ZNetScene.instance == null)
            {
                return;
            }

            string[] names =
            {
                "Spider_Boss",
                "NightmareDragon",
                "ML_AshHuldraQueen1",
                "ML_AshHuldraQueen2",
                "ML_AshHuldraQueen3",
                "Surtr",
                "Kraken",
                "KrakenLD",
            };
            for (int i = 0; i < names.Length; i++)
            {
                GameObject go = ZNetScene.instance.GetPrefab(names[i]);
                if (go == null)
                {
                    continue;
                }

                Character ch = go.GetComponent<Character>();
                if (ch != null)
                {
                    TrySet(ch, names[i]);
                }
            }
        }

        static void TrySet(Character ch, string prefab)
        {
            float target = TargetHealth(prefab);
            if (target <= 0f || ch == null)
            {
                return;
            }

            if (Mathf.Abs(ch.m_health - target) < 1f)
            {
                return;
            }

            ch.m_health = target;
        }

        static float TargetHealth(string prefab)
        {
            float n = HeroicAltarConfiguration.HeroicHealthMultiplier;
            if (n < 1f)
            {
                n = 1f;
            }

            if (prefab == "Spider_Boss")
            {
                return Vanilla("gd_king", 2500f) * n;
            }

            if (prefab == "NightmareDragon")
            {
                return Vanilla("Dragon", 7500f) * n;
            }

            if (prefab != null && prefab.IndexOf("AshHuldraQueen", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return Vanilla("Fader", 15000f) * n;
            }

            if (prefab == "Surtr")
            {
                return Vanilla("Fader", 15000f) * n;
            }

            if (prefab == "Kraken" || prefab == "KrakenLD")
            {
                return Vanilla("Dragon", 7500f) * n;
            }

            return 0f;
        }

        static float Vanilla(string prefab, float fallback)
        {
            if (ZNetScene.instance == null)
            {
                return fallback;
            }

            GameObject go = ZNetScene.instance.GetPrefab(prefab);
            Character ch = go == null ? null : go.GetComponent<Character>();
            if (ch == null || ch.m_health < 100f)
            {
                return fallback;
            }

            return ch.m_health;
        }

        static string PrefabName(GameObject go)
        {
            if (go == null)
            {
                return string.Empty;
            }

            string n = go.name;
            const string clone = "(Clone)";
            if (n.EndsWith(clone))
            {
                n = n.Substring(0, n.Length - clone.Length).TrimEnd();
            }

            return n;
        }
    }
}
