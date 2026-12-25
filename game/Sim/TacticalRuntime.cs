using System;
using System.Collections.Generic;
using System.Linq;

namespace Tactica2.Sim;

internal sealed class TacticalRuntime
{
    private readonly ScenarioDefinition _scenario;
    private readonly BoardRuntime _board;
    private readonly List<TacticalEvent> _events = new();
    private int _sequence;

    public TacticalRuntime(ScenarioDefinition scenario)
    {
        _scenario = scenario;
        _board = new BoardRuntime(scenario.Board);
        State = new GameState(scenario);
    }

    public GameState State { get; }

    public IReadOnlyList<TacticalEvent> Events => _events;

    public IReadOnlyList<TacticalEvent> ExecuteOrder(TacticalOrder order)
    {
        var start = _events.Count;
        ExecuteOrderInternal(order);
        return _events.Skip(start).ToArray();
    }

    public bool CanExecuteOrder(TacticalOrder order)
    {
        if (!State.Units.TryGetValue(order.Unit, out var actor) || !actor.Alive)
        {
            return false;
        }

        var action = order.Action.Trim().ToLowerInvariant();
        return action switch
        {
            "move" or "fall_back" => CanReach(actor, order.Target),
            "smoke" => !State.ActiveSmokes.Contains(order.Target),
            "flash" => actor.Loadout.Contains("flash", StringComparison.OrdinalIgnoreCase) && _board.HasNode(order.Target),
            "trade" or "shoot" => CanShoot(actor, order.Target),
            "plant" => CanPlant(actor, order.Target),
            "hold" => true,
            "continue" => true,
            _ => false
        };
    }

