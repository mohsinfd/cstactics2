using System;
using System.Collections.Generic;

namespace Tactica2.Sim;

public sealed class TacticalEngine
{
    public ReplayResult RunRecommendedPlan(ScenarioDefinition scenario)
    {
        return Run(scenario, scenario.Script.RecommendedPlan);
    }

    public ReplayResult Run(ScenarioDefinition scenario, IEnumerable<TacticalOrder> orders)
    {
        var validation = ScenarioValidator.Validate(scenario);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException("Scenario is invalid: " + string.Join("; ", validation.Errors));
        }

        var runtime = new TacticalRuntime(scenario);
        foreach (var order in orders)
        {
            runtime.ExecuteOrder(order);
            if (!string.IsNullOrWhiteSpace(runtime.State.RoundWinner))
            {
                break;
            }
        }

        return runtime.BuildResult();
    }
}

internal static class TacticalOrderExtensions
{
    public static string LabelOrAction(this TacticalOrder order)
    {
        return string.IsNullOrWhiteSpace(order.Label) ? order.Action : order.Label;
    }
}
