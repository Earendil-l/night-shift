using System.Collections.Generic;
using System.Linq;
using Nobet.Core.Content;
using Nobet.Core.Dispatching;
using Nobet.Core.Heroes;
using Nobet.Core.Missions;
using Nobet.Core.Stats;
using NUnit.Framework;

namespace Nobet.Tests
{
    /// <summary>Random source that returns pre-set rolls (then 1 = always succeed).</summary>
    internal sealed class FixedRandom : IRandomSource
    {
        private readonly Queue<int> rolls;
        public FixedRandom(params int[] values) { rolls = new Queue<int>(values); }
        public int Roll100() => rolls.Count > 0 ? rolls.Dequeue() : 1;
    }

    internal static class Fixtures
    {
        public static Hero MakeHero(string id, StatBlock stats, ITrait trait = null) =>
            new Hero(id, id, id.ToUpperInvariant(), "", "", id, "#ffffff", stats, trait ?? new NoTrait());

        public static StatsDef S(int f, int a, int t, int e, int g) =>
            new StatsDef { force = f, speed = a, intellect = t, charisma = e, grit = g };

        public static CampaignDef TwoMissionCampaign(bool withDisruption = false)
        {
            var m1 = new MissionDef
            {
                id = "a", title = "A", slots = 2, chanceCap = 100, xpSuccess = 100, xpFail = 40,
                requirements = S(5, 0, 0, 0, 5), successFlag = "a_ok", failFlag = "a_fail", next = "b",
                conditionals = new ConditionalDef[0], disruption = new DisruptionDef { options = new DisruptionOptionDef[0] }
            };
            if (withDisruption)
            {
                m1.disruption = new DisruptionDef
                {
                    text = "event",
                    options = new[]
                    {
                        new DisruptionOptionDef { text = "push", stat = "force", threshold = 5, successBonus = 10, failPenalty = 20, injuryOnFail = true }
                    }
                };
            }
            var m2 = new MissionDef
            {
                id = "b", title = "B", slots = 1, chanceCap = 100, xpSuccess = 100, xpFail = 40,
                requirements = S(0, 5, 0, 0, 0), next = "",
                conditionals = new[] { new ConditionalDef { flag = "a_fail", requirementDelta = 2, briefingNote = "harder" } }
            };
            return new CampaignDef { title = "T", firstMission = "a", missions = new[] { m1, m2 } };
        }
    }

    public class StatAndHeroTests
    {
        [Test]
        public void StatBlock_ClampsToRange()
        {
            var s = new StatBlock(-3, 4, 15, 0, 10);
            Assert.AreEqual(0, s[StatType.Force]);
            Assert.AreEqual(10, s[StatType.Intellect]);
            Assert.AreEqual(4 + 10 + 10, s.Total);
        }

        [Test]
        public void Hero_LevelsUpAndSpendsPoint()
        {
            var h = Fixtures.MakeHero("x", new StatBlock(5, 5, 5, 5, 5));
            Assert.AreEqual(1, h.AddXp(120));
            Assert.AreEqual(2, h.Level);
            Assert.IsTrue(h.SpendPoint(StatType.Intellect));
            Assert.AreEqual(6, h.BaseStats[StatType.Intellect]);
            Assert.IsFalse(h.SpendPoint(StatType.Intellect), "no points left");
        }

        [Test]
        public void StressedHero_LosesOnePointEverywhere()
        {
            var h = Fixtures.MakeHero("x", new StatBlock(5, 5, 5, 5, 5));
            h.AddStress(Hero.StressedThreshold);
            Assert.IsTrue(h.IsStressed);
            Assert.AreEqual(4, h.EffectiveStats[StatType.Force]);
        }

        [Test]
        public void RestingCondition_CountsDownToAvailable()
        {
            IHeroCondition c = new RestingCondition(2);
            c = c.OnMissionPassed();
            Assert.IsFalse(c.IsAvailable);
            c = c.OnMissionPassed();
            Assert.IsTrue(c.IsAvailable);
        }

