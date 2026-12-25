using System;
using System.Collections.Generic;

namespace PhoenixBreach.Planning
{
    /// <summary>
    /// Pure bounded move planning. Call from one serialized owner; native callbacks
    /// may reenter completion, while editing and reset are blocked during a commit.
    /// </summary>
    public sealed class OrderPlan<TPrepared> where TPrepared : class, IPreparedMove
    {
        private const float MinimumDestinationSeparation = 0.01f;
        private readonly int _capacity;
        private readonly List<MoveOrder> _orders;
        private readonly List<int> _activeActorIds;
        private readonly HashSet<int> _pendingActorIds = new HashSet<int>();
        private readonly HashSet<int> _startedActorIds = new HashSet<int>();
        private bool _committing;

        public OrderPlan(int capacity = 5)
        {
            if (capacity < 1 || capacity > 10)
                throw new ArgumentOutOfRangeException(nameof(capacity), "Capacity must be between 1 and 10.");

            _capacity = capacity;
            _orders = new List<MoveOrder>(capacity);
            _activeActorIds = new List<int>(capacity);
            Generation = 1;
            Phase = PlanPhase.Planning;
            FaultReason = string.Empty;
        }

        public long Generation { get; private set; }
        public long ExecutionId { get; private set; }
        public PlanPhase Phase { get; private set; }
        public string FaultReason { get; private set; }

        // Each read is detached: a caller cannot mutate the plan or observe later edits
        // through a previously obtained collection.
        public IReadOnlyList<MoveOrder> Orders => Array.AsReadOnly(_orders.ToArray());

        public IReadOnlyCollection<int> PendingActorIds
        {
            get
            {
                var pending = new List<int>(_pendingActorIds.Count);
                foreach (int actorId in _activeActorIds)
                {
                    if (_pendingActorIds.Contains(actorId))
                        pending.Add(actorId);
                }

                return Array.AsReadOnly(pending.ToArray());
            }
        }

        public bool TryStage(int actorId, WorldPoint destination, out string reason)
        {
            if (!CanEdit(out reason))
                return false;
            if (actorId == 0)
            {
                reason = "Actor ID must be nonzero.";
                return false;
            }
            if (!destination.IsFinite)
            {
                reason = "Destination coordinates must be finite.";
                return false;
            }

            int existingIndex = -1;
            for (int i = 0; i < _orders.Count; i++)
            {
                if (_orders[i].ActorId == actorId)
                    existingIndex = i;
                else if (DestinationsConflict(_orders[i].Destination, destination))
                {
                    reason = "Another staged actor already has this destination.";
                    return false;
                }
            }

            if (existingIndex < 0 && _orders.Count == _capacity)
            {
                reason = "The plan is at capacity.";
                return false;
            }

            var order = new MoveOrder(actorId, Generation, destination);
            if (existingIndex < 0)
                _orders.Add(order);
            else
                _orders[existingIndex] = order;

            reason = string.Empty;
            return true;
        }

        public bool TryRemove(int actorId, out string reason)
        {
            if (!CanEdit(out reason))
                return false;

            for (int i = 0; i < _orders.Count; i++)
            {
                if (_orders[i].ActorId != actorId)
                    continue;

                _orders.RemoveAt(i);
                reason = string.Empty;
                return true;
            }

            reason = "The actor has no staged move.";
            return false;
        }

        public bool TryClear(out string reason)
        {
            if (!CanEdit(out reason))
                return false;

            _orders.Clear();
            reason = string.Empty;
            return true;
        }

        /// <summary>
        /// Force-clears the lifecycle with a strictly newer caller-owned epoch.
        /// Reset must run outside TryPrepare/Start callbacks.
        /// </summary>
        public void Reset(long generation)
        {
            if (_committing)
                throw new InvalidOperationException("Cannot reset while a plan commit is in progress.");
            if (generation <= Generation)
                throw new ArgumentOutOfRangeException(nameof(generation), "Generation must be greater than the current generation.");

            Generation = generation;
            ExecutionId = 0;
            _orders.Clear();
            ClearActiveActors();
            Phase = PlanPhase.Planning;
            FaultReason = string.Empty;
        }

