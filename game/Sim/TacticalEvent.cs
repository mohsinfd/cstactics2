namespace Tactica2.Sim;

public sealed class TacticalEvent
{
    public int Sequence { get; set; }

    public TacticalEventKind Kind { get; set; }

    public string Actor { get; set; } = "";

    public string Target { get; set; } = "";

    public string Node { get; set; } = "";

    public string Message { get; set; } = "";
}

public enum TacticalEventKind
{
    TimingStarted,
    CalloutReached,
    ContactTriggered,
    ReactionShotFired,
    TradeShotFired,
    ShotHit,
    ShotMissed,
    UnitDowned,
    TradeAvailable,
    SmokeBlooms,
    FlashPops,
    UnitSuppressed,
    HoldSet,
    ContactContinued,
    BombPlanted,
    RoundEnded,
    PhaseChanged,
    OrderRejected
}
