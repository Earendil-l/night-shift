using System;
using System.Collections.Generic;
using Nobet.Core.Stats;

namespace Nobet.Core.Heroes
{
    /// <summary>
    /// STRATEGY pattern: each hero carries one trait object that tweaks the shared rules
    /// (rest length, stress, injury, disruption checks...). Adding a new hero ability means
    /// adding a new class, not editing the mission resolution code (Open/Closed principle).
    /// </summary>
    public interface ITrait
    {
        string Id { get; }
        string Name { get; }
        string Description { get; }

        int ModifyRestLength(int baseRest);
        int ModifyInjuryLength(int baseInjury);
        float SelfStressMultiplier { get; }
        float TeamStressMultiplier { get; }
        bool CanBeInjured { get; }
        bool ProtectsTeamFromInjury { get; }
        int DisruptionBonus { get; }
        /// <summary>Bonus for a disruption check on a specific stat (defaults to <see cref="DisruptionBonus"/>).</summary>
        int DisruptionBonusFor(StatType stat);
        bool CanRewindFailure { get; }
        IHeroCondition FailureCondition { get; }
    }

    /// <summary>Neutral defaults so each concrete trait only overrides what it changes.</summary>
    public abstract class TraitBase : ITrait
    {
        public abstract string Id { get; }
        public abstract string Name { get; }
        public abstract string Description { get; }
        public virtual int ModifyRestLength(int baseRest) => baseRest;
        public virtual int ModifyInjuryLength(int baseInjury) => baseInjury;
        public virtual float SelfStressMultiplier => 1f;
        public virtual float TeamStressMultiplier => 1f;
        public virtual bool CanBeInjured => true;
        public virtual bool ProtectsTeamFromInjury => false;
        public virtual int DisruptionBonus => 0;
        public virtual int DisruptionBonusFor(StatType stat) => DisruptionBonus;
        public virtual bool CanRewindFailure => false;
        public virtual IHeroCondition FailureCondition => null;
    }

    /// <summary>KARA YILDIZ: leg thrusters and the arm firing system help in sudden, physical situations.</summary>
    public sealed class ThrusterTrait : TraitBase
    {
        public override string Id => "thrusters";
        public override string Name => "Roket İtki";
        public override string Description => "Bacaklarındaki itici roketler ve kol silahı sayesinde ani gelişmelerde Güç ve Hız kontrollerine +2 alır.";
        public override int DisruptionBonusFor(StatType stat) =>
            stat == StatType.Force || stat == StatType.Speed ? 2 : 0;
    }

    // Regeneration shortens physical recovery; failed-mission injury state remains available
    // to represent remorse and emotional recovery, so the injured portrait still appears.
    public sealed class IceRegenerationTrait : TraitBase
    {
        public override string Id => "ice_regeneration";
        public override string Name => "Buz Yenilenmesi";
        public override string Description => "Yenilenen buz bedeni dinlenme süresini bir görev azaltır; başarısızlık sonrası toparlanma gerekir.";
        public override int ModifyRestLength(int baseRest) => Math.Max(0, baseRest - 1);
    }

    public sealed class NoTrait : TraitBase
    {
        public override string Id => "none";
        public override string Name => "-";
        public override string Description => "Özel yetenek yok.";
    }

    public sealed class ShieldTrait : TraitBase
    {
        public override string Id => "shield";
        public override string Name => "Kalkan";
        public override string Description => "Aynı görevdeki ekip arkadaşları yaralanmaz.";
        public override bool ProtectsTeamFromInjury => true;
    }

    public sealed class CalmingTrait : TraitBase
    {
        public override string Id => "calming";
        public override string Name => "Sakin Su";
        public override string Description => "Birlikte gittiği ekibin aldığı stres yarıya iner.";
        public override float TeamStressMultiplier => 0.5f;
    }

    public sealed class RemoteTrait : TraitBase
    {
        public override string Id => "remote";
        public override string Name => "Uzaktan Bağlantı";
        public override string Description => "Merkezden çalıştığı için asla yaralanmaz.";
        public override bool CanBeInjured => false;
    }

    public sealed class GhostRemoteTrait : TraitBase
    {
        public override string Id => "ghost_remote";
        public override string Name => "Hayalet Bağlantı";
        public override string Description => "Uzaktan çalışır, fiziksel olarak yaralanmaz. Başarısızlık sonrası bir görev boyunca moralini toplar.";
        public override bool CanBeInjured => false;
        public override IHeroCondition FailureCondition => new DemoralizedCondition(1);
    }

    public sealed class WolfSpiritTrait : TraitBase
    {
        public override string Id => "wolf_spirit";
        public override string Name => "Kurt Ruhu";
        public override string Description => "Kanla yenilenir: yaralanınca bir görev boyunca iyileşir. Üç ardışık başarı kurt adam formunu açar.";
        public override int ModifyInjuryLength(int baseInjury) => Math.Max(1, baseInjury - 1);
    }

    public sealed class StellarEnergyTrait : TraitBase
    {
        public override string Id => "stellar_energy";
        public override string Name => "Yıldız Enerjisi";
        public override string Description => "Enerji bedeni yaralanmaz. Görev sonrası enerjisini iki görev boyunca yeniler; süper modda dinlenmez.";
        public override bool CanBeInjured => false;
        public override int ModifyRestLength(int baseRest) => baseRest + 1;
    }

    public sealed class CourierTrait : TraitBase
    {
        public override string Id => "courier";
        public override string Name => "Durmak Yok";
        public override string Description => "Görevden sonra dinlenmeye ihtiyaç duymaz ama %50 daha fazla stres alır.";
        public override int ModifyRestLength(int baseRest) => 0;
        public override float SelfStressMultiplier => 1.5f;
    }

    public sealed class IntuitionTrait : TraitBase
    {
        public override string Id => "intuition";
        public override string Name => "Sezgi";
        public override string Description => "Ani gelişmelerde tüm kontrollerine +2 alır.";
        public override int DisruptionBonus => 2;
    }

    public sealed class RewindTrait : TraitBase
    {
        public override string Id => "rewind";
        public override string Name => "Geri Sarma";
        public override string Description => "Vardiya başına bir kez, başarısız bir görevi geri sarıp yeniden dener.";
        public override bool CanRewindFailure => true;
    }

    /// <summary>Registry of trait constructors, keyed by the id used in the content files.</summary>
    public static class TraitCatalog
    {
        private static readonly Dictionary<string, Func<ITrait>> Constructors =
            new Dictionary<string, Func<ITrait>>(StringComparer.OrdinalIgnoreCase)
            {
                { "shield", () => new ShieldTrait() },
                { "calming", () => new CalmingTrait() },
                { "remote", () => new RemoteTrait() },
                { "ghost_remote", () => new GhostRemoteTrait() },
                { "courier", () => new CourierTrait() },
                { "wolf_spirit", () => new WolfSpiritTrait() },
                { "stellar_energy", () => new StellarEnergyTrait() },
                { "intuition", () => new IntuitionTrait() },
                { "rewind", () => new RewindTrait() },
                { "thrusters", () => new ThrusterTrait() },
                { "ice_regeneration", () => new IceRegenerationTrait() },
            };

        public static ITrait Create(string id)
        {
            if (!string.IsNullOrEmpty(id) && Constructors.TryGetValue(id, out var ctor)) return ctor();
            return new NoTrait();
        }

        public static void Register(string id, Func<ITrait> ctor) => Constructors[id] = ctor;
    }
}
