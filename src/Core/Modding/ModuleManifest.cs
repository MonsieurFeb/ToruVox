using System.Text.Json.Serialization;

namespace ToruVox.Core.Modding;

// Deserialized module.json metadata and dependency declarations
public sealed class ModuleManifest
{
    public string Id { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string Assembly { get; set; } = string.Empty;
    public List<string> Dependencies { get; set; } = new();
    public List<string> OptionalDependencies { get; set; } = new();
    
    [JsonIgnore]
    public string DirectoryPath { get; set; } = string.Empty;
}