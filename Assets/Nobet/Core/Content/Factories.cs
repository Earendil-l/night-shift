using System;
using System.Collections.Generic;
using Nobet.Core.Heroes;
using Nobet.Core.Missions;
using Nobet.Core.Stats;

namespace Nobet.Core.Content
{
    /// <summary>
    /// FACTORY METHOD pattern: the base class fixes the creation workflow (null check, validation,
    /// build) and each subclass overrides <see cref="Build"/> to decide which concrete object
    /// to produce from a data definition.
    /// </summary>
    public abstract class ContentFactory<TDef, TProduct> where TDef : class
    {
        public TProduct Create(TDef definition)
        {
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            Validate(definition);
            return Build(definition);
        }

        protected virtual void Validate(TDef definition) { }

        /// <summary>The factory method.</summary>
        protected abstract TProduct Build(TDef definition);
    }

    public sealed class HeroFactory : ContentFactory<HeroDef, Hero>
    {
        protected override void Validate(HeroDef def)
        {
            if (string.IsNullOrWhiteSpace(def.id)) throw new InvalidOperationException("Hero without id in content.");
        }

        protected override Hero Build(HeroDef def) =>
            new Hero(def.id, def.name, def.codename, def.role, def.bio, def.portrait, def.color,
                     (def.stats ?? new StatsDef()).ToBlock(), TraitCatalog.Create(def.trait),
                     def.superStats?.ToBlock(), def.superName, def.superDescription);

        public List<Hero> CreateAll(HeroRosterDef roster)
        {
            var list = new List<Hero>();
            if (roster?.heroes == null) return list;
            foreach (var def in roster.heroes) list.Add(Create(def));
            return list;
        }
    }

    /// <summary>
    /// Builds the playable version of a mission. Story flags set by earlier missions are applied
    /// here (conditionals), so the rest of the game only ever sees a finished <see cref="Mission"/>.
    /// </summary>
    public sealed class MissionFactory : ContentFactory<MissionDef, Mission>
    {
        private readonly ICollection<string> flags;

        public MissionFactory(ICollection<string> storyFlags)
        {
            flags = storyFlags ?? new HashSet<string>();
        }

        protected override void Validate(MissionDef def)
        {
            if (string.IsNullOrWhiteSpace(def.id)) throw new InvalidOperationException("Mission without id in content.");
            if (def.requirements == null) throw new InvalidOperationException($"Mission '{def.id}' has no requirements.");
        }

        protected override Mission Build(MissionDef def)
        {
            var builder = new MissionBuilder(def.id)
                .Titled(def.title)
                .At(def.location)
                .AtCoordinates(def.lat, def.lon)
                .WithBriefing(def.briefing)
                .Requiring(def.requirements.ToBlock())
                .WithSlots(def.slots)
                .WithChanceCap(def.chanceCap)
                .WithXp(def.xpSuccess, def.xpFail)
                .OnSuccess(def.successText, def.successFlag)
                .OnFailure(def.failText, def.failFlag)
                .ThenGoTo(def.next);

            if (def.conditionals != null)
            {
                foreach (var c in def.conditionals)
                {
                    if (c == null || string.IsNullOrEmpty(c.flag)) continue;
                    bool hasFlag = flags.Contains(c.flag);
                    bool applies = c.whenMissing ? !hasFlag : hasFlag;
                    if (!applies) continue;
                    builder.AdjustDifficulty(c.requirementDelta).WithNote(c.briefingNote);
                }
            }

            if (def.disruption?.options != null && def.disruption.options.Length > 0)
            {
                builder.WithDisruption(def.disruption.text);
                foreach (var o in def.disruption.options)
                {
                    if (o == null) continue;
                    if (!StatBlock.TryParse(o.stat, out var stat))
                        throw new InvalidOperationException($"Mission '{def.id}': unknown stat '{o.stat}'.");
                    builder.WithDisruptionOption(new DisruptionOption(o.text, stat, o.threshold,
                        o.successBonus, o.failPenalty, o.injuryOnFail, o.successText, o.failText));
                }
            }

            return builder.Build();
        }
    }
}
