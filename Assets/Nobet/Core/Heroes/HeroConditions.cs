namespace Nobet.Core.Heroes
{
    /// <summary>
    /// STATE pattern: a hero's availability. Each state decides what happens when a mission
    /// passes without that hero, so the transition rules live next to the state they belong to
    /// instead of in one big switch statement.
    /// </summary>
    public interface IHeroCondition
    {
        string Key { get; }
        string DisplayName { get; }
        bool IsAvailable { get; }
        /// <summary>How many more missions the hero sits out (0 for available/deployed).</summary>
        int MissionsRemaining { get; }
        /// <summary>Called when a mission is resolved and this hero was NOT on it.</summary>
        IHeroCondition OnMissionPassed();
    }

    public sealed class AvailableCondition : IHeroCondition
    {
        public static readonly AvailableCondition Instance = new AvailableCondition();
        private AvailableCondition() { }
        public string Key => "available";
        public string DisplayName => "Hazır";
        public bool IsAvailable => true;
        public int MissionsRemaining => 0;
        public IHeroCondition OnMissionPassed() => this;
    }

    public sealed class DeployedCondition : IHeroCondition
    {
        public static readonly DeployedCondition Instance = new DeployedCondition();
        private DeployedCondition() { }
        public string Key => "deployed";
        public string DisplayName => "Görevde";
        public bool IsAvailable => false;
        public int MissionsRemaining => 0;
        // A deployed hero always receives an explicit new state when the mission resolves.
        public IHeroCondition OnMissionPassed() => this;
    }

    public sealed class RestingCondition : IHeroCondition
    {
        public RestingCondition(int missions) { MissionsRemaining = missions; }
        public string Key => "resting";
        public string DisplayName => "Dinleniyor";
        public bool IsAvailable => false;
        public int MissionsRemaining { get; }
        public IHeroCondition OnMissionPassed() =>
            MissionsRemaining <= 1 ? (IHeroCondition)AvailableCondition.Instance : new RestingCondition(MissionsRemaining - 1);
    }

    public sealed class DemoralizedCondition : IHeroCondition
    {
        public DemoralizedCondition(int missions) { MissionsRemaining = missions; }
        public string Key => "demoralized";
        public string DisplayName => "Moral bozuk";
        public bool IsAvailable => false;
        public int MissionsRemaining { get; }
        public IHeroCondition OnMissionPassed() => MissionsRemaining <= 1
            ? (IHeroCondition)AvailableCondition.Instance : new DemoralizedCondition(MissionsRemaining - 1);
    }

    public sealed class InjuredCondition : IHeroCondition
    {
        public InjuredCondition(int missions) { MissionsRemaining = missions; }
        public string Key => "injured";
        public string DisplayName => "Yaralı";
        public bool IsAvailable => false;
        public int MissionsRemaining { get; }
        public IHeroCondition OnMissionPassed() =>
            MissionsRemaining <= 1 ? (IHeroCondition)AvailableCondition.Instance : new InjuredCondition(MissionsRemaining - 1);
    }
}
