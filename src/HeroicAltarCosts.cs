using HarmonyLib;
using UnityEngine;

namespace MonsterLabZ
{
    public static class HeroicAltarCosts
    {
        public static void Register(Harmony harmony)
        {
            harmony.Patch(
                AccessTools.Method(typeof(ObjectDB), "Awake"),
                postfix: new HarmonyMethod(typeof(HeroicAltarCosts), nameof(AfterDb)));
            harmony.Patch(
                AccessTools.Method(typeof(ZNetScene), "Awake"),
                postfix: new HarmonyMethod(typeof(HeroicAltarCosts), nameof(AfterScene)));
            harmony.Patch(
                AccessTools.Method(typeof(OfferingBowl), "Awake"),
                postfix: new HarmonyMethod(typeof(HeroicAltarCosts), nameof(AfterBowlAwake)));
            harmony.Patch(
                AccessTools.Method(typeof(OfferingBowl), "GetHoverText"),
                postfix: new HarmonyMethod(typeof(HeroicAltarCosts), nameof(AfterHover)));
        }

        static void AfterDb()
        {
            ApplyToPrefabs();
        }

        static void AfterScene()
        {
            ApplyToPrefabs();
        }

        static void AfterBowlAwake(OfferingBowl __instance)
        {
            BindInstance(__instance);
        }

