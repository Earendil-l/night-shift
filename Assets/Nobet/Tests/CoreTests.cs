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
        public void FullCoverage_GuaranteesStopInOverlap()
        {
            var calc = new CoverageSuccessCalculator();
            var team = new List<Hero> { Fixtures.MakeHero("a", new StatBlock(8, 8, 8, 8, 8)) };
            var r = calc.Calculate(Req(new StatBlock(5, 5, 0, 0, 0), 85), team, new SynergyTracker(), 0);
            Assert.AreEqual(100, r.CoveragePercent);
            Assert.AreEqual(100, r.FinalChance);
        }

        [Test]
        public void PartialCoverage_IsProportional()
        {
            var calc = new CoverageSuccessCalculator();
            var team = new List<Hero> { Fixtures.MakeHero("a", new StatBlock(3, 3, 0, 0, 0)) };
            var r = calc.Calculate(Req(new StatBlock(5, 5, 0, 0, 0)), team, new SynergyTracker(), 0);
            Assert.AreEqual(60, r.FinalChance);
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
            Assert.AreEqual(-1, game.LastResult.Breakdown.EventModifier);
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
    public class SuperRestTests
    {
        [Test]
        public void ThirdSuccess_ActivatesSuperAndSkipsRest()
        {
            var h=Fixtures.MakeHero("super",new StatBlock(10,10,10,10,10));
            h.RecordMissionOutcome(true);h.RecordMissionOutcome(true);
            var g=new DispatchGame(Fixtures.TwoMissionCampaign(),new[]{h},new FixedRandom(1));
            g.Start();g.ToggleHero(h);g.Dispatch();
            Assert.IsTrue(h.IsSuper);Assert.IsTrue(h.IsAvailable);
        }
        [Test]
        public void SuperFailure_RestoresInjuryAndLaterNormalRest()
        {
            var h=Fixtures.MakeHero("super",new StatBlock(1,1,1,1,1));
            for(int i=0;i<3;i++)h.RecordMissionOutcome(true);
            var c=Fixtures.TwoMissionCampaign();c.missions[0].chanceCap=50;
            var g=new DispatchGame(c,new[]{h},new FixedRandom(100,1));
            g.Start();g.ToggleHero(h);g.Dispatch();
            Assert.IsFalse(h.IsSuper);Assert.IsTrue(h.IsInjured);
            h.SetCondition(AvailableCondition.Instance);g.Continue();
            g.ToggleHero(h);g.Dispatch();
            Assert.IsFalse(h.IsSuper);Assert.IsInstanceOf<RestingCondition>(h.Condition);
        }
    }

    public class GhostTests
    {
        [Test]
        public void GhostFailure_ShowsFailureCardAndRecoversAfterOneOtherMission()
        {
            var h=Fixtures.MakeHero("ghost",new StatBlock(1,2,9,4,0),TraitCatalog.Create("ghost_remote"));
            var g=new DispatchGame(Fixtures.TwoMissionCampaign(),new[]{h},new FixedRandom(100));
            for(int i=0;i<3;i++) h.RecordMissionOutcome(true);
            g.Start();g.ToggleHero(h);g.Dispatch();
            Assert.IsFalse(g.LastResult.Success);Assert.IsFalse(h.IsSuper);
            Assert.IsFalse(h.IsInjured);Assert.IsFalse(g.LastResult.Heroes[0].Injured);
            Assert.IsInstanceOf<DemoralizedCondition>(h.Condition);
            Assert.AreEqual(1,h.Condition.MissionsRemaining);Assert.IsFalse(h.IsAvailable);
            Assert.AreEqual(CardState.Injured,h.CardState);
            g.Continue();Assert.IsFalse(g.ToggleHero(h));Assert.IsFalse(g.UseCoffee(h));
            g.Forfeit();Assert.IsTrue(h.IsAvailable);Assert.AreEqual(CardState.Normal,h.CardState);
        }

        [Test]
        public void GhostSuccessfulDisruptionFailure_DoesNotPhysicallyInjureHim()
        {
            var h=Fixtures.MakeHero("ghost",new StatBlock(10,10,10,10,10),new GhostRemoteTrait());
            var g=new DispatchGame(Fixtures.TwoMissionCampaign(true),new[]{h},new FixedRandom(100,1));
            g.Start();g.ToggleHero(h);g.Dispatch();g.ResolveDisruption(0);
            Assert.IsTrue(g.LastResult.Success);Assert.IsFalse(h.IsInjured);
            Assert.IsInstanceOf<RestingCondition>(h.Condition);
            Assert.AreEqual(CardState.Normal,h.CardState);
        }
    }

    public class DisruptionTeamAdjustmentTests
    {
        [Test]
        public void Buff_AppliesOnceToTeam() => CheckAdjustment(1);
        [Test]
        public void Nerf_AppliesOnceToTeam() => CheckAdjustment(-1);
        private void CheckAdjustment(int delta)
        {
            var a=Fixtures.MakeHero("a",new StatBlock(4,4,4,4,4));
            var b=Fixtures.MakeHero("b",new StatBlock(4,4,4,4,4));
            var mission=new MissionFactory(null).Create(Fixtures.TwoMissionCampaign().missions[0]);
            var calc=new CoverageSuccessCalculator();
            var team=new[]{a,b};
            var adjusted=calc.Calculate(mission,team,null,delta);
            foreach(var stat in StatBlock.All){
                Assert.AreEqual(6+delta,adjusted.TeamStats[stat]);
                Assert.AreEqual(4,a.BaseStats[stat]);Assert.AreEqual(4,b.EffectiveStats[stat]);
                Assert.AreEqual(6,calc.Calculate(mission,team,null,0).TeamStats[stat]);
            }
        }
        [Test]
        public void Disruption_AdjustmentResetsAtNextMission()
        {
            var h=Fixtures.MakeHero("h",new StatBlock(5,5,5,5,5));
            var other=Fixtures.MakeHero("other",new StatBlock(2,2,2,2,2));
            var g=new DispatchGame(Fixtures.TwoMissionCampaign(true),new[]{h,other},new FixedRandom(1));
            g.Start();g.ToggleHero(h);g.Dispatch();g.ResolveDisruption(0);
            Assert.AreEqual(1,g.LastResult.Breakdown.EventModifier);
            Assert.AreEqual(6,g.LastResult.Breakdown.TeamStats[StatType.Force]);
            Assert.AreEqual(5,h.BaseStats[StatType.Force]);
            g.Continue();g.ToggleHero(other);
            Assert.AreEqual(0,g.PreviewChance().EventModifier);
            Assert.AreEqual(2,g.PreviewChance().TeamStats[StatType.Force]);
        }
    }

    public class WolfSpiritTests
    {
        [Test]
        public void WolfFailure_UsesInjuredCardAndRecoversAfterOneMission()
        {
            var wolf=Fixtures.MakeHero("ibliskurt",new StatBlock(7,8,5,2,6),TraitCatalog.Create("wolf_spirit"));
            var ally=Fixtures.MakeHero("ally",new StatBlock(10,10,10,10,10));
            var campaign=Fixtures.TwoMissionCampaign();campaign.missions[0].chanceCap=50;campaign.missions[0].requirements=Fixtures.S(10,10,10,10,10);
            var g=new DispatchGame(campaign,new[]{wolf,ally},new FixedRandom(100,1,1));
            g.Start();g.ToggleHero(wolf);g.Dispatch();
            Assert.IsTrue(wolf.IsInjured);Assert.AreEqual(1,wolf.Condition.MissionsRemaining);
            Assert.AreEqual(CardState.Injured,wolf.CardState);
            g.Continue();Assert.IsFalse(g.ToggleHero(wolf));g.ToggleHero(ally);g.Dispatch();
            Assert.IsTrue(wolf.IsAvailable);Assert.AreEqual(CardState.Normal,wolf.CardState);
        }

        [Test]
        public void WolfSuper_UsesExplicitBonusAndRevertsOnFailure()
        {
            var def=new HeroDef {id="ibliskurt",portrait="ibliskurt",trait="wolf_spirit",
                stats=Fixtures.S(7,8,5,2,6),superStats=Fixtures.S(2,1,0,0,2)};
            var wolf=new HeroFactory().Create(def);
            Assert.IsInstanceOf<WolfSpiritTrait>(wolf.Trait);
            for(int i=0;i<3;i++)wolf.RecordMissionOutcome(true);
            Assert.AreEqual(CardState.Super,wolf.CardState);
            Assert.AreEqual(9,wolf.EffectiveStats[StatType.Force]);
            Assert.AreEqual(9,wolf.EffectiveStats[StatType.Speed]);
            Assert.AreEqual(8,wolf.EffectiveStats[StatType.Grit]);
            wolf.RecordMissionOutcome(false);
            Assert.AreEqual(CardState.Normal,wolf.CardState);
            Assert.AreEqual(7,wolf.EffectiveStats[StatType.Force]);
        }

        [Test]
        public void WolfRegeneration_DoesNotBypassTeamShield()
        {
            var wolf=Fixtures.MakeHero("wolf",new StatBlock(7,8,5,2,6),new WolfSpiritTrait());
            var shield=Fixtures.MakeHero("shield",new StatBlock(1,1,1,1,1),new ShieldTrait());
            var campaign=Fixtures.TwoMissionCampaign();campaign.missions[0].chanceCap=50;campaign.missions[0].requirements=Fixtures.S(10,10,10,10,10);
            var g=new DispatchGame(campaign,new[]{wolf,shield},new FixedRandom(100,1));
            g.Start();g.ToggleHero(wolf);g.ToggleHero(shield);g.Dispatch();
            Assert.IsFalse(wolf.IsInjured);Assert.IsInstanceOf<RestingCondition>(wolf.Condition);
        }
    }

    public class StellarEnergyTests
    {
        private static Hero Nova() => new HeroFactory().Create(new HeroDef {
            id="supernova",portrait="supernova",trait="stellar_energy",
            stats=Fixtures.S(7,7,0,0,7),superStats=Fixtures.S(2,2,0,0,1)
        });

        [Test]
        public void NovaSuccess_RestsForTwoMissionsThenReturns()
        {
            var nova=Nova();
            var g=new DispatchGame(Fixtures.TwoMissionCampaign(),new[]{nova},new FixedRandom(1));
            g.Start();g.ToggleHero(nova);g.Dispatch();
            Assert.IsTrue(g.LastResult.Success);Assert.IsInstanceOf<RestingCondition>(nova.Condition);
            Assert.AreEqual(2,nova.Condition.MissionsRemaining);
            Assert.AreEqual(CardState.Normal,nova.CardState);
            nova.PassMissionWithoutHero();Assert.IsFalse(nova.IsAvailable);
            Assert.AreEqual(1,nova.Condition.MissionsRemaining);
            nova.PassMissionWithoutHero();Assert.IsTrue(nova.IsAvailable);
        }

        [Test]
        public void NovaFailure_UsesNormalCardAndEnergyRestNotInjuryOrDepression()
        {
            var nova=Nova();var c=Fixtures.TwoMissionCampaign();c.missions[0].chanceCap=50;c.missions[0].requirements=Fixtures.S(10,10,10,10,10);
            var g=new DispatchGame(c,new[]{nova},new FixedRandom(100));
            g.Start();g.ToggleHero(nova);g.Dispatch();
            Assert.IsFalse(g.LastResult.Success);Assert.IsFalse(nova.IsInjured);
            Assert.IsFalse(g.LastResult.Heroes[0].Injured);
            Assert.IsInstanceOf<RestingCondition>(nova.Condition);
            Assert.AreEqual(2,nova.Condition.MissionsRemaining);Assert.AreEqual(CardState.Normal,nova.CardState);
        }

        [Test]
        public void NovaThirdSuccess_ActivatesSuperWithoutRestAndPreservesZeroMentalStats()
        {
            var nova=Nova();nova.RecordMissionOutcome(true);nova.RecordMissionOutcome(true);
            var g=new DispatchGame(Fixtures.TwoMissionCampaign(),new[]{nova},new FixedRandom(1));
            g.Start();g.ToggleHero(nova);g.Dispatch();
            Assert.AreEqual(CardState.Super,nova.CardState);Assert.IsTrue(nova.IsAvailable);
            Assert.AreEqual(9,nova.EffectiveStats[StatType.Force]);
            Assert.AreEqual(9,nova.EffectiveStats[StatType.Speed]);
            Assert.AreEqual(8,nova.EffectiveStats[StatType.Grit]);
            Assert.AreEqual(0,nova.EffectiveStats[StatType.Intellect]);
            Assert.AreEqual(0,nova.EffectiveStats[StatType.Charisma]);
        }

        [Test]
        public void NovaFailedDisruption_CannotInjureEnergyBodyAndSuperFailureRestoresRest()
        {
            var nova=Nova();for(int i=0;i<3;i++)nova.RecordMissionOutcome(true);
            var c=Fixtures.TwoMissionCampaign(true);c.missions[0].chanceCap=50;c.missions[0].requirements=Fixtures.S(10,10,10,10,10);c.missions[0].disruption.options[0].threshold=20;
            var g=new DispatchGame(c,new[]{nova},new FixedRandom(100,100));
            g.Start();g.ToggleHero(nova);g.Dispatch();g.ResolveDisruption(0);
            Assert.IsFalse(g.LastResult.Disruption.Success);Assert.IsFalse(g.LastResult.Success);
            Assert.IsFalse(nova.IsInjured);Assert.IsFalse(nova.IsSuper);
            Assert.IsInstanceOf<RestingCondition>(nova.Condition);
            Assert.AreEqual(2,nova.Condition.MissionsRemaining);Assert.AreEqual(CardState.Normal,nova.CardState);
        }
    }

    public class RadarRegionTests
    {
        // Independent ray-casting polygon containment, not the radial sampler.
        private static bool Inside(double[] shape,double x,double y)
        {
            bool inside=false;
            for(int i=0,j=4;i<5;j=i++){
                double ai=(90-i*72)*System.Math.PI/180,aj=(90-j*72)*System.Math.PI/180;
                double ax=System.Math.Cos(ai)*shape[i],ay=System.Math.Sin(ai)*shape[i];
                double bx=System.Math.Cos(aj)*shape[j],by=System.Math.Sin(aj)*shape[j];
                double dx=bx-ax,dy=by-ay,den=dx*dx+dy*dy;
                double t=den>0?System.Math.Max(0,System.Math.Min(1,((x-ax)*dx+(y-ay)*dy)/den)):0;
                if(System.Math.Pow(x-ax-t*dx,2)+System.Math.Pow(y-ay-t*dy,2)<1e-16)return true;
                if((ay>y)!=(by>y) && x<(bx-ax)*(y-ay)/(by-ay)+ax)inside=!inside;
            }
            return inside;
        }
        [Test]
        public void PuckPath_StaysInConcaveBlueRegionForWholeAnimation()
        {
            var blue=new double[]{.6,.2,.4,.1,.5};
            for(int frame=0;frame<10000;frame++){
                double phase=frame*.013,radial=.18+.65*System.Math.Abs(System.Math.Sin(frame*.029));
                double x,y;RadarGeometry.Point(blue,phase,radial,out x,out y);
                Assert.IsTrue(Inside(blue,x,y),"Frame "+frame);
            }
        }
        [Test]
        public void PuckLanding_UsesBlueGoldIntersectionForWinAndBlueOnlyForLoss()
        {
            var blue=new double[]{.6,.2,.4,.1,.5};var gold=new double[]{.8,.6,.1,0,.7};
            for(int roll=1;roll<=100;roll++)foreach(bool success in new[]{true,false}){
                double phase,radial,x,y;RadarGeometry.Landing(blue,gold,success,roll,out phase,out radial);
                RadarGeometry.Point(blue,phase,radial,out x,out y);
                Assert.IsTrue(Inside(blue,x,y));Assert.AreEqual(success,Inside(gold,x,y));
            }
        }
        [Test]
        public void NoOverlap_HasZeroChanceEvenWithMinimumChanceRule()
        {
            var h=Fixtures.MakeHero("line",new StatBlock(5,0,0,0,0));
            var m=new MissionBuilder("region").Requiring(new StatBlock(5,5,5,5,5)).Build();
            Assert.AreEqual(0,new CoverageSuccessCalculator().Calculate(m,new[]{h},null,0).FinalChance);
        }
    }

    public class CheckpointTests
    {
        private static Hero A()=>Fixtures.MakeHero("a",new StatBlock(6,6,4,4,6));
        private static Hero B()=>Fixtures.MakeHero("b",new StatBlock(4,4,6,6,4));
        [Test]
        public void Checkpoint_ResumesNextMissionWithXpStatsCoffeeFlagsAndSynergy()
        {
            var a=A();var b=B();var c=Fixtures.TwoMissionCampaign();
            var g=new DispatchGame(c,new[]{a,b},new FixedRandom(1));
            g.Start();g.ToggleHero(a);g.ToggleHero(b);g.Dispatch();
            Assert.IsTrue(g.SpendPoint(a,StatType.Force));
            var checkpoint=g.CaptureCheckpoint();
            var ra=A();var rb=B();var restored=new DispatchGame(c,new[]{ra,rb});restored.RestoreCheckpoint(checkpoint);
            Assert.AreEqual(GamePhase.Planning,restored.Phase);Assert.AreEqual("b",restored.CurrentMission.Id);
            Assert.AreEqual(2,restored.MissionNumber);Assert.AreEqual(1,restored.Completed.Count);
            Assert.AreEqual(a.Xp,ra.Xp);Assert.AreEqual(a.Level,ra.Level);Assert.AreEqual(7,ra.BaseStats[StatType.Force]);
            Assert.AreEqual(0,ra.UnspentPoints);Assert.AreEqual(a.Stress,ra.Stress);
            Assert.IsInstanceOf<RestingCondition>(ra.Condition);Assert.AreEqual(1,ra.SuccessStreak);
            Assert.IsTrue(restored.Flags.Contains("a_ok"));Assert.AreEqual(1,restored.Synergies.LevelOf(ra,rb));
            Assert.AreEqual(0,restored.Team.Count);
            g.Continue();g.UseCoffee(a);
            var second=new DispatchGame(c,new[]{A(),B()});second.RestoreCheckpoint(g.CaptureCheckpoint());
            Assert.AreEqual(1,second.Coffee.Remaining);Assert.IsTrue(second.Heroes[0].IsAvailable);
        }
        [Test]
        public void Checkpoint_KeepsInjuryDemoralizationAndSuperState()
        {
            var a=A();var b=B();var g=new DispatchGame(Fixtures.TwoMissionCampaign(),new[]{a,b});g.Start();
            a.SetCondition(new InjuredCondition(2));b.SetCondition(new DemoralizedCondition(1));
            for(int i=0;i<3;i++)a.RecordMissionOutcome(true);
            var ra=A();var rb=B();var restored=new DispatchGame(Fixtures.TwoMissionCampaign(),new[]{ra,rb});restored.RestoreCheckpoint(g.CaptureCheckpoint());
            Assert.IsTrue(ra.IsSuper);Assert.IsTrue(ra.IsInjured);Assert.AreEqual(2,ra.Condition.MissionsRemaining);
            Assert.AreEqual(CardState.Injured,ra.CardState);Assert.IsInstanceOf<DemoralizedCondition>(rb.Condition);
        }
        [Test]
        public void Checkpoint_CompletedCampaignRestoresEndingWithoutReplayingFinal()
        {
            var a=Fixtures.MakeHero("a",new StatBlock(10,10,10,10,10),new CourierTrait());
            var g=new DispatchGame(Fixtures.TwoMissionCampaign(),new[]{a},new FixedRandom(1));
            g.Start();g.ToggleHero(a);g.Dispatch();g.Continue();g.ToggleHero(a);g.Dispatch();
            var restored=new DispatchGame(Fixtures.TwoMissionCampaign(),new[]{Fixtures.MakeHero("a",a.BaseStats,new CourierTrait())});
            restored.RestoreCheckpoint(g.CaptureCheckpoint());
            Assert.AreEqual(GamePhase.CampaignEnd,restored.Phase);Assert.AreEqual(CampaignEnding.Good,restored.Ending);
            Assert.AreEqual(2,restored.Successes);
        }
        [Test]
        public void Checkpoint_RejectsUnsupportedVersionAndWrongMissionOrder()
        {
            var g=new DispatchGame(Fixtures.TwoMissionCampaign(),new[]{A()});g.Start();var cp=g.CaptureCheckpoint();cp.version=99;
            Assert.Throws<System.InvalidOperationException>(()=>new DispatchGame(Fixtures.TwoMissionCampaign(),new[]{A()}).RestoreCheckpoint(cp));
            cp.version=1;cp.nextMission="b";
            Assert.Throws<System.InvalidOperationException>(()=>new DispatchGame(Fixtures.TwoMissionCampaign(),new[]{A()}).RestoreCheckpoint(cp));
        }
    }

}
