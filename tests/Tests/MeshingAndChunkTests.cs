using ToruVox.Base.Blocks;
using ToruVox.Core.Blocks;
using ToruVox.Core.Math;
using ToruVox.Core.World;
using ToruVox.Tests.Harness;
using Xunit;

namespace ToruVox.Tests
{
    public class MeshingAndChunkTests
    {
        [Fact]
        public void CreateSnapshot_CopiesBorderVoxelsFromNeighborChunks()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            uint stoneId = sim.GetRuntimeId(BaseBlocks.Stone);
            uint planksId = sim.GetRuntimeId(BaseBlocks.Planks);

            // Ставим блоки на краях соседних чанков вокруг центрального чанка (0, 1, 0) [Y = 16..31]
            // 1. Внутренний угол (0, 16, 0) -> в снапшоте (18x18x18) должен оказаться в (1, 1, 1)
            sim.SetBlock(0, 16, 0, BaseBlocks.Stone);

            // 2. Граница соседа по +X (16, 20, 5) -> в снапшоте (0, 1, 0) это px = 17, py = 5, pz = 6
            sim.SetBlock(16, 20, 5, BaseBlocks.Planks);

            // 3. Граница соседа по -X (-1, 20, 5) -> в снапшоте (0, 1, 0) это px = 0, py = 5, pz = 6
            sim.SetBlock(-1, 20, 5, BaseBlocks.Planks);

            // 4. Граница соседа по +Y (5, 32, 5) -> в снапшоте (0, 1, 0) это px = 6, py = 17, pz = 6
            sim.SetBlock(5, 32, 5, BaseBlocks.Stone);

            using var snapshot = sim.Session.World.CreateSnapshot(new ChunkCoord3D(0, 1, 0));

            Assert.Equal(stoneId, Chunk3D.ExtractRuntimeId(snapshot.GetVoxel(1, 1, 1)));
            Assert.Equal(planksId, Chunk3D.ExtractRuntimeId(snapshot.GetVoxel(17, 5, 6)));
            Assert.Equal(planksId, Chunk3D.ExtractRuntimeId(snapshot.GetVoxel(0, 5, 6)));
            Assert.Equal(stoneId, Chunk3D.ExtractRuntimeId(snapshot.GetVoxel(6, 17, 6)));
        }

        [Fact]
        public void CreateSnapshot_UnloadedNeighborChunk_DefaultsToAirAndFullSkyLight()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);

            // Берём высокий чанк (0, 5, 0) [Y = 80..95], у которого сосед сверху (0, 6, 0) не загружен
            var highCoord = new ChunkCoord3D(0, 5, 0);
            sim.SetBlock(8, 85, 8, BaseBlocks.Stone);
            sim.Session.World.RemoveChunk(new ChunkCoord3D(0, 6, 0));

            using var snapshot = sim.Session.World.CreateSnapshot(highCoord);

            // Верхний граничный слой снапшота (py = 17) из незагруженного чанка должен быть воздухом со SkyLight=15 (0xF0)
            Assert.Equal(CoreBlocks.AirRuntimeId, snapshot.GetVoxel(8, 17, 8));
            Assert.Equal(0xF0, snapshot.GetRawLight(8, 17, 8));
        }

        [Fact]
        public void WorldBlockPos_NegativeCoordinates_MapsChunkAndLocalCoordsAccurately()
        {
            // Проверяем переход через 0 в отрицательные координаты (-1 и -16)
            var negOne = new WorldBlockPos(-1, -1, -1);
            Assert.Equal(new ChunkCoord3D(-1, -1, -1), negOne.ChunkCoord);
            Assert.Equal(15, negOne.LocalX);
            Assert.Equal(15, negOne.LocalY);
            Assert.Equal(15, negOne.LocalZ);

            var negSixteen = new WorldBlockPos(-16, -16, -16);
            Assert.Equal(new ChunkCoord3D(-1, -1, -1), negSixteen.ChunkCoord);
            Assert.Equal(0, negSixteen.LocalX);
            Assert.Equal(0, negSixteen.LocalY);
            Assert.Equal(0, negSixteen.LocalZ);
        }

        [Fact]
        public void AreAllNeighborsLoaded_ReturnsTrueOnlyWhenAll26NeighborsExist()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            var center = new ChunkCoord3D(0, 1, 0);

            // В начале симуляции вокруг игрока (0, 1, 0) все 26 соседних чанков должны быть прогружены
            Assert.True(sim.Session.World.AreAllNeighborsLoaded(center));

            // Удаляем один угловой соседний чанк (1, 2, 1)
            sim.Session.World.RemoveChunk(new ChunkCoord3D(1, 2, 1));
            Assert.False(sim.Session.World.AreAllNeighborsLoaded(center));
        }
    }
}
