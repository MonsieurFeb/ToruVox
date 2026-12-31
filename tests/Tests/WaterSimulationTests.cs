using ToruVox.Base.Blocks;
using ToruVox.Core.API;
using ToruVox.Core.Blocks;
using ToruVox.Core.Math;
using ToruVox.Core.World;
using ToruVox.Tests.Harness;
using Xunit;

namespace ToruVox.Tests
{
    public class WaterSimulationTests
    {
        [Fact]
        public void WaterSource_SpreadsHorizontally_WithDecreasingLevels()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            uint waterSourceId = sim.GetRuntimeId(BaseBlocks.WaterSource);
            uint waterFlowingId = sim.GetRuntimeId(BaseBlocks.WaterFlowing);

            // Ставим источник воды на Y=28 (над плоским каменным полом Y=27)
            var sourcePos = new WorldBlockPos(8, 28, 8);
            sim.Session.SendCommand(new PlaceBlockCommand(sourcePos, waterSourceId));

            // Ждём 30 тиков, чтобы вода успела растечься во все стороны
            sim.StepTicks(30);

            // Источник должен остаться на месте
            Assert.Equal(waterSourceId, Chunk3D.ExtractRuntimeId(sim.Session.World.GetVoxel(sourcePos)));

            // Соседние клетки по X должны заполниться текущей водой с убывающим уровнем (4 -> 3 -> 2 -> 1)
            for (int dist = 1; dist <= 4; dist++)
            {
                uint voxel = sim.Session.World.GetVoxel(new WorldBlockPos(8 + dist, 28, 8));
                uint id = Chunk3D.ExtractRuntimeId(voxel);
                int level = (int)((voxel >> 20) & 0x7);

                Assert.Equal(waterFlowingId, id);
                Assert.Equal(5 - dist, level);
            }

            // На расстоянии 5 блоков вода должна закончиться
            uint farVoxel = sim.Session.World.GetVoxel(new WorldBlockPos(8 + 5, 28, 8));
            Assert.Equal(CoreBlocks.AirRuntimeId, Chunk3D.ExtractRuntimeId(farVoxel));
        }

        [Fact]
        public void Water_FlowsDownwards_AndSpreadsOnLowerFloor()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            uint waterSourceId = sim.GetRuntimeId(BaseBlocks.WaterSource);
            uint waterFlowingId = sim.GetRuntimeId(BaseBlocks.WaterFlowing);

            // Возводим колонну с площадкой наверху (Y=30), на которую ставим источник
            sim.SetBlock(8, 28, 8, BaseBlocks.Stone);
            sim.SetBlock(8, 29, 8, BaseBlocks.Stone);
            sim.SetBlock(8, 30, 8, BaseBlocks.Stone);

            var sourcePos = new WorldBlockPos(8, 31, 8);
            sim.Session.SendCommand(new PlaceBlockCommand(sourcePos, waterSourceId));
            sim.StepTicks(40);