        [Test]
        public void SuperMode_StartsAfterThreeSuccesses_EndsOnFailure()
        {
            var h = new Hero("k", "", "K", "", "", "k", "#fff", new StatBlock(5, 5, 5, 5, 5), new NoTrait(),
                new StatBlock(2, 2, 1, 0, 0), "Tam İtki", "test");
            Assert.AreEqual(0, h.RecordMissionOutcome(true));
            Assert.AreEqual(0, h.RecordMissionOutcome(true));
            Assert.AreEqual(1, h.RecordMissionOutcome(true), "third success starts super mode");
            Assert.AreEqual(CardState.Super, h.CardState);
            Assert.AreEqual(7, h.EffectiveStats[StatType.Force]);
            Assert.AreEqual(6, h.EffectiveStats[StatType.Intellect]);
            Assert.AreEqual(-1, h.RecordMissionOutcome(false));
            Assert.AreEqual(CardState.Normal, h.CardState);
            Assert.AreEqual(5, h.EffectiveStats[StatType.Force]);
        }

        [Test]
        public void CardState_InjuredWinsOverSuper()
        {
            var h = Fixtures.MakeHero("x", new StatBlock(5, 5, 5, 5, 5));
            for (int i = 0; i < 3; i++) h.RecordMissionOutcome(true);
            h.SetCondition(new InjuredCondition(2));
            Assert.AreEqual(CardState.Injured, h.CardState);
        }

        [Test]
        public void ThrusterTrait_HelpsOnlyForceAndSpeed()
        {
            var t = new ThrusterTrait();
            Assert.AreEqual(2, t.DisruptionBonusFor(StatType.Force));
            Assert.AreEqual(2, t.DisruptionBonusFor(StatType.Speed));
            Assert.AreEqual(0, t.DisruptionBonusFor(StatType.Intellect));
        }
    }

    public class SuccessRuleTests
    {
        private static Mission Req(StatBlock req, int cap = 100) =>
            new MissionBuilder("m").Requiring(req).WithChanceCap(cap).Build();

        [Test]
        public void FullCoverage_ReachesCap()
        {
            var calc = new CoverageSuccessCalculator();
            var team = new List<Hero> { Fixtures.MakeHero("a", new StatBlock(8, 8, 8, 8, 8)) };
            var r = calc.Calculate(Req(new StatBlock(5, 5, 0, 0, 0), 85), team, new SynergyTracker(), 0);
            Assert.AreEqual(100, r.CoveragePercent);
            Assert.AreEqual(85, r.FinalChance);
        }

        [Test]
        public void PartialCoverage_IsProportional()
        {
            var calc = new CoverageSuccessCalculator();
            var team = new List<Hero> { Fixtures.MakeHero("a", new StatBlock(5, 0, 0, 0, 0)) };
            var r = calc.Calculate(Req(new StatBlock(5, 5, 0, 0, 0)), team, new SynergyTracker(), 0);
            Assert.AreEqual(50, r.FinalChance);
        }

        [Test]
        public void ExtraHeroes_AddHalfTheirValue()
        {
            var agg = new DiminishingAggregator();
            var team = new List<Hero>
            {
                Fixtures.MakeHero("a", new StatBlock(6, 0, 0, 0, 0)),
                Fixtures.MakeHero("b", new StatBlock(4, 0, 0, 0, 0))
            };
            Assert.AreEqual(8, agg.Aggregate(team)[StatType.Force]);
        }

        [Test]
        public void Synergy_GrowsWithSharedSuccesses()
        {
            var a = Fixtures.MakeHero("a", StatBlock.Zero);
            var b = Fixtures.MakeHero("b", StatBlock.Zero);
            var tracker = new SynergyTracker();
            tracker.RecordSuccess(new[] { a, b });
            tracker.RecordSuccess(new[] { b, a });
            Assert.AreEqual(2, tracker.LevelOf(a, b));
            Assert.AreEqual(10, tracker.BonusFor(new[] { a, b }));
        }
    }

