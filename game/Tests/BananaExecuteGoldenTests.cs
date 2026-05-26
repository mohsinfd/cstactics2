using Tactica2.Sim;

namespace Tactica2.Tests;

public sealed class BananaExecuteGoldenTests
{
    [Fact]
    public void BananaExecuteScenarioIsValid()
    {
        var scenario = LoadBananaExecute();

        var validation = ScenarioValidator.Validate(scenario);

        Assert.True(validation.IsValid, string.Join(Environment.NewLine, validation.Errors));
    }

    [Fact]
    public void RecommendedPlanCreatesContactTradeAndPlant()
    {
        var scenario = LoadBananaExecute();

        var result = new TacticalEngine().RunRecommendedPlan(scenario);

        Assert.Empty(result.EventsOfKind(TacticalEventKind.OrderRejected));
        Assert.True(result.BombPlanted);
        Assert.Equal("b_site", result.BombSite);
        Assert.Equal("T", result.RoundWinner);

        AssertMomentOrder(
            result,
            new Moment(TacticalEventKind.SmokeBlooms, "t_support", "ct_smoke"),
            new Moment(TacticalEventKind.MoveStarted, "t_entry", "banana_entry"),
            new Moment(TacticalEventKind.ContactTriggered, "t_entry", "ct_anchor"),
            new Moment(TacticalEventKind.ReactionShotFired, "ct_anchor", "t_entry"),
            new Moment(TacticalEventKind.UnitDowned, "t_entry", "ct_anchor"),
            new Moment(TacticalEventKind.TradeAvailable, "t_igl", "ct_anchor"),
            new Moment(TacticalEventKind.FlashPops, "t_support", "first_oranges"),
            new Moment(TacticalEventKind.UnitSuppressed, "t_support", "ct_site"),
            new Moment(TacticalEventKind.TradeShotFired, "t_igl", "ct_anchor"),
            new Moment(TacticalEventKind.UnitDowned, "ct_anchor", "t_igl"),
            new Moment(TacticalEventKind.BombPlanted, "t_igl", "b_site"),
            new Moment(TacticalEventKind.RoundEnded, "t_igl", "T"));

        var units = result.Units.ToDictionary(unit => unit.Id);
        Assert.False(units["t_entry"].Alive);
        Assert.False(units["ct_anchor"].Alive);
        Assert.True(units["t_igl"].Alive);
        Assert.True(units["ct_site"].Alive);
    }

    [Fact]
    public void ValidatorRejectsBrokenPlanTargets()
    {
        var scenario = LoadBananaExecute();
        scenario.Script.RecommendedPlan[0].Target = "missing_smoke";

        var validation = ScenarioValidator.Validate(scenario);

        Assert.False(validation.IsValid);
        Assert.Contains(validation.Errors, error => error.Contains("missing_smoke", StringComparison.OrdinalIgnoreCase));
    }

    private static ScenarioDefinition LoadBananaExecute()
    {
        return TestScenario.LoadBananaExecute();
    }

    private static void AssertMomentOrder(ReplayResult result, params Moment[] moments)
    {
        var cursor = -1;
        foreach (var moment in moments)
        {
            var next = result.Events
                .Select((item, index) => new { Event = item, Index = index })
                .FirstOrDefault(item => item.Index > cursor && Matches(item.Event, moment));

            Assert.True(
                next != null,
                $"Missing {moment.Kind} actor={moment.Actor} target={moment.Target} after event index {cursor}.");

            cursor = next.Index;
        }
    }

    private static bool Matches(TacticalEvent item, Moment moment)
    {
        return item.Kind == moment.Kind
            && item.Actor.Equals(moment.Actor, StringComparison.OrdinalIgnoreCase)
            && item.Target.Equals(moment.Target, StringComparison.OrdinalIgnoreCase);
    }

    private sealed record Moment(TacticalEventKind Kind, string Actor, string Target);
}
