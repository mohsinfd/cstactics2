namespace PhoenixBreach.Planning
{
    /// <summary>
    /// Prepared actor identity and its native payload must remain stable through
    /// dispatch. Ports should use immutable fields for prepared move data.
    /// </summary>
    public interface IPreparedMove
    {
        int ActorId { get; }
    }

    /// <summary>
    /// Preparation validates without spending or executing. Start may invoke completion
    /// synchronously, but a thrown Start cannot promise rollback of native effects.
    /// </summary>
    public interface IMovePort<TPrepared> where TPrepared : class, IPreparedMove
    {
        bool TryPrepare(MoveOrder order, out TPrepared prepared, out string error);
        void Start(TPrepared prepared);
    }
}
