using System;
using System.Collections.Generic;
using System.Linq;

namespace Tactica2.Sim;

public static class ScenarioValidator
{
    public static ValidationResult Validate(ScenarioDefinition scenario)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(scenario.Scenario))
        {
            errors.Add("Scenario id is required.");
        }

        if (string.IsNullOrWhiteSpace(scenario.Map))
        {
            errors.Add("Map id is required.");
        }

        if (!IsKnownTeam(scenario.Objective.Side))
        {
            errors.Add("Objective side must be T or CT.");
        }

        var nodeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var node in scenario.Board.Nodes)
        {
            if (string.IsNullOrWhiteSpace(node.Id))
            {
                errors.Add("Board nodes must have ids.");
                continue;
            }

            if (!nodeIds.Add(node.Id))
            {
                errors.Add($"Duplicate board node '{node.Id}'.");
            }
        }

        foreach (var edge in scenario.Board.Edges)
        {
            RequireNode(edge.From, nodeIds, errors, $"Edge from '{edge.From}'");
            RequireNode(edge.To, nodeIds, errors, $"Edge to '{edge.To}'");
        }

        var utilityTargets = new HashSet<string>(scenario.Board.UtilityTargets, StringComparer.OrdinalIgnoreCase);
        foreach (var line in scenario.Board.Los)
        {
            RequireNode(line.From, nodeIds, errors, $"LOS from '{line.From}'");
            RequireNode(line.To, nodeIds, errors, $"LOS to '{line.To}'");

            if (!string.IsNullOrWhiteSpace(line.BlockedBy)
                && !utilityTargets.Contains(line.BlockedBy))
            {
                errors.Add($"LOS blocker '{line.BlockedBy}' is not declared as a utility target.");
            }
        }

        foreach (var plantSite in scenario.Board.PlantSites)
        {
            RequireNode(plantSite, nodeIds, errors, $"Plant site '{plantSite}'");
        }

        var unitIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var unit in scenario.Units)
        {
            if (string.IsNullOrWhiteSpace(unit.Id))
            {
                errors.Add("Units must have ids.");
                continue;
            }

            if (!unitIds.Add(unit.Id))
            {
                errors.Add($"Duplicate unit '{unit.Id}'.");
            }

            if (!IsKnownTeam(unit.Team))
            {
                errors.Add($"Unit '{unit.Id}' has unknown team '{unit.Team}'.");
            }

            RequireNode(unit.Spawn, nodeIds, errors, $"Spawn for unit '{unit.Id}'");
        }

        foreach (var order in scenario.Script.ActionDeck.Concat(scenario.Script.RecommendedPlan))
        {
            if (!unitIds.Contains(order.Unit))
            {
                errors.Add($"Plan order references missing unit '{order.Unit}'.");
            }

            ValidateOrderTarget(order, nodeIds, utilityTargets, unitIds, errors);
        }

        return new ValidationResult(errors.Count == 0, errors);
    }

    private static void ValidateOrderTarget(
        TacticalOrder order,
        HashSet<string> nodeIds,
        HashSet<string> utilityTargets,
        HashSet<string> unitIds,
        List<string> errors)
    {
        var action = order.Action.Trim().ToLowerInvariant();

        if (action is "move" or "plant" or "fall_back" or "continue")
        {
            RequireNode(order.Target, nodeIds, errors, $"Target for '{OrderName(order)}'");
            return;
        }

        if (action is "smoke")
        {
            if (!utilityTargets.Contains(order.Target) && !nodeIds.Contains(order.Target))
            {
                errors.Add($"Smoke target '{order.Target}' is neither a node nor a utility target.");
            }

            return;
        }

        if (action is "flash")
        {
            if (!nodeIds.Contains(order.Target))
            {
                errors.Add($"Flash target '{order.Target}' must be a board node.");
            }

            return;
        }

        if (action is "trade" or "shoot")
        {
            if (!unitIds.Contains(order.Target))
            {
                errors.Add($"Shot target '{order.Target}' is not a unit.");
            }

            return;
        }

        if (action != "hold")
        {
            errors.Add($"Unknown action '{order.Action}' in recommended plan.");
        }
    }

    private static void RequireNode(string id, HashSet<string> nodeIds, List<string> errors, string subject)
    {
        if (string.IsNullOrWhiteSpace(id) || !nodeIds.Contains(id))
        {
            errors.Add($"{subject} references missing board node.");
        }
    }

    private static bool IsKnownTeam(string team)
    {
        return team.Equals("T", StringComparison.OrdinalIgnoreCase)
            || team.Equals("CT", StringComparison.OrdinalIgnoreCase);
    }

    private static string OrderName(TacticalOrder order)
    {
        return string.IsNullOrWhiteSpace(order.Label) ? order.Action : order.Label;
    }
}

public sealed class ValidationResult
{
    public ValidationResult(bool isValid, IReadOnlyList<string> errors)
    {
        IsValid = isValid;
        Errors = errors;
    }

    public bool IsValid { get; }

    public IReadOnlyList<string> Errors { get; }
}
