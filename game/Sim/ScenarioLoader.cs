using System.IO;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Tactica2.Sim;

public static class ScenarioLoader
{
    private static readonly IDeserializer Deserializer = new DeserializerBuilder()
        .WithNamingConvention(UnderscoredNamingConvention.Instance)
        .IgnoreUnmatchedProperties()
        .Build();

    public static ScenarioDefinition LoadFile(string path)
    {
        using var reader = File.OpenText(path);
        return Deserializer.Deserialize<ScenarioDefinition>(reader);
    }
}
