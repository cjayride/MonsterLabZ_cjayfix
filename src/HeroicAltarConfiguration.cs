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
        internal static float SpiderCaveMinDistance = 2000f;
        internal static float SpiderCaveMaxDistance = 10000f;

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
                "Allow missing MLZ dungeons/altars into already generated zones that do not already have a location. Can appear near builds if that zone had no location.").Value;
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
        }
    }
}