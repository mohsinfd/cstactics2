using System;

namespace PhoenixBreach.Planning
{
    /// <summary>An immutable staged move belonging to one tactical lifecycle epoch.</summary>
    public sealed class MoveOrder
    {
        public MoveOrder(int actorId, long generation, WorldPoint destination)
        {
            if (actorId == 0)
                throw new ArgumentOutOfRangeException(nameof(actorId), "Actor ID must be nonzero.");
            if (generation <= 0)
                throw new ArgumentOutOfRangeException(nameof(generation), "Generation must be positive.");
            if (!destination.IsFinite)
                throw new ArgumentException("Destination coordinates must be finite.", nameof(destination));

            ActorId = actorId;
            Generation = generation;
            Destination = destination;
        }

        public int ActorId { get; }
        public long Generation { get; }
        public WorldPoint Destination { get; }
    }
}
