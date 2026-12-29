using ToruVox.Core.Registries;
using ToruVox.Core.Blocks;

namespace ToruVox.Core.Modding;

public sealed class GameContentContext
{
    public Registry<BlockDefinition> Blocks { get; }
    public TagRegistry Tags { get; }
    public List<object> Generators { get; }

    public GameContentContext(
        Registry<BlockDefinition> blocks,
        TagRegistry tags,
        List<object> generators)
    {
        Blocks = blocks;
        Tags = tags;
        Generators = generators;
    }
}