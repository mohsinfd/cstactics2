using Tactica2.Sim;

if (args.Length < 2 || (args[0] != "validate" && args[0] != "replay" && args[0] != "play"))
{
    PrintUsage();
    return 2;
}

var scenario = ScenarioLoader.LoadFile(args[1]);
var validation = ScenarioValidator.Validate(scenario);

if (!validation.IsValid)
{
    Console.Error.WriteLine($"Invalid scenario '{scenario.Scenario}':");
    foreach (var error in validation.Errors)
    {
        Console.Error.WriteLine($"- {error}");
    }

    return 1;
}

if (args[0] == "validate")
{
    Console.WriteLine($"OK: {scenario.Scenario}");
    return 0;
}

if (args[0] == "replay")
{
    PrintReplay(new TacticalEngine().RunRecommendedPlan(scenario));
    return 0;
}

RunPlayLoop(scenario, args.Contains("--recommended", StringComparer.OrdinalIgnoreCase));
return 0;

static void PrintUsage()
{
    Console.Error.WriteLine("Usage:");
    Console.Error.WriteLine("  dotnet run --project game/Tools -- validate <scenario.yaml>");
    Console.Error.WriteLine("  dotnet run --project game/Tools -- replay <scenario.yaml>");
    Console.Error.WriteLine("  dotnet run --project game/Tools -- play <scenario.yaml> [--recommended]");
}

static void PrintReplay(ReplayResult result)
{
    foreach (var item in result.Events)
    {
        PrintEvent(item);
    }

    Console.WriteLine();
    Console.WriteLine($"winner={result.RoundWinner ?? "none"} bomb_planted={result.BombPlanted} site={result.BombSite ?? "none"}");
}

static void RunPlayLoop(ScenarioDefinition scenario, bool autoRecommended)
{
    var session = new PlaySession(scenario);
    Console.WriteLine();
    Console.WriteLine(TitleFor(scenario));
    Console.WriteLine("Objective: break the B hold and plant.");
    Console.WriteLine("Known CT setup: Coffins / Oranges / Rotator.");
    Console.WriteLine();

    var guard = 0;
    while (session.Phase != PlayPhase.Debrief && guard++ < 30)
    {
        PrintState(session);
        var actions = session.GetLegalActions();
        if (actions.Count == 0)
        {
            Console.WriteLine("No legal actions remain.");
            break;
        }

        for (var index = 0; index < actions.Count; index++)
        {
            Console.WriteLine($"{index + 1}. {ActionSummary(actions[index])}");
        }

        PlayableAction? chosen;
        if (autoRecommended)
        {
            chosen = session.GetRecommendedAction();
            Console.WriteLine($"r. Recommended -> {ActionSummary(chosen)}");
        }
        else
        {
            chosen = ReadActionChoice(session, actions);
        }

        if (chosen == null)
        {
            Console.WriteLine("Play session ended.");
            return;
        }

        Console.WriteLine();
        Console.WriteLine($"> {chosen.Label}");
        var turn = session.ApplyAction(chosen);
        foreach (var item in turn.Events)
        {
            PrintEvent(item);
        }

        Console.WriteLine();
    }

    PrintDebrief(session.BuildDebrief());
}

