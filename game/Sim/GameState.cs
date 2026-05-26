using System;
using System.Collections.Generic;
using System.Linq;

namespace Tactica2.Sim;

internal sealed class GameState
{
    public GameState(ScenarioDefinition scenario)
    {
        Units = scenario.Units
            .Select(unit => new UnitState(unit))
            .ToDictionary(unit => unit.Id, StringComparer.OrdinalIgnoreCase);

        BombCarrierId = scenario.Units
            .FirstOrDefault(unit => unit.Loadout.Contains("bomb", StringComparison.OrdinalIgnoreCase))
            ?.Id;
    }

    public Dictionary<string, UnitState> Units { get; }

    public HashSet<string> ActiveSmokes { get; } = new(StringComparer.OrdinalIgnoreCase);

    public string? BombCarrierId { get; }

    public bool BombPlanted { get; set; }

    public string? BombSite { get; set; }

    public string? RoundWinner { get; set; }
}

internal sealed class UnitState
{
    public UnitState(UnitDefinition definition)
    {
        Id = definition.Id;
        Team = definition.Team;
        Role = definition.Role;
        Position = definition.Spawn;
        Loadout = definition.Loadout;
        Behavior = definition.Behavior;
        ActionPoints = definition.ActionPoints ?? 6;
    }

    public string Id { get; }

    public string Team { get; }

    public string Role { get; }

    public string Position { get; set; }

    public string Loadout { get; }

    public string Behavior { get; }

    public int ActionPoints { get; set; }

    public bool Alive { get; set; } = true;

    public bool Suppressed { get; set; }

    public bool ReactionSpent { get; set; }
}
