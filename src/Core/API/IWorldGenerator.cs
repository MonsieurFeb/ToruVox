using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ToruVox.Core.Math;
using ToruVox.Core.World;
using ToruVox.Core.Registries;
using ToruVox.Core.Blocks;

namespace ToruVox.Core.API
{
    // Contract for procedural column heightmap and cubic chunk generation
    public interface IWorldGenerator
    {
        string Id { get; }
        
        void GenerateColumnHeightMap(ChunkColumn column, int seed);
        
        void GenerateChunk(Chunk3D chunk, ChunkColumn column, Registry<BlockDefinition> blockRegistry, int seed);
    }
}