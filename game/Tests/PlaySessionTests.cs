using Tactica2.Sim;

namespace Tactica2.Tests;

public sealed class PlaySessionTests
{
    [Fact]
    public void StartsWithScenarioSpecificPlanningActions()
    {
        var session = new PlaySession(TestScenario.LoadBananaExecute());

        var labels = session.GetLegalActions().Select(action => action.Label).ToArray();

        Assert.Equal(PlayPhase.Planning, session.Phase);
        Assert.Contains("Smoke CT", labels);
        Assert.Contains("Flash Coffins", labels);
        Assert.Contains("Swing Banana", labels);
        Assert.DoesNotContain("Trade Coffins", labels);
    }

    [Fact]
    public void BananaSwingFreezesIntoContactDecisionWithTrade()
    {
        var session = new PlaySession(TestScenario.LoadBananaExecute());

        Apply(session, "Smoke CT");
        Apply(session, "Flash Coffins");
        var turn = Apply(session, "Swing Banana");

        Assert.Equal(PlayPhase.ContactDecision, turn.Phase);
        Assert.Contains(turn.Events, item => item.Kind == TacticalEventKind.ContactTriggered);
        Assert.Contains(session.GetLegalActions(), action => action.Label == "Trade Coffins");
    }

    [Fact]
    public void UnflashedBananaSwingDownsEntryButKeepsTradeWindow()
    {
        var session = new PlaySession(TestScenario.LoadBananaExecute());

        Apply(session, "Smoke CT");
        var turn = Apply(session, "Swing Banana");
        var entry = session.Snapshot.Units.Single(unit => unit.Id == "t_entry");

        Assert.Equal(PlayPhase.ContactDecision, turn.Phase);
        Assert.False(entry.Alive);
        Assert.Contains(turn.Events, item => item.Kind == TacticalEventKind.ReactionShotFired);
        Assert.Contains(turn.Events, item => item.Kind == TacticalEventKind.TradeAvailable);
        Assert.Contains(session.GetLegalActions(), action => action.Label == "Trade Coffins");
    }

    [Fact]
    public void RecommendedInteractivePathReachesDebrief()
    {
        var session = new PlaySession(TestScenario.LoadBananaExecute());

        for (var index = 0; index < 12 && session.Phase != PlayPhase.Debrief; index++)
        {
            var action = session.GetRecommendedAction();
            Assert.NotNull(action);
            session.ApplyAction(action);
        }

        var snapshot = session.Snapshot;
        var debrief = session.BuildDebrief();

        Assert.Equal(PlayPhase.Debrief, session.Phase);
        Assert.True(snapshot.BombPlanted);
        Assert.Equal("T", snapshot.RoundWinner);
        Assert.True(debrief.Won);
        Assert.Contains(debrief.Lines, line => line.Contains("First contact", StringComparison.OrdinalIgnoreCase));
    }

    private static PlayTurnResult Apply(PlaySession session, string label)
    {
        var action = session.GetLegalActions().Single(item => item.Label == label);
        return session.ApplyAction(action);
    }
}
