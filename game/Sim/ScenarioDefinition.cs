using System.Collections.Generic;

namespace Tactica2.Sim;

public sealed class ScenarioDefinition
{
    public string Scenario { get; set; } = "";

    public string Title { get; set; } = "";

    public string Map { get; set; } = "";

    public ObjectiveDefinition Objective { get; set; } = new();

    public BoardDefinition Board { get; set; } = new();

    public List<UnitDefinition> Units { get; set; } = new();

    public ScriptDefinition Script { get; set; } = new();
}

public sealed class ObjectiveDefinition
{
    public string Side { get; set; } = "T";

    public List<string> Win { get; set; } = new();
}

public sealed class BoardDefinition
{
    public List<BoardNode> Nodes { get; set; } = new();

    public List<BoardEdge> Edges { get; set; } = new();

    public List<LosLine> Los { get; set; } = new();

    public List<string> UtilityTargets { get; set; } = new();

    public List<string> PlantSites { get; set; } = new();
}

public sealed class BoardNode
{
    public string Id { get; set; } = "";

    public int X { get; set; }

    public int Y { get; set; }

    public string Cover { get; set; } = "none";
}

public sealed class BoardEdge
{
    public string From { get; set; } = "";

    public string To { get; set; } = "";

    public bool OneWay { get; set; }
}

public sealed class LosLine
{
    public string From { get; set; } = "";

    public string To { get; set; } = "";

    public string BlockedBy { get; set; } = "";

    public bool OneWay { get; set; }
}

public sealed class UnitDefinition
{
    public string Id { get; set; } = "";

    public string Team { get; set; } = "";

    public string Role { get; set; } = "";

    public string Spawn { get; set; } = "";

    public string Loadout { get; set; } = "";

    public string Behavior { get; set; } = "";
}

public sealed class ScriptDefinition
{
    public List<TacticalOrder> ActionDeck { get; set; } = new();

    public List<TacticalOrder> RecommendedPlan { get; set; } = new();
}

public sealed class TacticalOrder
{
    public string Unit { get; set; } = "";

    public string Action { get; set; } = "";

    public string Target { get; set; } = "";

    public string Label { get; set; } = "";
}