        static void AfterHover(OfferingBowl __instance, ref string __result)
        {
            if (!BindInstance(__instance) || !TryGetCost(__instance, out ItemDrop item, out int amount) || item == null || item.m_itemData == null)
            {
                return;
            }

            string itemName = item.m_itemData.m_shared != null ? item.m_itemData.m_shared.m_name : item.name;
            if (Localization.instance != null)
            {
                itemName = Localization.instance.Localize(itemName);
            }

            string summons = SummonLabel(bossPrefabName(__instance));
            string line = "";
            if (!string.IsNullOrEmpty(summons))
            {
                line += "\n<color=yellow>Summons: " + summons + "</color>";
            }

            line += "\n<color=orange>Requires: " + amount + "x " + itemName + "</color>";
            if (!string.IsNullOrEmpty(__result) && __result.IndexOf("Summons:", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return;
            }

            __result = (__result ?? string.Empty) + line;
        }

        static void ApplyToPrefabs()
        {
            if (ZNetScene.instance == null || ObjectDB.instance == null)
            {
                return;
            }

            SetAltar("Balder_Altar", "TrophyDrake", HeroicAltarConfiguration.BalderDrakeTrophies, true);
            SetAltar("piece_offerbowl_frigga", "SpiderFang", HeroicAltarConfiguration.FriggaSpiderFangs, true);
            SetAltar("AshHuldraQueen_Altar", "TrophyAshHuldraQueen", HeroicAltarConfiguration.AshHuldraQueenTrophies, true);
            ApplySurtrDeposit(HeroicAltarConfiguration.SurtrStones);
        }

        static void ApplySurtrDeposit(int amount)
        {
            string[] altarPrefabs =
            {
                "piece_deposit_surtrstone",
                "piece_deposit_surtr",
                "location_lavachamber",
            };
            string[] itemPrefabs = { "Surtrstone", "ML_Surtrstone" };
            for (int i = 0; i < altarPrefabs.Length; i++)
            {
                for (int j = 0; j < itemPrefabs.Length; j++)
                {
                    SetAltar(altarPrefabs[i], itemPrefabs[j], amount, warnIfMissingBowl: i == 0 && j == 0);
                }
            }
        }

        static void SetAltar(string altarPrefab, string itemPrefab, int amount, bool warnIfMissingBowl)
        {
            GameObject altar = ZNetScene.instance.GetPrefab(altarPrefab);
            if (altar == null)
            {
                return;
            }

            ItemDrop item = GetItem(itemPrefab);
            OfferingBowl[] bowls = altar.GetComponentsInChildren<OfferingBowl>(true);
            if (bowls == null || bowls.Length == 0)
            {
                if (warnIfMissingBowl)
                {
                    BepInEx.Logging.Logger.CreateLogSource("MonsterLabZ").LogWarning("Heroic altar costs: no OfferingBowl on " + altarPrefab);
                }

                return;
            }

            for (int i = 0; i < bowls.Length; i++)
            {
                ApplyBowl(bowls[i], item, amount);
            }
        }

        static bool BindInstance(OfferingBowl bowl)
        {
            if (bowl == null)
            {
                return false;
            }

            string key = BowlKey(bowl);
            string boss = bowl.m_bossPrefab != null ? bowl.m_bossPrefab.name : string.Empty;

            if (Contains(key, "frigga") || Contains(key, "SpiderCave") || Contains(boss, "Spider_Boss") || Contains(boss, "Frigga"))
            {
                ApplyBowl(bowl, GetItem("SpiderFang"), HeroicAltarConfiguration.FriggaSpiderFangs);
                return true;
            }

            if (Contains(key, "balder") || Contains(boss, "NightmareDragon"))
            {
                ApplyBowl(bowl, GetItem("TrophyDrake"), HeroicAltarConfiguration.BalderDrakeTrophies);
                return true;
            }

            if (Contains(key, "huldra") || Contains(boss, "AshHuldraQueen") || Contains(boss, "ML_AshHuldraQueen"))
            {
                ApplyBowl(bowl, GetItem("TrophyAshHuldraQueen"), HeroicAltarConfiguration.AshHuldraQueenTrophies);
                return true;
            }

            if (Contains(key, "surtr") || Contains(key, "lavachamber") || Contains(boss, "Surtr"))
            {
                ItemDrop stone = GetItem("Surtrstone") ?? GetItem("ML_Surtrstone");
                ApplyBowl(bowl, stone, HeroicAltarConfiguration.SurtrStones);
                return true;
            }

            return false;
        }

        static string bossPrefabName(OfferingBowl bowl)
        {
            return bowl != null && bowl.m_bossPrefab != null ? bowl.m_bossPrefab.name : string.Empty;
        }

        static string SummonLabel(string boss)
        {
            if (Contains(boss, "Spider_Boss") || Contains(boss, "Frigga"))
            {
                return "Frigga";
            }

            if (Contains(boss, "NightmareDragon") || Contains(boss, "Balder"))
            {
                return "Balder (Nightmare Dragon)";
            }

            if (Contains(boss, "AshHuldraQueen") || Contains(boss, "Huldra"))
            {
                return "Ash Huldra Queen";
            }

            if (Contains(boss, "Surtr"))
            {
                return "Surtr";
            }

            if (string.IsNullOrEmpty(boss))
            {
                return null;
            }

            return boss.Replace("(Clone)", string.Empty).Trim();
        }

        static bool Contains(string hay, string needle)
        {
            return !string.IsNullOrEmpty(hay) && hay.IndexOf(needle, System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static string BowlKey(OfferingBowl bowl)
        {
            string s = bowl.name;
            Transform t = bowl.transform;
            for (int i = 0; i < 8 && t != null; i++)
            {
                s += " " + t.name;
                t = t.parent;
            }

            if (bowl.m_bossPrefab != null)
            {
                s += " " + bowl.m_bossPrefab.name;
            }

            return s;
        }

        static void ApplyBowl(OfferingBowl bowl, ItemDrop item, int amount)
        {
            if (bowl == null)
            {
                return;
            }

            if (item != null)
            {
                bowl.m_bossItem = item;
            }

            bowl.m_bossItems = amount;
            if (string.IsNullOrEmpty(bowl.m_useItemText) && item != null && item.m_itemData != null && item.m_itemData.m_shared != null)
            {
                string n = item.m_itemData.m_shared.m_name;
                bowl.m_useItemText = "Offer " + amount + "x " + n;
            }
        }

        static bool TryGetCost(OfferingBowl bowl, out ItemDrop item, out int amount)
        {
            item = bowl != null ? bowl.m_bossItem : null;
            amount = bowl != null ? bowl.m_bossItems : 0;
            return item != null && amount > 0;
        }

        static ItemDrop GetItem(string prefab)
        {
            if (ObjectDB.instance == null || string.IsNullOrEmpty(prefab))
            {
                return null;
            }

            GameObject go = ObjectDB.instance.GetItemPrefab(prefab);
            return go == null ? null : go.GetComponent<ItemDrop>();
        }
    }
}
