using BepInEx.Configuration;

namespace MonsterLabZ
{
    internal static class HeroicAltarConfiguration
    {
        internal static int BalderDrakeTrophies = 10;
        internal static int FriggaSpiderFangs = 10;
        internal static int AshHuldraQueenTrophies = 10;
        internal static int SurtrStones = 10;
        internal static bool RetrofitMissingLocations = true;
        internal static bool PlaceInGeneratedZones = true;
        internal static bool ForcePlaceAnywhere = true;
        internal static bool SkipPlayerBuiltZones = true;
        internal static float MinDistanceFromWorldCenter = 2000f;
        internal static float MinLandAltitude = 8f;
        internal static float HeroicHealthMultiplier = 3f;
        internal static float SpiderCaveMinDistance = 2000f;
        internal static float SpiderCaveMaxDistance = 10000f;
        internal static float MinDistanceBetweenHeroicSites = 1500f;

        internal static void Bind(ConfigFile config)
        {
            BalderDrakeTrophies = config.Bind("SummonCosts", "Balder_TrophyDrake", 10, "Offering count at Balder_Altar (NightmareDragon).").Value;
            FriggaSpiderFangs = config.Bind("SummonCosts", "Frigga_SpiderFang", 10, "Offering count at piece_offerbowl_frigga (Spider_Boss).").Value;
            AshHuldraQueenTrophies = config.Bind("SummonCosts", "AshHuldraQueen_TrophyAshHuldraQueen", 10, "Offering count at AshHuldraQueen_Altar.").Value;
            SurtrStones = config.Bind("SummonCosts", "Surtr_Surtrstone", 10, "Deposit count on Lava Chamber Surtr pile.").Value;
            RetrofitMissingLocations = config.Bind(
                "World",
                "RetrofitMissingLocations",
                true,
                "Server: if MLZ sites were never baked into this save, place remaining copies. Zones that already have a location are skipped; empty generated zones are used when PlaceInGeneratedZones is true.").Value;
            PlaceInGeneratedZones = config.Bind(
                "World",
                "PlaceInGeneratedZones",
                true,
                "Allow missing MLZ dungeons/altars into already generated zones.").Value;
            ForcePlaceAnywhere = config.Bind(
                "World",
                "ForcePlaceAnywhere",
                true,
                "If the correct biome has no slot, steal a zone in another biome (still beyond MinDistanceFromWorldCenter, not on player builds).").Value;
            SkipPlayerBuiltZones = config.Bind(
                "World",
                "SkipPlayerBuiltZones",
                true,
                "Do not place or steal a zone that already has player pieces (beds, crafting, wards, creator != 0).").Value;
            MinDistanceFromWorldCenter = config.Bind(
                "World",
                "MinDistanceFromWorldCenter",
                2000f,
                "Do not place MLZ retrofit sites inside this radius of world center (spawn). Relocates copies that are closer.").Value;
            MinLandAltitude = config.Bind(
                "World",
                "MinLandAltitude",
                8f,
                "Boss caves/altars (not Kraken) must sit this many meters above Valheim sea (water Y is 30). 8 means terrain Y >= 38. Underwater copies are removed and replaced.").Value;
            HeroicHealthMultiplier = config.Bind(
                "HeroicCombat",
                "HealthMultiplierVsVanillaRegionBoss",
                3f,
                "MLZ heroic boss HP = this × vanilla biome boss (Frigga×Elder, Balder×Moder, Ash Queen/Surtr×Fader, Kraken×Moder).").Value;
            SpiderCaveMinDistance = config.Bind(
                "World",
                "SpiderCaveMinDistanceFromCenter",
                2000f,
                "Frigga SpiderCave01 min meters from world center. Upstream is 500–1000 m (inside the spawn ring, already generated on old worlds).").Value;
            SpiderCaveMaxDistance = config.Bind(
                "World",
                "SpiderCaveMaxDistanceFromCenter",
                10000f,
                "Frigga SpiderCave01 max meters from world center.").Value;
            MinDistanceBetweenHeroicSites = config.Bind(
                "World",
                "MinDistanceBetweenHeroicSites",
                1500f,
                "Frigga, Balder, and Ash Queen altar must be at least this far apart (XZ). Overlapping copies are relocated. Does not apply to shipwrecks.").Value;
        }
    }
}