        public bool TryExecute(IMovePort<TPrepared> port, out string reason)
        {
            if (!CanEdit(out reason))
                return false;
            if (port == null)
            {
                reason = "A move port is required.";
                return false;
            }
            if (_orders.Count == 0)
            {
                reason = "The plan has no staged moves.";
                return false;
            }
            if (ExecutionId == long.MaxValue)
            {
                reason = "The execution ID is exhausted; reset is required.";
                return false;
            }
            if (!ValidateDestinations(out reason))
                return false;

            _committing = true;
            try
            {
                var preparedMoves = new TPrepared[_orders.Count];
                for (int i = 0; i < _orders.Count; i++)
                {
                    MoveOrder order = _orders[i];
                    try
                    {
                        if (!port.TryPrepare(order, out TPrepared prepared, out string error))
                        {
                            reason = string.IsNullOrWhiteSpace(error)
                                ? "Move preparation failed for actor " + order.ActorId + "."
                                : error;
                            return false;
                        }
                        if (prepared == null || prepared.ActorId != order.ActorId)
                        {
                            reason = "Prepared move does not match actor " + order.ActorId + ".";
                            return false;
                        }

                        preparedMoves[i] = prepared;
                    }
                    catch (Exception exception)
                    {
                        reason = "Move preparation failed for actor " + order.ActorId + ": " + exception.Message;
                        return false;
                    }
                }

                // A later preparation may have reused or mutated an earlier object.
                // Check the whole prepared batch again before allowing native effects.
                for (int i = 0; i < preparedMoves.Length; i++)
                {
                    try
                    {
                        if (preparedMoves[i].ActorId != _orders[i].ActorId)
                        {
                            reason = "Prepared move does not match actor " + _orders[i].ActorId + ".";
                            return false;
                        }
                    }
                    catch (Exception exception)
                    {
                        reason = "Prepared move validation failed for actor " + _orders[i].ActorId + ": " + exception.Message;
                        return false;
                    }
                }

                // Advance only after all preparation succeeds. Generation plus this
                // batch ID rejects callbacks from earlier moves in the same lifecycle.
                ExecutionId++;
                // Every ID is pending before any native action can invoke completion.
                ClearActiveActors();
                foreach (MoveOrder order in _orders)
                {
                    _activeActorIds.Add(order.ActorId);
                    _pendingActorIds.Add(order.ActorId);
                }
                Phase = PlanPhase.Executing;

                for (int i = 0; i < preparedMoves.Length; i++)
                {
                    int actorId = _orders[i].ActorId;
                    // A prior Start callback may have invalidated a later preparation.
                    // Recheck immediately before marking this actor started so the wrong
                    // native actor is never launched or left awaiting completion.
                    try
                    {
                        if (preparedMoves[i].ActorId != actorId)
                        {
                            FailExecution(Generation, ExecutionId,
                                "Prepared move no longer matches actor " + actorId
                                + ". Native effects may already have started; reset is required.");
                            reason = FaultReason;
                            return false;
                        }
                    }
                    catch (Exception exception)
                    {
                        FailExecution(Generation, ExecutionId,
                            "Prepared move validation failed before starting actor " + actorId + ": "
                            + exception.Message + " Native effects may already have started; reset is required.");
                        reason = FaultReason;
                        return false;
                    }
                    if (Phase == PlanPhase.Faulted)
                    {
                        reason = FaultReason;
                        return false;
                    }
                    _startedActorIds.Add(actorId);
                    try
                    {
                        port.Start(preparedMoves[i]);
                    }
                    catch (Exception exception)
                    {
                        Phase = PlanPhase.Faulted;
                        FaultReason = "Move start failed for actor " + actorId + ": " + exception.Message
                            + " Native effects may already have started; reset is required.";
                        // Unstarted actors can never complete. Started actors retain their
                        // pending callbacks, including the action whose Start threw.
                        RemoveUnstartedPendingActors();
                        reason = FaultReason;
                        return false;
                    }
                    if (Phase == PlanPhase.Faulted)
                    {
                        // Start can synchronously report a native rejection through
                        // FailExecution without throwing. Do not launch later orders.
                        reason = FaultReason;
                        return false;
                    }
                }

                // Only a fully dispatched plan loses its draft. A fault preserves it
                // for diagnosis, without offering replay or claiming rollback.
                _orders.Clear();
                reason = string.Empty;
                return true;
            }
            finally
            {
                _committing = false;
                ReturnToPlanningIfComplete();
            }
        }

