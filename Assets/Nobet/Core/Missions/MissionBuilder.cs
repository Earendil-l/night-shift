using System;
using System.Collections.Generic;
using Nobet.Core.Stats;

namespace Nobet.Core.Missions
{
    /// <summary>
    /// BUILDER pattern: a mission has many optional parts (disruption, notes, flags, caps).
    /// The builder gives readable construction with sensible defaults, validates once in Build(),
    /// and is shared by the content factory and the unit tests.
    /// </summary>
    public sealed class MissionBuilder
    {
        private readonly string id;
        private string title;
        private string location = string.Empty;
        private string briefing = string.Empty;
        private double latitude;
        private double longitude;
        private readonly List<string> notes = new List<string>();
        private StatBlock requirements = StatBlock.Zero;
        private int slots = 1;
        private int chanceCap = 100;
        private int xpSuccess = 100;
        private int xpFail = 40;
        private string successText = "Görev başarılı.";
        private string failText = "Görev başarısız.";
        private string successFlag;
        private string failFlag;
        private string nextId;
        private string disruptionText;
        private readonly List<DisruptionOption> disruptionOptions = new List<DisruptionOption>();

        public MissionBuilder(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Mission id is required.", nameof(id));
            this.id = id;
            title = id;
        }

        public MissionBuilder Titled(string value) { title = value ?? title; return this; }
        public MissionBuilder At(string value) { location = value ?? string.Empty; return this; }
        public MissionBuilder AtCoordinates(double lat, double lon) { latitude = lat; longitude = lon; return this; }
        public MissionBuilder WithBriefing(string value) { briefing = value ?? string.Empty; return this; }
        public MissionBuilder WithNote(string value) { if (!string.IsNullOrEmpty(value)) notes.Add(value); return this; }
        public MissionBuilder Requiring(StatBlock value) { requirements = value ?? StatBlock.Zero; return this; }
        public MissionBuilder WithSlots(int value) { slots = value; return this; }
        public MissionBuilder WithChanceCap(int value) { chanceCap = value; return this; }
        public MissionBuilder WithXp(int success, int fail) { xpSuccess = success; xpFail = fail; return this; }
        public MissionBuilder OnSuccess(string text, string flag = null)
        {
            if (!string.IsNullOrEmpty(text)) successText = text;
            successFlag = flag;
            return this;
        }
        public MissionBuilder OnFailure(string text, string flag = null)
        {
            if (!string.IsNullOrEmpty(text)) failText = text;
            failFlag = flag;
            return this;
        }
        public MissionBuilder ThenGoTo(string missionId) { nextId = missionId; return this; }

        public MissionBuilder WithDisruption(string text) { disruptionText = text; return this; }
        public MissionBuilder WithDisruptionOption(DisruptionOption option)
        {
            if (option != null) disruptionOptions.Add(option);
            return this;
        }

        /// <summary>Makes every non-zero requirement harder (positive) or easier (negative).</summary>
        public MissionBuilder AdjustDifficulty(int delta)
        {
            if (delta != 0) requirements = requirements.AddToNonZero(delta);
            return this;
        }

        public Mission Build()
        {
            if (requirements.Total <= 0)
                throw new InvalidOperationException($"Mission '{id}' has no requirements.");

            int safeSlots = Math.Max(1, Math.Min(4, slots));
            int safeCap = Math.Max(5, Math.Min(100, chanceCap <= 0 ? 100 : chanceCap));

            Disruption disruption = disruptionOptions.Count > 0
                ? new Disruption(disruptionText, disruptionOptions.ToArray())
                : null;

            return new Mission(id, title, location, briefing, notes.ToArray(), requirements, safeSlots, safeCap,
                Math.Max(0, xpSuccess), Math.Max(0, xpFail), successText, failText,
                successFlag, failFlag, nextId, disruption)
            {
                Latitude = latitude,
                Longitude = longitude
            };
        }
    }
}
