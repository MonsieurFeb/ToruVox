using ToruVox.Base.Blocks;
using ToruVox.Base.Generation;
using ToruVox.Base.Systems;
using ToruVox.Core.Modding;
using ToruVox.Core.API;

namespace ToruVox.Base;

// Entry point for the base content module
public sealed class BaseModule : IGameModule
{
    private WaterSimulationSystem? _waterSystem;
    private BlockPhysicsSystem? _blockPhysicsSystem;
    
    public string ModuleId => "base";
    
    public void RegisterContent(GameContentContext context)
    {
        BaseBlocks.Register(context.Blocks, context.Tags);
        
        context.Generators.Add(new BasicTerrainGenerator());
    }
    
    public void PostInit(GameContentContext context)
    {
        _waterSystem = new WaterSimulationSystem(context);
        _blockPhysicsSystem = new BlockPhysicsSystem(context);
    }
}