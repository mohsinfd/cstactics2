using Tactica2.Sim;

namespace Tactica2.Tests;

internal static class TestScenario
{
    public static ScenarioDefinition LoadBananaExecute()
    {
        var path = FindRepoFile(Path.Combine("game", "Scenarios", "banana_execute_3v3.yaml"));
        return ScenarioLoader.LoadFile(path);
    }

    private static string FindRepoFile(string relativePath)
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
}