static PlayableAction? ReadActionChoice(PlaySession session, IReadOnlyList<PlayableAction> actions)
{
    while (true)
    {
        Console.Write("Choose action number, r recommended, q quit: ");
        var input = Console.ReadLine();
        if (input == null)
        {
            return null;
        }

        input = input.Trim();
        if (input.Equals("q", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (input.Equals("r", StringComparison.OrdinalIgnoreCase))
        {
            return session.GetRecommendedAction();
        }

        if (int.TryParse(input, out var number) && number >= 1 && number <= actions.Count)
        {
            return actions[number - 1];
        }

        Console.WriteLine("Pick one of the listed actions.");
    }
}

static void PrintState(PlaySession session)
{
    var snapshot = session.Snapshot;
    Console.WriteLine($"== {PhaseLabel(session.Phase.ToString())} ==");
    Console.WriteLine($"Bomb: {(snapshot.BombPlanted ? $"planted at {snapshot.BombSite}" : "not planted")}");

    foreach (var unit in snapshot.Units.OrderBy(unit => unit.Team).ThenBy(unit => unit.Id))
    {
        var status = unit.Alive ? "up" : "down";
        Console.WriteLine($"{unit.Team,-2} {DisplayUnit(unit.Id),-14} @ {DisplayNode(unit.Position),-14} {status}");
    }

    Console.WriteLine();
}

static void PrintEvent(TacticalEvent item)
{
    if (item.Kind == TacticalEventKind.PhaseChanged)
    {
        Console.WriteLine($"== {PhaseLabel(item.Target)} ==");
        return;
    }

    Console.WriteLine($"{item.Sequence:000} {item.Kind,-18} {EventText(item)}");
}

static void PrintDebrief(Debrief debrief)
{
    Console.WriteLine("== Debrief ==");
    foreach (var line in debrief.Lines)
    {
        Console.WriteLine($"- {line}");
    }
}

static string TitleFor(ScenarioDefinition scenario)
{
    if (!string.IsNullOrWhiteSpace(scenario.Title))
    {
        return scenario.Title.ToUpperInvariant();
    }

    var id = scenario.Scenario;
    if (id.StartsWith("banana_execute", StringComparison.OrdinalIgnoreCase))
    {
        return "INFERNO: BANANA EXECUTE";
    }

    return id.Replace('_', ' ').ToUpperInvariant();
}

static string EventText(TacticalEvent item)
{
    return item.Kind switch
    {
        TacticalEventKind.SmokeBlooms => $"{DisplayUnit(item.Actor)} smokes {DisplayNode(item.Target)}.",
        TacticalEventKind.FlashPops => $"{DisplayUnit(item.Actor)} flashes {DisplayNode(item.Target)}.",
        TacticalEventKind.UnitSuppressed => $"{DisplayUnit(item.Target)} is flashed off {DisplayNode(item.Node)}.",
        TacticalEventKind.TimingStarted => $"{DisplayUnit(item.Actor)} starts {StartedOrderLabel(item)}.",
        TacticalEventKind.CalloutReached => $"{DisplayUnit(item.Actor)} reaches {DisplayNode(item.Node)}.",
        TacticalEventKind.ContactTriggered => $"{DisplayUnit(item.Actor)} crosses the lane held by {DisplayUnit(item.Target)}.",
        TacticalEventKind.ReactionShotFired => $"{DisplayUnit(item.Actor)} reacts on {DisplayUnit(item.Target)}.",
        TacticalEventKind.TradeShotFired => $"{DisplayUnit(item.Actor)} fires on {DisplayUnit(item.Target)}.",
        TacticalEventKind.ShotHit => $"{DisplayUnit(item.Actor)} hits {DisplayUnit(item.Target)}.",
        TacticalEventKind.UnitDowned => $"{DisplayUnit(item.Actor)} is down.",
        TacticalEventKind.TradeAvailable => $"{DisplayUnit(item.Actor)} can trade {DisplayUnit(item.Target)}.",
        TacticalEventKind.HoldSet => $"{DisplayUnit(item.Actor)} holds {DisplayNode(item.Node)}.",
        TacticalEventKind.ContactContinued => $"{DisplayUnit(item.Actor)} keeps the hit moving.",
        TacticalEventKind.BombPlanted => $"{DisplayUnit(item.Actor)} plants at {DisplayNode(item.Target)}.",
        TacticalEventKind.RoundEnded => item.Target.Equals("T", StringComparison.OrdinalIgnoreCase) ? "T side wins the round." : "CT side holds the site.",
        _ => item.Message
    };
}

static string ActionSummary(PlayableAction? action)
{
    if (action == null)
    {
        return "none";
    }

    return $"{DisplayUnit(action.Order.Unit)}: {action.Label} -> {DisplayNodeOrUnit(action.Order.Target)}";
}

static string PhaseLabel(string phase)
{
    return phase switch
    {
        "Planning" => "Plan Beat",
        "Executing" => "Resolve Beat",
        "ContactDecision" => "Contact Freeze",
        _ => phase
    };
}

static string DisplayUnit(string id)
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

static string DisplayNodeOrUnit(string id)
{
    return id switch
    {
        "t_entry" or "t_support" or "t_igl" or "ct_coffins" or "ct_oranges" or "ct_rotator" => DisplayUnit(id),
        _ => DisplayNode(id)
    };
}

static string DisplayNode(string id)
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
        "" => "",
        _ => id.Replace('_', ' ')
    };
}

static string StartedOrderLabel(TacticalEvent item)
{
    const string marker = " starts ";
    var start = item.Message.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
    if (start < 0)
    {
        return DisplayNode(item.Target);
    }

    var label = item.Message[(start + marker.Length)..].TrimEnd('.');
    return string.IsNullOrWhiteSpace(label) ? DisplayNode(item.Target) : label;
}