    public class ContentTests
    {
        [Test]
        public void MissionFactory_AppliesConditionalWhenFlagSet()
        {
            var def = Fixtures.TwoMissionCampaign().missions[1];
            var noFlag = new MissionFactory(new HashSet<string>()).Create(def);
            var withFlag = new MissionFactory(new HashSet<string> { "a_fail" }).Create(def);
            Assert.AreEqual(5, noFlag.Requirements[StatType.Speed]);
            Assert.AreEqual(7, withFlag.Requirements[StatType.Speed]);
            Assert.AreEqual(0, withFlag.Requirements[StatType.Force], "zero requirements stay zero");
            CollectionAssert.Contains(withFlag.BriefingNotes.ToList(), "harder");
        }

        [Test]
        public void HeroFactory_UnknownTraitFallsBackToNone()
        {
            var hero = new HeroFactory().Create(new HeroDef { id = "z", trait = "does-not-exist", stats = Fixtures.S(1, 1, 1, 1, 1) });
            Assert.AreEqual("none", hero.Trait.Id);
        }

        [Test]
        public void MissionFactory_KeepsMapCoordinates()
        {
            var def = Fixtures.TwoMissionCampaign().missions[0];
            def.lat = 41.0211f;
            def.lon = 29.0041f;
            var mission = new MissionFactory(new HashSet<string>()).Create(def);
            Assert.AreEqual(41.0211, mission.Latitude, 1e-4);
            Assert.AreEqual(29.0041, mission.Longitude, 1e-4);
        }
    }

    public class DispatchGameTests
    {
        private static DispatchGame NewGame(IRandomSource rng, bool disruption, params Hero[] heroes) =>
            new DispatchGame(Fixtures.TwoMissionCampaign(disruption), heroes, rng);

        [Test]
        public void FullRun_SuccessThenEnding()
        {
            var a = Fixtures.MakeHero("a", new StatBlock(5, 5, 0, 0, 5));
            var b = Fixtures.MakeHero("b", new StatBlock(0, 6, 0, 0, 0));
            var game = NewGame(new FixedRandom(1, 1), false, a, b);

            game.Start();
            Assert.AreEqual(GamePhase.Planning, game.Phase);
            Assert.IsTrue(game.ToggleHero(a));
            game.Dispatch();
            Assert.AreEqual(GamePhase.Debrief, game.Phase);
            Assert.IsTrue(game.LastResult.Success);
            Assert.IsInstanceOf<RestingCondition>(a.Condition);
            CollectionAssert.Contains(game.Flags.ToList(), "a_ok");

            game.Continue();
            Assert.AreEqual(2, game.MissionNumber);
            Assert.IsFalse(game.CanAssign(a), "a is resting");
            Assert.IsTrue(game.ToggleHero(b));
            game.Dispatch();
            game.Continue();
            Assert.AreEqual(GamePhase.CampaignEnd, game.Phase);
            Assert.AreEqual(CampaignEnding.Good, game.Ending);
        }

        [Test]
        public void Undo_RemovesLastAssignment()
        {
            var a = Fixtures.MakeHero("a", new StatBlock(5, 0, 0, 0, 5));
            var game = NewGame(new FixedRandom(), false, a);
            game.Start();
            game.ToggleHero(a);
            Assert.AreEqual(1, game.Team.Count);
            Assert.IsTrue(game.Undo());
            Assert.AreEqual(0, game.Team.Count);
        }

        [Test]
        public void Failure_SetsFlagThatMakesNextMissionHarder()
        {
            var a = Fixtures.MakeHero("a", new StatBlock(1, 0, 0, 0, 1));
            var b = Fixtures.MakeHero("b", new StatBlock(0, 5, 0, 0, 0));
            // roll 100 -> mission fails
            var game = NewGame(new FixedRandom(100, 100), false, a, b);
            game.Start();
            game.ToggleHero(a);
            game.Dispatch();
            Assert.IsFalse(game.LastResult.Success);
            Assert.IsTrue(a.IsInjured, "a failed mission always injures (injured card)");
            Assert.AreEqual(CardState.Injured, a.CardState);
            game.Continue();
            Assert.AreEqual(7, game.CurrentMission.Requirements[StatType.Speed]);
        }

