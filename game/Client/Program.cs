using System.Collections.Concurrent;
using System.Text.Json.Serialization;
using Tactica2.Sim;

var builder = WebApplication.CreateBuilder(args);
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

var app = builder.Build();

var scenarioPath = FindRepoFile(Path.Combine("game", "Scenarios", "banana_execute_3v3.yaml"));
var scenario = ScenarioLoader.LoadFile(scenarioPath);
var sessions = new ConcurrentDictionary<string, PlaySession>();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/api/scenario", () => Results.Ok(new
{
    scenario.Scenario,
    scenario.Title,
    scenario.Map,
    scenario.Objective,
    scenario.Board,
    scenario.Units,
    scenario.Script.RecommendedPlan,
    scenario.Script.ActionDeck
}));

app.MapPost("/api/session", () =>
{
    var id = Guid.NewGuid().ToString("N");
    var session = new PlaySession(scenario);
    sessions[id] = session;
    return Results.Ok(BuildState(id, session, Array.Empty<TacticalEvent>()));
});

app.MapPost("/api/session/{id}/retry", (string id) =>
{
    var session = new PlaySession(scenario);
    sessions[id] = session;
    return Results.Ok(BuildState(id, session, Array.Empty<TacticalEvent>()));
});

app.MapGet("/api/session/{id}", (string id) =>
{
    if (!sessions.TryGetValue(id, out var session))
    {
        return Results.NotFound();
    }

    lock (session)
    {
        return Results.Ok(BuildState(id, session, Array.Empty<TacticalEvent>()));
    }
});

app.MapPost("/api/session/{id}/recommended", (string id) =>
{
    if (!sessions.TryGetValue(id, out var session))
    {
        return Results.NotFound();
    }

    lock (session)
    {
        var action = session.GetRecommendedAction();
        if (action == null)
        {
            return Results.BadRequest(new { error = "No recommended action is currently legal." });
        }

        var turn = session.ApplyAction(action);
        return Results.Ok(BuildState(id, session, turn.Events));
    }
});

app.MapPost("/api/session/{id}/action", (string id, ActionRequest request) =>
{
    if (!sessions.TryGetValue(id, out var session))
    {
        return Results.NotFound();
    }

    lock (session)
    {
        var action = session.GetLegalActions().FirstOrDefault(item => KeyFor(item).Equals(request.Key, StringComparison.OrdinalIgnoreCase));
        if (action == null)
        {
            return Results.BadRequest(new { error = "Action is not legal in the current phase." });
        }

        var turn = session.ApplyAction(action);
        return Results.Ok(BuildState(id, session, turn.Events));
    }
});

app.MapFallbackToFile("index.html");

app.Run();

static object BuildState(string id, PlaySession session, IReadOnlyList<TacticalEvent> recentEvents)
{
    var snapshot = session.Snapshot;
    return new
    {
        SessionId = id,
        Phase = session.Phase.ToString(),
        snapshot.BombPlanted,
        snapshot.BombSite,
        snapshot.RoundWinner,
        Units = snapshot.Units,
        Actions = session.GetLegalActions().Select(action => new
        {
            Key = KeyFor(action),
            action.Label,
            action.Summary,
            action.Order.Unit,
            action.Order.Action,
            action.Order.Target
        }),
        RecentEvents = recentEvents,
        Debrief = session.Phase == PlayPhase.Debrief ? session.BuildDebrief() : null
    };
}

static string KeyFor(PlayableAction action)
{
    return $"{action.Order.Unit}|{action.Order.Action}|{action.Order.Target}";
}

static string FindRepoFile(string relativePath)
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory != null)
    {
        var candidate = Path.Combine(directory.FullName, relativePath);
        if (File.Exists(candidate))
        {
            return candidate;
        }

        directory = directory.Parent;
    }

    throw new FileNotFoundException($"Could not find {relativePath} from {AppContext.BaseDirectory}.");
}

internal sealed record ActionRequest(string Key);
