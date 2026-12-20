using Nobet.Core.Heroes;
using Nobet.Core.Stats;
using UnityEngine;

namespace Nobet.UnityAdapter.UI
{
    /// <summary>Turkish display names. Kept in the presentation layer so the core stays language-neutral.</summary>
    public static class Labels
    {
        public static string Long(StatType s)
        {
            switch (s)
            {
                case StatType.Force: return "Güç";
                case StatType.Speed: return "Hız";
                case StatType.Intellect: return "Zeka";
                case StatType.Charisma: return "Konuşma";
                case StatType.Grit: return "Dayanıklılık";
                default: return s.ToString();
            }
        }

        public static string Short(StatType s)
        {
            switch (s)
            {
                case StatType.Force: return "GÜÇ";
                case StatType.Speed: return "HIZ";
                case StatType.Intellect: return "ZEK";
                case StatType.Charisma: return "KONUŞ";
                case StatType.Grit: return "DAY";
                default: return s.ToString();
            }
        }

        public static Color StatColor(StatType s)
        {
            switch (s)
            {
                case StatType.Force: return Palette.Hex("#BA8D84");
                case StatType.Speed: return Palette.Hex("#99B4A0");
                case StatType.Intellect: return Palette.Hex("#86BACB");
                case StatType.Charisma: return Palette.Hex("#AD9CAA");
                case StatType.Grit: return Palette.Hex("#C4AD7D");
                default: return Color.white;
            }
        }

        public static Color ConditionColor(IHeroCondition c)
        {
            switch (c.Key)
            {
                case "available": return Palette.Good;
                case "deployed": return Palette.Info;
                case "resting": return Palette.Warn;
                case "injured": return Palette.Bad;
                case "demoralized": return Palette.Warn;
                default: return Palette.TextDim;
            }
        }

        public static string Condition(IHeroCondition c) =>
            c.MissionsRemaining > 0 ? $"{c.DisplayName} ({c.MissionsRemaining} görev)" : c.DisplayName;
    }
}
