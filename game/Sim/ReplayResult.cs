using System;
using System.Collections.Generic;
using System.Linq;

namespace Tactica2.Sim;

public sealed class ReplayResult
{
    public ReplayResult(IReadOnlyList<TacticalEvent> events, IReadOnlyList<UnitSnapshot> units, bool bombPlanted, string? bombSite, string? roundWinner)
    {
        Events = events;
        Units = units;
        BombPlanted = bombPlanted;
        BombSite = bombSite;
        RoundWinner = roundWinner;
    }

    public IReadOnlyList<TacticalEvent> Events { get; }

    public IReadOnlyList<UnitSnapshot> Units { get; }

    public bool BombPlanted { get; }

    public string? BombSite { get; }

    public string? RoundWinner { get; }

    public IReadOnlyList<TacticalEvent> EventsOfKind(TacticalEventKind kind)
    {
        return Events.Where(item => item.Kind == kind).ToArray();
    }
}

public sealed class UnitSnapshot
{
    public string Id { get; set; } = "";

    public string Team { get; set; } = "";

    public string Position { get; set; } = "";

    public bool Alive { get; set; }

    public int ActionPoints { get; set; }
}
