using HarmonyLib;
using UnityEngine;

namespace MonsterLabZ
{
    public static class HeroicAltarCosts
    {
        internal static bool Applied;

        public static void Register(Harmony harmony)
        {
            harmony.Patch(
                AccessTools.Method(typeof(ObjectDB), "Awake"),
                postfix: new HarmonyMethod(typeof(HeroicAltarCosts), nameof(AfterObjectDbAwake)));
        }

        static void AfterObjectDbAwake()
        {
            if (Applied || ZNetScene.instance == null || ObjectDB.instance == null)
            {
                return;
            }

            Applied = true;
            SetAltar("Balder_Altar", "TrophyDrake", HeroicAltarConfiguration.BalderDrakeTrophies);
            SetAltar("piece_offerbowl_frigga", "SpiderFang", HeroicAltarConfiguration.FriggaSpiderFangs);
            SetAltar("AshHuldraQueen_Altar", "TrophyAshHuldraQueen", HeroicAltarConfiguration.AshHuldraQueenTrophies);
            ApplySurtrDeposit(HeroicAltarConfiguration.SurtrStones);
            BepInEx.Logging.Logger.CreateLogSource("MonsterLabZ").LogInfo(
                "Heroic summon costs from cjayride.MLZHeroicAltars.cfg (Balder/Frigga/Huldra/Surtr).");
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

        static void SetAltar(string altarPrefab, string itemPrefab, int amount)
        {
            SetAltar(altarPrefab, itemPrefab, amount, true);
        }

        static void SetAltar(string altarPrefab, string itemPrefab, int amount, bool warnIfMissingBowl)
        {
            GameObject altar = ZNetScene.instance.GetPrefab(altarPrefab);
            if (altar == null)
            {
                return;
            }

            ItemDrop item = null;
            if (!string.IsNullOrEmpty(itemPrefab))
            {
                GameObject itemGo = ObjectDB.instance.GetItemPrefab(itemPrefab);
                item = itemGo == null ? null : itemGo.GetComponent<ItemDrop>();
            }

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
                if (item != null)
                {
                    bowls[i].m_bossItem = item;
                }

                bowls[i].m_bossItems = amount;
            }
        }
    }
}