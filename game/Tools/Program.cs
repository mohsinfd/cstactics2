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
    Console.WriteLine("Break the B hold. Trade first contact. Plant the bomb.");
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
            Console.WriteLine($"{index + 1}. {actions[index].Summary}");
        }

        PlayableAction? chosen;
        if (autoRecommended)
        {
            chosen = session.GetRecommendedAction();
            Console.WriteLine($"r. Recommended -> {chosen?.Summary}");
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
    Console.WriteLine($"== {session.Phase} ==");
    Console.WriteLine($"Bomb: {(snapshot.BombPlanted ? $"planted at {snapshot.BombSite}" : "not planted")}");

    foreach (var unit in snapshot.Units.OrderBy(unit => unit.Team).ThenBy(unit => unit.Id))
    {
        var status = unit.Alive ? "up" : "down";
        Console.WriteLine($"{unit.Team,-2} {unit.Id,-10} @ {unit.Position,-14} AP {unit.ActionPoints} {status}");
    }

    Console.WriteLine();
}

static void PrintEvent(TacticalEvent item)
{
    if (item.Kind == TacticalEventKind.PhaseChanged)
    {
        Console.WriteLine($"== {item.Target} ==");
        return;
    }

    Console.WriteLine($"{item.Sequence:000} {item.Kind,-18} {item.Message}");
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
    var id = scenario.Scenario;
    if (id.StartsWith("banana_execute", StringComparison.OrdinalIgnoreCase))
    {
        return "BANANA EXECUTE";
    }

    return id.Replace('_', ' ').ToUpperInvariant();
}
