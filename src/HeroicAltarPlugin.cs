using BepInEx;
using HarmonyLib;

namespace MonsterLabZ
{
    [BepInPlugin("cjayride.MLZHeroicAltars", "MLZ Heroic Altars", "1.0.11")]
    [BepInDependency("MonsterLabZ", BepInDependency.DependencyFlags.HardDependency)]
    public sealed class HeroicAltarPlugin : BaseUnityPlugin
    {
        internal static HeroicAltarPlugin Instance;

        private void Awake()
        {
            Instance = this;
            HeroicAltarConfiguration.Bind(Config);
            Harmony harmony = new Harmony("cjayride.MLZHeroicAltars");
            HeroicAltarCosts.Register(harmony);
            MissingLocationRetrofit.Register(harmony);
            HeroicBossHealth.Register(harmony);
        }
    }
}