    public ReplayResult BuildResult()
    {
        var units = State.Units.Values
            .Select(unit => new UnitSnapshot
            {
                Id = unit.Id,
                Team = unit.Team,
                Position = unit.Position,
                Alive = unit.Alive
            })
            .OrderBy(unit => unit.Id, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return new ReplayResult(_events.ToArray(), units, State.BombPlanted, State.BombSite, State.RoundWinner);
    }

    public void AddEvent(TacticalEventKind kind, string actor, string target, string node, string message)
    {
        _events.Add(new TacticalEvent
        {
            Sequence = _sequence++,
            Kind = kind,
            Actor = actor,
            Target = target,
            Node = node,
            Message = message
        });
    }

    public void EndRound(string winner, string message)
    {
        if (!string.IsNullOrWhiteSpace(State.RoundWinner))
        {
            return;
        }

        State.RoundWinner = winner;
        AddEvent(TacticalEventKind.RoundEnded, "", winner, "", message);
    }

    private void ExecuteOrderInternal(TacticalOrder order)
    {
        if (!State.Units.TryGetValue(order.Unit, out var actor))
        {
            AddEvent(TacticalEventKind.OrderRejected, order.Unit, order.Target, "", $"Missing unit for {order.LabelOrAction()}.");
            return;
        }

        if (!actor.Alive)
        {
            AddEvent(TacticalEventKind.OrderRejected, actor.Id, order.Target, actor.Position, $"{actor.Id} is down and cannot {order.LabelOrAction()}.");
            return;
        }

        var action = order.Action.Trim().ToLowerInvariant();

        switch (action)
        {
            case "move":
            case "fall_back":
                Move(order, actor);
                break;
            case "smoke":
                State.ActiveSmokes.Add(order.Target);
                AddEvent(TacticalEventKind.SmokeBlooms, actor.Id, order.Target, actor.Position, $"{actor.Id} smokes {order.Target}.");
                break;
            case "flash":
                Flash(order, actor);
                break;
            case "trade":
            case "shoot":
                Shoot(order, actor);
                break;
            case "plant":
                Plant(order, actor);
                break;
            case "hold":
                AddEvent(TacticalEventKind.HoldSet, actor.Id, order.Target, actor.Position, $"{actor.Id} holds.");
                break;
            case "continue":
                AddEvent(TacticalEventKind.ContactContinued, actor.Id, order.Target, actor.Position, $"{actor.Id} continues the execute.");
                break;
            default:
                AddEvent(TacticalEventKind.OrderRejected, actor.Id, order.Target, actor.Position, $"Unknown action {order.Action}.");
                break;
        }
    }

    private void Move(TacticalOrder order, UnitState actor)
    {
        var path = _board.FindPath(actor.Position, order.Target);
        if (path.Count == 0 && !actor.Position.Equals(order.Target, StringComparison.OrdinalIgnoreCase))
        {
            AddEvent(TacticalEventKind.OrderRejected, actor.Id, order.Target, actor.Position, $"No path from {actor.Position} to {order.Target}.");
            return;
        }

        AddEvent(TacticalEventKind.TimingStarted, actor.Id, order.Target, actor.Position, $"{actor.Id} starts {order.LabelOrAction()}.");

        MoveAlongPath(actor, path);
    }

    private void Flash(TacticalOrder order, UnitState actor)
    {
        AddEvent(TacticalEventKind.FlashPops, actor.Id, order.Target, actor.Position, $"{actor.Id} flashes {order.Target}.");

        foreach (var enemy in State.Units.Values.Where(unit => unit.Alive && IsEnemy(actor, unit)))
        {
            if (!enemy.Position.Equals(order.Target, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            enemy.Suppressed = true;
            AddEvent(TacticalEventKind.UnitSuppressed, actor.Id, enemy.Id, enemy.Position, $"{enemy.Id} is flashed off {enemy.Position}.");
        }
    }

    private void Shoot(TacticalOrder order, UnitState actor)
    {
        if (!State.Units.TryGetValue(order.Target, out var target) || !target.Alive)
        {
            AddEvent(TacticalEventKind.OrderRejected, actor.Id, order.Target, actor.Position, $"Shot target {order.Target} is not available.");
            return;
        }

        if (!IsEnemy(actor, target))
        {
            AddEvent(TacticalEventKind.OrderRejected, actor.Id, order.Target, actor.Position, $"{actor.Id} cannot shoot a teammate.");
            return;
        }

        if (!_board.HasLineOfSight(actor.Position, target.Position, State.ActiveSmokes))
        {
            AddEvent(TacticalEventKind.OrderRejected, actor.Id, target.Id, actor.Position, $"{actor.Id} has no lane to {target.Id}.");
            return;
        }

        AddEvent(TacticalEventKind.TradeShotFired, actor.Id, target.Id, actor.Position, $"{actor.Id} fires on {target.Id}.");
        ResolveHit(actor, target, "trade");
    }

    private void Plant(TacticalOrder order, UnitState actor)
    {
        if (!CanPlant(actor, order.Target))
        {
            AddEvent(TacticalEventKind.OrderRejected, actor.Id, order.Target, actor.Position, $"{actor.Id} cannot plant at {order.Target}.");
            return;
        }

        if (!actor.Position.Equals(order.Target, StringComparison.OrdinalIgnoreCase))
        {
            var path = _board.FindPath(actor.Position, order.Target);
            AddEvent(TacticalEventKind.TimingStarted, actor.Id, order.Target, actor.Position, $"{actor.Id} starts {order.LabelOrAction()}.");
            MoveAlongPath(actor, path);
        }

        if (!actor.Alive || !actor.Position.Equals(order.Target, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        State.BombPlanted = true;
        State.BombSite = order.Target;
        AddEvent(TacticalEventKind.BombPlanted, actor.Id, order.Target, actor.Position, $"{actor.Id} plants at {order.Target}.");

        if (_scenario.Objective.Side.Equals("T", StringComparison.OrdinalIgnoreCase)
            && _scenario.Objective.Win.Contains("plant_bomb", StringComparer.OrdinalIgnoreCase))
        {
            State.RoundWinner = "T";
            AddEvent(TacticalEventKind.RoundEnded, actor.Id, "T", actor.Position, "T side succeeds by planting the bomb.");
        }
    }

    private void TriggerContacts(UnitState actor)
    {
        foreach (var defender in State.Units.Values.Where(unit => unit.Alive && IsEnemy(actor, unit)))
        {
            if (!_board.HasLineOfSight(defender.Position, actor.Position, State.ActiveSmokes))
            {
                continue;
            }

            AddEvent(TacticalEventKind.ContactTriggered, actor.Id, defender.Id, actor.Position, $"{actor.Id} crosses {defender.Id}'s lane.");

            if (defender.Suppressed || defender.ReactionSpent)
            {
                continue;
            }

            defender.ReactionSpent = true;
            AddEvent(TacticalEventKind.ReactionShotFired, defender.Id, actor.Id, defender.Position, $"{defender.Id} reacts on {actor.Id}.");
            ResolveHit(defender, actor, "reaction");

            if (!actor.Alive)
            {
                var trader = FindTradeCandidate(actor, defender);
                if (trader != null)
                {
                    AddEvent(TacticalEventKind.TradeAvailable, trader.Id, defender.Id, trader.Position, $"{trader.Id} can trade {defender.Id}.");
                }

                break;
            }
        }
    }

    private bool CanReach(UnitState actor, string target)
    {
        if (actor.Position.Equals(target, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var path = _board.FindPath(actor.Position, target);
        return path.Count > 0;
    }

    private bool CanShoot(UnitState actor, string targetId)
    {
        if (!State.Units.TryGetValue(targetId, out var target) || !target.Alive || !IsEnemy(actor, target))
        {
            return false;
        }

        return _board.HasLineOfSight(actor.Position, target.Position, State.ActiveSmokes);
    }

    private bool CanPlant(UnitState actor, string target)
    {
        var alreadyOnSite = actor.Position.Equals(target, StringComparison.OrdinalIgnoreCase);
        var canReachSite = _board.FindPath(actor.Position, target).Count > 0;

        return _board.IsPlantSite(target)
            && actor.Id.Equals(State.BombCarrierId, StringComparison.OrdinalIgnoreCase)
            && !State.BombPlanted
            && (alreadyOnSite || canReachSite);
    }

    private UnitState? FindTradeCandidate(UnitState downed, UnitState defender)
    {
        return State.Units.Values
            .Where(unit => unit.Alive && unit.Team.Equals(downed.Team, StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault(unit => _board.HasLineOfSight(unit.Position, defender.Position, State.ActiveSmokes));
    }

    private void ResolveHit(UnitState shooter, UnitState target, string shotType)
    {
        AddEvent(TacticalEventKind.ShotHit, shooter.Id, target.Id, shooter.Position, $"{shooter.Id}'s {shotType} shot hits {target.Id}.");
        target.Alive = false;
        AddEvent(TacticalEventKind.UnitDowned, target.Id, shooter.Id, target.Position, $"{target.Id} is down.");
        UpdateEliminationResult(shooter);
    }

    private void UpdateEliminationResult(UnitState lastShooter)
    {
        if (!string.IsNullOrWhiteSpace(State.RoundWinner))
        {
            return;
        }

        if (State.Units.Values.Where(unit => unit.Team.Equals("CT", StringComparison.OrdinalIgnoreCase)).All(unit => !unit.Alive))
        {
            State.RoundWinner = "T";
            AddEvent(TacticalEventKind.RoundEnded, lastShooter.Id, "T", lastShooter.Position, "T side succeeds by eliminating the B hold.");
            return;
        }

        if (State.Units.Values.Where(unit => unit.Team.Equals("T", StringComparison.OrdinalIgnoreCase)).All(unit => !unit.Alive))
        {
            State.RoundWinner = "CT";
            AddEvent(TacticalEventKind.RoundEnded, lastShooter.Id, "CT", lastShooter.Position, "CT side holds the site.");
        }
    }

    private void MoveAlongPath(UnitState actor, IReadOnlyList<string> path)
    {
        foreach (var step in path)
        {
            actor.Position = step;
            AddEvent(TacticalEventKind.CalloutReached, actor.Id, "", actor.Position, $"{actor.Id} reaches {actor.Position}.");
            TriggerContacts(actor);

            if (!actor.Alive)
            {
                break;
            }
        }
    }

    private static bool IsEnemy(UnitState actor, UnitState other)
    {
        return !actor.Team.Equals(other.Team, StringComparison.OrdinalIgnoreCase);
    }
}