        /// <summary>Accepts a matching callback only after that actor's Start was entered.</summary>
        public bool CompleteActor(int actorId, long generation, long executionId)
        {
            if (generation != Generation
                || executionId != ExecutionId
                || (Phase != PlanPhase.Executing && Phase != PlanPhase.Faulted)
                || !_startedActorIds.Contains(actorId)
                || !_pendingActorIds.Remove(actorId))
                return false;

            _startedActorIds.Remove(actorId);
            ReturnToPlanningIfComplete();
            return true;
        }

        /// <summary>
        /// Records a matching native execution failure without claiming rollback or
        /// refund. Started actors can still complete; only Reset clears the fault.
        /// A blank reason for the active execution is an invalid argument.
        /// </summary>
        public bool FailExecution(long generation, long executionId, string reason)
        {
            if (Phase != PlanPhase.Executing || generation != Generation || executionId != ExecutionId)
                return false;
            if (string.IsNullOrWhiteSpace(reason))
                throw new ArgumentException("An execution failure reason is required.", nameof(reason));

            Phase = PlanPhase.Faulted;
            FaultReason = reason;
            RemoveUnstartedPendingActors();
            return true;
        }

        private bool CanEdit(out string reason)
        {
            if (_committing)
            {
                reason = "A plan commit is in progress.";
                return false;
            }
            if (Phase == PlanPhase.Faulted)
            {
                reason = "The plan is faulted; reset is required. " + FaultReason;
                return false;
            }
            if (Phase == PlanPhase.Executing)
            {
                reason = "The plan is executing.";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        private bool ValidateDestinations(out string reason)
        {
            for (int i = 0; i < _orders.Count; i++)
            {
                for (int j = i + 1; j < _orders.Count; j++)
                {
                    if (DestinationsConflict(_orders[i].Destination, _orders[j].Destination))
                    {
                        reason = "Two staged actors share a destination.";
                        return false;
                    }
                }
            }

            reason = string.Empty;
            return true;
        }

        private static bool DestinationsConflict(WorldPoint first, WorldPoint second)
        {
            // Double arithmetic avoids overflow when two finite float coordinates
            // are far apart. A distance exactly equal to 0.01f remains legal.
            double dx = (double)first.X - second.X;
            double dy = (double)first.Y - second.Y;
            double dz = (double)first.Z - second.Z;
            double minimum = MinimumDestinationSeparation;
            return dx * dx + dy * dy + dz * dz < minimum * minimum;
        }

        private void ReturnToPlanningIfComplete()
        {
            if (_committing || Phase != PlanPhase.Executing || _pendingActorIds.Count != 0)
                return;

            ClearActiveActors();
            Phase = PlanPhase.Planning;
        }

        private void ClearActiveActors()
        {
            _activeActorIds.Clear();
            _pendingActorIds.Clear();
            _startedActorIds.Clear();
        }

        private void RemoveUnstartedPendingActors()
        {
            _pendingActorIds.RemoveWhere(id => !_startedActorIds.Contains(id));
        }
    }
}