            // Вода должна стечь по бокам столба вниз на уровень пола (Y=28)
            uint bottomSideVoxel = sim.Session.World.GetVoxel(new WorldBlockPos(9, 28, 8));
            Assert.Equal(waterFlowingId, Chunk3D.ExtractRuntimeId(bottomSideVoxel));
        }

        [Fact]
        public void Water_DriesUpCompletely_WhenSourceIsRemoved()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            uint waterSourceId = sim.GetRuntimeId(BaseBlocks.WaterSource);

            var sourcePos = new WorldBlockPos(8, 28, 8);
            sim.Session.SendCommand(new PlaceBlockCommand(sourcePos, waterSourceId));
            sim.StepTicks(25);

            // Убеждаемся, что вода разлилась
            Assert.NotEqual(CoreBlocks.AirRuntimeId, sim.Session.World.GetVoxel(new WorldBlockPos(9, 28, 8)));

            // Убираем источник воды
            sim.Session.SendCommand(new BreakBlockCommand(sourcePos));
            sim.StepTicks(40);

            // Вся разлитая вода вокруг должна высохнуть
            for (int dx = -4; dx <= 4; dx++)
            {
                for (int dz = -4; dz <= 4; dz++)
                {
                    uint voxel = sim.Session.World.GetVoxel(new WorldBlockPos(8 + dx, 28, 8 + dz));
                    Assert.Equal(CoreBlocks.AirRuntimeId, Chunk3D.ExtractRuntimeId(voxel));
                }
            }
        }

        [Fact(Skip = "TODO: WaterSimulationSystem пока не смывает Cutout-блоки")]
        public void Water_WashesAwayTorch_WhenFlowingIntoIt()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            uint waterSourceId = sim.GetRuntimeId(BaseBlocks.WaterSource);
            uint waterFlowingId = sim.GetRuntimeId(BaseBlocks.WaterFlowing);
            uint torchId = sim.GetRuntimeId(BaseBlocks.Torch);

            // Ставим факел в двух блоках от будущего источника воды
            var torchPos = new WorldBlockPos(10, 28, 8);
            sim.Session.SendCommand(new PlaceBlockCommand(torchPos, torchId));
            sim.StepTicks(2);
            Assert.Equal(torchId, Chunk3D.ExtractRuntimeId(sim.Session.World.GetVoxel(torchPos)));

            // Разливаем воду рядом
            var sourcePos = new WorldBlockPos(8, 28, 8);
            sim.Session.SendCommand(new PlaceBlockCommand(sourcePos, waterSourceId));
            sim.StepTicks(20);

            // Вода должна смыть факел и занять его место
            Assert.Equal(waterFlowingId, Chunk3D.ExtractRuntimeId(sim.Session.World.GetVoxel(torchPos)));
        }

        [Fact]
        public void PlayerInWater_RespectsMediumFillHeight_AndShoreJump()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);

            // Создаём бассейн 3x3 на Y=28 и широкий берег (Y=28) на Z=4..6
            for (int x = 7; x <= 9; x++)
            {
                for (int z = 7; z <= 9; z++)
                {
                    sim.SetBlock(x, 28, z, BaseBlocks.WaterSource);
                }
                for (int z = 4; z <= 6; z++)
                {
                    sim.SetBlock(x, 28, z, BaseBlocks.Stone);
                }
            }

            // 1. Ноги игрока на Y=28.50 (ниже поверхности источника 28.88) -> IsInLiquid == true
            sim.TeleportPlayer(8.5, 28.50, 8.5, yaw: 0f, pitch: 0f, isGrounded: false);
            sim.Session.SendCommand(new InputStateCommand(1, 0f, 0f, 0f, 0f, Jump: false, Sneak: false, DeltaTime: 0.05f));
            sim.StepTicks(1);
            Assert.True(sim.Session.LocalPlayer.IsInLiquid, "Игрок ниже высоты 0.88 блока источника воды должен считаться в жидкости");

            // 2. Ноги игрока на Y=28.92 (выше поверхности 28.88) -> IsInLiquid == false
            sim.TeleportPlayer(8.5, 28.92, 8.5, yaw: 0f, pitch: 0f, isGrounded: false);
            sim.Session.SendCommand(new InputStateCommand(2, 0f, 0f, 0f, 0f, Jump: false, Sneak: false, DeltaTime: 0.05f));
            sim.StepTicks(1);
            Assert.False(sim.Session.LocalPlayer.IsInLiquid, "Игрок выше поверхности воды (0.88) не должен считаться погружённым");

            // 3. Плывём на плаву у самой поверхности вплотную к берегу (Z = 7.35, упираемся в камень на Z = 6) и жмём прыжок -> выпрыгиваем на берег
            sim.TeleportPlayer(8.5, 28.82, 7.35, yaw: 0f, pitch: 0f, isGrounded: false);
            for (int i = 0; i < 15; i++)
            {
                sim.Session.SendCommand(new InputStateCommand(10 + i, MoveForward: 1f, MoveRight: 0f, Yaw: 0f, Pitch: 0f, Jump: true, Sneak: false, DeltaTime: 0.05f));
                sim.StepTicks(1);
            }

            Assert.True(sim.Session.LocalPlayer.Position.Y >= 29.0, $"Игрок должен выпрыгнуть из воды на берег Y>=29.0, текущая Y={sim.Session.LocalPlayer.Position.Y}");
        }
    }
}
