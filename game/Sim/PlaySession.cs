using System;
using System.Collections.Generic;
using System.Linq;

namespace Tactica2.Sim;

public sealed class PlaySession
{
    private readonly ScenarioDefinition _scenario;
    private readonly TacticalRuntime _runtime;
    private readonly HashSet<string> _usedActionKeys = new(StringComparer.OrdinalIgnoreCase);
    private PendingContact? _pendingContact;

    public PlaySession(ScenarioDefinition scenario)
    {
        var validation = ScenarioValidator.Validate(scenario);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException("Scenario is invalid: " + string.Join("; ", validation.Errors));
        }

        _scenario = scenario;
        _runtime = new TacticalRuntime(scenario);
        Phase = PlayPhase.Planning;
        _runtime.AddEvent(TacticalEventKind.PhaseChanged, "", "Planning", "", "Plan Beat.");
    }

    public PlayPhase Phase { get; private set; }

    public ReplayResult Snapshot => _runtime.BuildResult();

    public IReadOnlyList<TacticalEvent> Events => _runtime.Events;

    public IReadOnlyList<PlayableAction> GetLegalActions()
    {
        if (Phase == PlayPhase.Debrief)
        {
            return Array.Empty<PlayableAction>();
        }

        return ActionDeck()
            .Where(IsActionAllowedInCurrentPhase)
            .Where(order => !_usedActionKeys.Contains(ActionKey(order)))
            .Where(order => _runtime.CanExecuteOrder(order))
            .Select(order => new PlayableAction(order))
            .ToArray();
    }

    public PlayableAction? GetRecommendedAction()
    {
        var legal = GetLegalActions();
        foreach (var order in _scenario.Script.RecommendedPlan)
        {
            var match = legal.FirstOrDefault(action => SameOrder(action.Order, order));
            if (match != null)
            {
                return match;
            }
        }

        return legal.FirstOrDefault();
    }

    public PlayTurnResult ApplyAction(PlayableAction action)
    {
        if (Phase == PlayPhase.Debrief)
        {
            return new PlayTurnResult(Phase, Array.Empty<TacticalEvent>(), BuildDebrief());
        }

        var start = _runtime.Events.Count;
        ChangePhase(PlayPhase.Executing, $"{action.Label} executing.");
        var newEvents = _runtime.ExecuteOrder(action.Order);

        if (!newEvents.Any(item => item.Kind == TacticalEventKind.OrderRejected))
        {
            _usedActionKeys.Add(ActionKey(action.Order));
        }

        if (ClearsPendingContact(action.Order))
        {
            _pendingContact = null;
        }

        UpdatePendingContact(newEvents);
        UpdatePhaseAfterAction();

        var turnEvents = _runtime.Events.Skip(start).ToArray();
        return new PlayTurnResult(Phase, turnEvents, Phase == PlayPhase.Debrief ? BuildDebrief() : null);
    }

    public Debrief BuildDebrief()
    {
        var snapshot = Snapshot;
        var lines = new List<string>();
        var won = snapshot.RoundWinner == _scenario.Objective.Side;

        lines.Add(won
            ? $"SUCCESS: {_scenario.Objective.Side} side completed the objective."
            : "FAILED: the execute did not complete the objective.");

        if (snapshot.BombPlanted)
        {
            lines.Add($"Bomb planted at {DisplayNode(snapshot.BombSite)}.");
        }

        var firstContact = snapshot.Events.FirstOrDefault(item => item.Kind == TacticalEventKind.ContactTriggered);
        if (firstContact != null)
        {
            lines.Add($"First contact: {DisplayUnit(firstContact.Actor)} crossed the lane held by {DisplayUnit(firstContact.Target)} at {DisplayNode(firstContact.Node)}.");
        }

        var trade = snapshot.Events.FirstOrDefault(item => item.Kind == TacticalEventKind.TradeShotFired);
        if (trade != null)
        {
            lines.Add($"Trade call: {DisplayUnit(trade.Actor)} removed {DisplayUnit(trade.Target)}.");
        }

        var downed = snapshot.Units.Where(unit => !unit.Alive).Select(unit => DisplayUnit(unit.Id)).ToArray();
        lines.Add(downed.Length == 0 ? "No units down." : "Units down: " + string.Join(", ", downed) + ".");

        if (!won)
        {
            lines.Add("Retry focus: use utility before crossing a held lane, then trade the first contact.");
        }

        return new Debrief(won, lines);
    }

    private IEnumerable<TacticalOrder> ActionDeck()
    {
        return _scenario.Script.ActionDeck.Count == 0
            ? _scenario.Script.RecommendedPlan
            : _scenario.Script.ActionDeck;
    }

    private bool IsActionAllowedInCurrentPhase(TacticalOrder order)
    {
        var action = Normalize(order.Action);
        if (Phase == PlayPhase.Planning)
        {
            return action is "smoke" or "flash" or "move" or "hold" or "shoot" or "plant";
        }

        if (Phase == PlayPhase.ContactDecision)
        {
            return action is "trade" or "shoot" or "flash" or "fall_back" or "plant" or "continue";
        }

        return false;
    }

    private void UpdatePendingContact(IReadOnlyList<TacticalEvent> newEvents)
    {
        foreach (var item in newEvents)
        {
            if (item.Kind == TacticalEventKind.TradeAvailable)
            {
                _pendingContact = new PendingContact(item.Actor, item.Target);
            }
            else if (item.Kind == TacticalEventKind.ContactTriggered)
            {
                _pendingContact = new PendingContact(item.Actor, item.Target);
            }
        }

        if (_pendingContact == null)
        {
            return;
        }

        var snapshot = Snapshot;
        var target = snapshot.Units.FirstOrDefault(unit => unit.Id.Equals(_pendingContact.Target, StringComparison.OrdinalIgnoreCase));
        var actor = snapshot.Units.FirstOrDefault(unit => unit.Id.Equals(_pendingContact.Actor, StringComparison.OrdinalIgnoreCase));

        if (target == null || !target.Alive || actor == null || !actor.Alive || snapshot.RoundWinner != null)
        {
            _pendingContact = null;
        }
    }

    private void UpdatePhaseAfterAction()
    {
        if (Snapshot.RoundWinner != null)
        {
            ChangePhase(PlayPhase.Debrief, "Debrief phase.");
            return;
        }

        if (_pendingContact != null && GetLegalContactActions().Any())
        {
            ChangePhase(PlayPhase.ContactDecision, "Contact decision phase.");
            return;
        }

        Phase = PlayPhase.Planning;
        if (!GetLegalActions().Any())
        {
            _runtime.EndRound("CT", "CT side holds because the execute ran out of playable calls.");
            ChangePhase(PlayPhase.Debrief, "Debrief phase.");
            return;
        }

        ChangePhase(PlayPhase.Planning, "Plan Beat.");
    }

    private IEnumerable<TacticalOrder> GetLegalContactActions()
    {
        var previousPhase = Phase;
        Phase = PlayPhase.ContactDecision;
        var actions = GetLegalActions().Select(action => action.Order).ToArray();
        Phase = previousPhase;
        return actions;
    }

    private void ChangePhase(PlayPhase phase, string message)
    {
        Phase = phase;
        _runtime.AddEvent(TacticalEventKind.PhaseChanged, "", phase.ToString(), "", message);
    }

    private static string ActionKey(TacticalOrder order)
    {
        return $"{order.Unit}|{Normalize(order.Action)}|{order.Target}";
    }

    private static bool SameOrder(TacticalOrder left, TacticalOrder right)
    {
        return left.Unit.Equals(right.Unit, StringComparison.OrdinalIgnoreCase)
            && left.Action.Equals(right.Action, StringComparison.OrdinalIgnoreCase)
            && left.Target.Equals(right.Target, StringComparison.OrdinalIgnoreCase);
    }

    private static string Normalize(string value)
    {
        return value.Trim().ToLowerInvariant();
    }

    private static bool ClearsPendingContact(TacticalOrder order)
    {
        var action = Normalize(order.Action);
        return action is "trade" or "shoot" or "fall_back" or "continue" or "plant";
    }

    private static string DisplayUnit(string id)
    {
        return id switch
        {
            "t_entry" => "Entry",
            "t_support" => "Support",
            "t_igl" => "IGL",
            "ct_coffins" => "Coffins Hold",
            "ct_oranges" => "Site Anchor",
            "ct_rotator" => "Rotator",
            _ => id.Replace('_', ' ')
        };
    }

    private static string DisplayNode(string? id)
    {
        return id switch
        {
            "lower_banana" => "Lower Banana",
            "logs" => "Logs",
            "car" => "Car",
            "sandbags" => "Sandbags",
            "banana_entry" => "Banana Entry",
            "b_site" => "B Site",
            "coffins" => "Coffins",
            "oranges" => "Oranges",
            "ct" => "CT",
            "ruins" => "Ruins",
            "ct_smoke" => "CT Smoke",
            null => "unknown",
            _ => id.Replace('_', ' ')
        };
    }

    private sealed class PendingContact
    {
        public PendingContact(string actor, string target)
        {
            Actor = actor;
            Target = target;
        }

        public string Actor { get; }

        public string Target { get; }
    }
}

public enum PlayPhase
{
    Planning,
    Executing,
    ContactDecision,
    Debrief
}

public sealed class PlayableAction
{
    public PlayableAction(TacticalOrder order)
    {
        Order = new TacticalOrder
        {
            Unit = order.Unit,
            Action = order.Action,
            Target = order.Target,
            Label = order.Label
        };
    }

    public TacticalOrder Order { get; }

    public string Label => string.IsNullOrWhiteSpace(Order.Label) ? Order.Action : Order.Label;

    public string Summary => $"{Order.Unit}: {Label} -> {Order.Target}";
}

public sealed class PlayTurnResult
{
    public PlayTurnResult(PlayPhase phase, IReadOnlyList<TacticalEvent> events, Debrief? debrief)
    {
        Phase = phase;
        Events = events;
        Debrief = debrief;
    }

    public PlayPhase Phase { get; }

    public IReadOnlyList<TacticalEvent> Events { get; }

    public Debrief? Debrief { get; }
}

public sealed class Debrief
{
    public Debrief(bool won, IReadOnlyList<string> lines)
    {
        Won = won;
        Lines = lines;
    }

    public bool Won { get; }

    public IReadOnlyList<string> Lines { get; }
}