        [Test]
        public void ShieldTrait_ProtectsTeammateFromInjury()
        {
            var tank = Fixtures.MakeHero("tank", new StatBlock(1, 0, 0, 0, 1), new ShieldTrait());
            var mate = Fixtures.MakeHero("mate", new StatBlock(1, 0, 0, 0, 1));
            // mission roll 100 (fail), injury rolls 1 (would injure)
            var game = NewGame(new FixedRandom(100, 1, 1), false, tank, mate);
            game.Start();
            game.ToggleHero(tank);
            game.ToggleHero(mate);
            game.Dispatch();
            Assert.IsInstanceOf<InjuredCondition>(tank.Condition);
            Assert.IsNotInstanceOf<InjuredCondition>(mate.Condition);
        }

        [Test]
        public void Disruption_FailureInjuresHandlerAndLowersChance()
        {
            var a = Fixtures.MakeHero("a", new StatBlock(3, 0, 0, 0, 5));
            // disruption roll 100 (fail, chance 60%), mission roll 1 (success)
            var game = NewGame(new FixedRandom(100, 1), true, a);
            game.Start();
            game.ToggleHero(a);
            game.Dispatch();
            Assert.AreEqual(GamePhase.Disruption, game.Phase);
            var outcome = game.ResolveDisruption(0);
            Assert.IsFalse(outcome.Success);
            Assert.AreEqual(-20, game.LastResult.Breakdown.EventModifier);
            Assert.IsInstanceOf<InjuredCondition>(a.Condition);
        }

        [Test]
        public void RewindTrait_OffersSecondRollOnce()
        {
            var saat = Fixtures.MakeHero("saat", new StatBlock(2, 0, 0, 0, 2), new RewindTrait());
            // first roll 100 fails -> rewind offer, second roll 1 succeeds
            var game = NewGame(new FixedRandom(100, 1), false, saat);
            game.Start();
            game.ToggleHero(saat);
            game.Dispatch();
            Assert.AreEqual(GamePhase.RewindOffer, game.Phase);
            var result = game.Rewind();
            Assert.IsTrue(result.Success);
            Assert.IsTrue(result.WasRewound);
            Assert.IsTrue(game.RewindUsed);
        }

        [Test]
        public void RecallResting_UnlocksPlayerWhenEveryoneIsResting()
        {
            var a = Fixtures.MakeHero("a", new StatBlock(5, 5, 0, 0, 5));
            var game = NewGame(new FixedRandom(1, 1), false, a);
            game.Start();
            game.ToggleHero(a);
            game.Dispatch();
            game.Continue();
            Assert.IsTrue(game.NoOneAvailable);
            Assert.IsTrue(game.CanRecallResting);
            Assert.IsFalse(game.CanForfeit);
            Assert.AreEqual(1, game.RecallResting());
            Assert.IsTrue(a.IsAvailable);
            Assert.AreEqual(DispatchGame.StressOnSuccess + DispatchGame.RecallStress, a.Stress);
        }

        [Test]
        public void Forfeit_FailsCallWhenEveryoneIsInjured()
        {
            var a = Fixtures.MakeHero("a", new StatBlock(1, 0, 0, 0, 1));
            // mission roll 100 (fail), injury roll 1 (injured)
            var game = NewGame(new FixedRandom(100, 1), false, a);
            game.Start();
            game.ToggleHero(a);
            game.Dispatch();
            game.Continue();
            Assert.IsTrue(game.CanForfeit);
            var result = game.Forfeit();
            Assert.IsFalse(result.Success);
            Assert.AreEqual(GamePhase.Debrief, game.Phase);
            game.Continue();
            Assert.AreEqual(GamePhase.CampaignEnd, game.Phase);
            Assert.AreEqual(CampaignEnding.Bad, game.Ending);
        }

        [Test]
        public void Coffee_ReturnsRestingHeroToDuty()
        {
            var a = Fixtures.MakeHero("a", new StatBlock(5, 5, 0, 0, 5));
            var game = NewGame(new FixedRandom(1, 1), false, a);
            game.Start();
            game.ToggleHero(a);
            game.Dispatch();
            game.Continue();
            Assert.IsTrue(game.UseCoffee(a));
            Assert.IsTrue(a.IsAvailable);
            Assert.AreEqual(DispatchGame.StartingCoffee - 1, game.Coffee.Remaining);
        }
    }
}
