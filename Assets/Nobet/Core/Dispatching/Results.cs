using System.Collections.Generic;
using Nobet.Core.Heroes;
using Nobet.Core.Missions;

namespace Nobet.Core.Dispatching
{
    public enum GamePhase
    {
        NotStarted,
        Planning,     // pick the team
        Disruption,   // mid-mission event, choose how to react
        RewindOffer,  // mission failed but a hero can rewind time
        Debrief,      // results, XP, level-up points
        CampaignEnd
    }

    public enum CampaignEnding { None, Good, Mixed, Bad }

    public sealed class DisruptionChoicePreview
    {
        public DisruptionOption Option { get; internal set; }
        public Hero BestHero { get; internal set; }
        public int EffectiveValue { get; internal set; }
        public int Chance { get; internal set; }
    }

    public sealed class DisruptionOutcome
    {
        public DisruptionOption Option { get; internal set; }
        public Hero Handler { get; internal set; }
        public bool Success { get; internal set; }
        public int Roll { get; internal set; }
        public int Chance { get; internal set; }
        public string Text => Success ? Option.SuccessText : Option.FailText;
    }

    public sealed class HeroReport
    {
        public Hero Hero { get; internal set; }
        public int XpGained { get; internal set; }
        public int LevelsGained { get; internal set; }
        public int StressGained { get; internal set; }
        public bool Injured { get; internal set; }
        public bool BecameSuper { get; internal set; }
        public bool LostSuper { get; internal set; }
        public IHeroCondition NewCondition { get; internal set; }
    }

    public sealed class MissionResult
    {
        public Mission Mission { get; internal set; }
        public bool Success { get; internal set; }
        public int Roll { get; internal set; }
        public SuccessBreakdown Breakdown { get; internal set; }
        public DisruptionOutcome Disruption { get; internal set; }
        public bool WasRewound { get; internal set; }
        public List<HeroReport> Heroes { get; } = new List<HeroReport>();
        public List<string> SynergyMessages { get; } = new List<string>();
        public string Text => Success ? Mission.SuccessText : Mission.FailText;
    }
}
