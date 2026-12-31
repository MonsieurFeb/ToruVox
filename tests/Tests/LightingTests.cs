using ToruVox.Base.Blocks;
using ToruVox.Core.API;
using ToruVox.Core.Math;
using ToruVox.Tests.Harness;
using Xunit;

namespace ToruVox.Tests
{
    public class LightingTests
    {
        [Fact]
        public void Torch_EmitsBlockLight_WithLinearFalloff()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            uint torchId = sim.GetRuntimeId(BaseBlocks.Torch);

            // Ставим факел (LightEmission = 14) на пол Y=28
            var torchPos = new WorldBlockPos(8, 28, 8);
            sim.Session.SendCommand(new PlaceBlockCommand(torchPos, torchId));
            sim.StepTicks(2);

            // В самой клетке с факелом уровень блочного света равен 14
            Assert.Equal(14, sim.Session.World.GetBlockLight(torchPos));

            // На расстоянии dist по оси +X свет должен убывать на 1 за каждый блок (14 - dist)
            for (int dist = 1; dist <= 13; dist++)
            {
                byte light = sim.Session.World.GetBlockLight(new WorldBlockPos(8 + dist, 28, 8));
                Assert.Equal(14 - dist, light);
            }

            // На расстоянии 14 блоков свет должен полностью затухнуть до 0
            Assert.Equal(0, sim.Session.World.GetBlockLight(new WorldBlockPos(8 + 14, 28, 8)));
        }

        [Fact]
        public void Torch_Removed_ClearsBlockLightWithoutGhostGlow()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            uint torchId = sim.GetRuntimeId(BaseBlocks.Torch);

            var torchPos = new WorldBlockPos(8, 28, 8);
            sim.Session.SendCommand(new PlaceBlockCommand(torchPos, torchId));
            sim.StepTicks(2);

            Assert.Equal(14, sim.Session.World.GetBlockLight(torchPos));
            Assert.True(sim.Session.World.GetBlockLight(new WorldBlockPos(10, 28, 8)) > 0);

            // Ломаем факел — весь блочный свет вокруг должен обнулиться
            sim.Session.SendCommand(new BreakBlockCommand(torchPos));
            sim.StepTicks(2);

            for (int dx = -5; dx <= 5; dx++)
            {
                for (int dz = -5; dz <= 5; dz++)
                {
                    byte light = sim.Session.World.GetBlockLight(new WorldBlockPos(8 + dx, 28, 8 + dz));
                    Assert.Equal(0, light);
                }
            }
        }

        [Fact]
        public void OpaqueWall_BlocksTorchLight_ForcingItToGoAround()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            uint torchId = sim.GetRuntimeId(BaseBlocks.Torch);

            // Строим сплошную стену 3x3 на X=9 (Z = 7..9, Y = 28..30)
            for (int y = 28; y <= 30; y++)
            {
                for (int z = 7; z <= 9; z++)
                {
                    sim.SetBlock(9, y, z, BaseBlocks.Stone);
                }
            }

            // Ставим факел прямо перед стеной на (8, 28, 8)
            var torchPos = new WorldBlockPos(8, 28, 8);
            sim.Session.SendCommand(new PlaceBlockCommand(torchPos, torchId));
            sim.StepTicks(2);

            // Внутри непрозрачного камня свет должен быть 0
            Assert.Equal(0, sim.Session.World.GetBlockLight(new WorldBlockPos(9, 28, 8)));

            // Сразу за стеной (10, 28, 8) свет должен быть заметно меньше, чем без стены (12),
            // так как лучу приходится огибать препятствие сверху или сбоку
            byte behindWallLight = sim.Session.World.GetBlockLight(new WorldBlockPos(10, 28, 8));
            Assert.True(behindWallLight < 12, $"Свет за сплошной стеной должен ослабляться огибанием, получено: {behindWallLight}");
        }

        [Fact]
        public void Torch_NearChunkBoundary_PropagatesLightIntoNeighborChunk()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            uint torchId = sim.GetRuntimeId(BaseBlocks.Torch);

            // Ставим факел на границе чанка Cx=0 (X = 15)
            var edgePos = new WorldBlockPos(15, 28, 8);
            sim.Session.SendCommand(new PlaceBlockCommand(edgePos, torchId));
            sim.StepTicks(2);

            // Проверяем, что свет перешёл в соседний чанк Cx=1 (X = 16, X = 17)
            Assert.Equal(13, sim.Session.World.GetBlockLight(new WorldBlockPos(16, 28, 8)));
            Assert.Equal(12, sim.Session.World.GetBlockLight(new WorldBlockPos(17, 28, 8)));
        }

        [Fact]
        public void OpaqueRoof_CastsSkyLightShadowBelow()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            uint stoneId = sim.GetRuntimeId(BaseBlocks.Stone);

            // Под открытым небом уровень SkyLight должен быть максимальным (15)
            var underPos = new WorldBlockPos(8, 28, 8);
            Assert.Equal(15, sim.Session.World.GetSkyLight(underPos));

            // Ставим непрозрачный блок высоко над головой (Y = 35)
            var roofPos = new WorldBlockPos(8, 35, 8);
            sim.Session.SendCommand(new PlaceBlockCommand(roofPos, stoneId));
            sim.StepTicks(2);

            // Прямо под крышей SkyLight должен упасть ниже 15 (тень)
            byte shadowedSkyLight = sim.Session.World.GetSkyLight(underPos);
            Assert.True(shadowedSkyLight < 15, $"Непрозрачный блок сверху должен отбрасывать тень, получено SkyLight={shadowedSkyLight}");

            // Убираем крышу — солнечный свет должен полностью восстановиться до 15
            sim.Session.SendCommand(new BreakBlockCommand(roofPos));
            sim.StepTicks(2);

            Assert.Equal(15, sim.Session.World.GetSkyLight(underPos));
        }
    }
}
