using System.Collections.Generic;
using Nobet.Core.Stats;

namespace Nobet.Core.Missions
{
    public sealed class DisruptionOption
    {
        public DisruptionOption(string text, StatType stat, int threshold, int successBonus, int failPenalty,
                                bool injuryOnFail, string successText, string failText)
        {
            Text = text;
            Stat = stat;
            Threshold = threshold < 1 ? 1 : threshold;
            SuccessBonus = successBonus;
            FailPenalty = failPenalty;
            InjuryOnFail = injuryOnFail;
            SuccessText = successText ?? string.Empty;
            FailText = failText ?? string.Empty;
        }

        public string Text { get; }
        public StatType Stat { get; }
        public int Threshold { get; }
        public int SuccessBonus { get; }
        public int FailPenalty { get; }
        public bool InjuryOnFail { get; }
        public string SuccessText { get; }
        public string FailText { get; }
    }

    public sealed class Disruption
    {
        public Disruption(string text, IReadOnlyList<DisruptionOption> options)
        {
            Text = text ?? string.Empty;
            Options = options;
        }

        public string Text { get; }
        public IReadOnlyList<DisruptionOption> Options { get; }
    }

    /// <summary>Immutable mission as it is played right now (difficulty modifiers already applied).</summary>
    public sealed class Mission
    {
        internal Mission(string id, string title, string location, string briefing,
                         IReadOnlyList<string> briefingNotes, StatBlock requirements, int slots, int chanceCap,
                         int xpSuccess, int xpFail, string successText, string failText,
                         string successFlag, string failFlag, string nextId, Disruption disruption)
        {
            Id = id;
            Title = title;
            Location = location;
            Briefing = briefing;
            BriefingNotes = briefingNotes;
            Requirements = requirements;
            Slots = slots;
            ChanceCap = chanceCap;
            XpSuccess = xpSuccess;
            XpFail = xpFail;
            SuccessText = successText;
            FailText = failText;
            SuccessFlag = successFlag;
            FailFlag = failFlag;
            NextId = nextId;
            Disruption = disruption;
        }

        public string Id { get; }
        public string Title { get; }
        public string Location { get; }
        /// <summary>WGS84 latitude/longitude of the incident (0,0 = no position).</summary>
        public double Latitude { get; internal set; }
        public double Longitude { get; internal set; }
        public string Briefing { get; }
        public IReadOnlyList<string> BriefingNotes { get; }
        public StatBlock Requirements { get; }
        public int Slots { get; }
        public int ChanceCap { get; }
        public int XpSuccess { get; }
        public int XpFail { get; }
        public string SuccessText { get; }
        public string FailText { get; }
        public string SuccessFlag { get; }
        public string FailFlag { get; }
        public string NextId { get; }
        public Disruption Disruption { get; }
        public bool HasDisruption => Disruption != null && Disruption.Options != null && Disruption.Options.Count > 0;
        public bool IsFinal => string.IsNullOrEmpty(NextId);
    }
}
