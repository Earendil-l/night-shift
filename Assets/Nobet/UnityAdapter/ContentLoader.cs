using Nobet.Core.Content;
using Nobet.Core.Heroes;
using UnityEngine;

namespace Nobet.UnityAdapter
{
    /// <summary>
    /// Adapter between Unity's resource system and the engine-free core:
    /// reads the JSON files from Resources/Content and hands plain definitions to the core.
    /// </summary>
    public static class ContentLoader
    {
        public const string HeroesPath = "Content/heroes";
        public const string CampaignPath = "Content/campaign";

        public static HeroRosterDef LoadHeroes() => Load<HeroRosterDef>(HeroesPath);
        public static CampaignDef LoadCampaign() => Load<CampaignDef>(CampaignPath);

        private static T Load<T>(string path) where T : class
        {
            var asset = Resources.Load<TextAsset>(path);
            if (asset == null)
            {
                Debug.LogError($"[Night Shift] İçerik dosyası bulunamadı: Resources/{path}.json");
                return null;
            }
            return JsonUtility.FromJson<T>(asset.text);
        }
    }

    /// <summary>
    /// Finds card art for a hero in Assets/Nobet/Resources/Portraits/. Every hero has up to three cards:
    ///   &lt;portrait&gt;.png          normal card
    ///   &lt;portrait&gt;_yarali.png   injured card (shown while the hero is injured)
    ///   &lt;portrait&gt;_super.png    super card (shown while super mode is on)
    /// A missing injured/super card falls back to the normal one; a missing normal card leaves
    /// the slot empty with a faint placeholder.
    /// </summary>
    public static class PortraitProvider
    {
        public const string Folder = "Portraits/";
        public const string InjuredSuffix = "_yarali";
        public const string SuperSuffix = "_super";

        public static Texture2D Get(string portraitId) =>
            string.IsNullOrEmpty(portraitId) ? null : Resources.Load<Texture2D>(Folder + portraitId);

        /// <summary>The resource key of the card to show for the hero's current state.</summary>
        public static string KeyFor(Hero hero)
        {
            string suffix = hero.CardState == CardState.Injured ? InjuredSuffix
                          : hero.CardState == CardState.Super ? SuperSuffix
                          : null;
            if (suffix != null && Get(hero.PortraitId + suffix) != null) return hero.PortraitId + suffix;
            return hero.PortraitId;
        }
    }
}
