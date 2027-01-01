using ToruVox.Base.Blocks;
using ToruVox.Base.Generation;
using ToruVox.Base.Items;
using ToruVox.Base.Systems;
using ToruVox.Core.Modding;

namespace ToruVox.Base;

/// <summary>
/// Entry point for the base content module registering blocks, items, recipes, world generation, and survival systems.
/// </summary>
public sealed class BaseModule : IGameModule
{
    private WaterSimulationSystem? _waterSystem;
    private BlockPhysicsSystem? _blockPhysicsSystem;
    private MiningAndDropSystem? _miningAndDropSystem;
    private SurvivalSystem? _survivalSystem;

    public string ModuleId => "base";

    public void RegisterContent(GameContentContext context)
    {
        BaseBlocks.Register(context.Blocks, context.Tags);
        BaseStorageBlocks.Register(context.Blocks, context.Tags);
        BaseItems.Register(context.Items, context.Blocks, context.Tags);
        BaseRecipes.Register(context.Recipes);

        context.Generators.Add(new BasicTerrainGenerator());
    }

    public void PostInit(GameContentContext context)
    {
        _waterSystem = new WaterSimulationSystem(context);
        _blockPhysicsSystem = new BlockPhysicsSystem(context);
        _miningAndDropSystem = new MiningAndDropSystem(context);
        _survivalSystem = new SurvivalSystem(context);
    }
}
