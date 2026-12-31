using ToruVox.Base.Blocks;
using ToruVox.Core.API;
using ToruVox.Core.Blocks;
using ToruVox.Core.Math;
using ToruVox.Tests.Harness;
using Xunit;

namespace ToruVox.Tests
{
    public class BlockPhysicsTests
    {
        [Theory]
        [InlineData(BaseBlocks.Sand)]
        [InlineData(BaseBlocks.Gravel)]
        [InlineData(BaseBlocks.Silt)]
        public void CollapsibleBlocks_FallDown_WhenSupportIsBroken(string blockId)
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            uint blockRuntimeId = sim.GetRuntimeId(blockId);

            // Ставим опору на Y=28 и сыпучий блок на Y=29
            sim.SetBlock(8, 28, 8, BaseBlocks.Stone);
            sim.SetBlock(8, 29, 8, blockId);
            sim.StepTicks(1);

            // Ломаем опору под блоком
            sim.Session.SendCommand(new BreakBlockCommand(new WorldBlockPos(8, 28, 8)));
            sim.StepTicks(6);

            Assert.Equal(CoreBlocks.AirRuntimeId, sim.Session.World.GetVoxel(new WorldBlockPos(8, 29, 8)));
            Assert.Equal(blockRuntimeId, sim.Session.World.GetVoxel(new WorldBlockPos(8, 28, 8)));
            Assert.Equal(15, sim.Session.World.GetSkyLight(new WorldBlockPos(8, 29, 8)));
        }

        [Fact]
        public void Sand_SlidesDiagonally_WhenStandingOnNarrowPillar()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            sim.TeleportPlayer(4.5, 28.0, 4.5); // Отодвигаем игрока от столба (8, *, 8)
            uint sandId = sim.GetRuntimeId(BaseBlocks.Sand);

            // Столб из камня на Y=28..29, вокруг воздух (surfaceY = 27)
            sim.SetBlock(8, 28, 8, BaseBlocks.Stone);
            sim.SetBlock(8, 29, 8, BaseBlocks.Stone);

            // Ставим песок на вершину столба (Y=30) через команду, чтобы сработал OnBlockChanged
            var topPos = new WorldBlockPos(8, 30, 8);
            sim.Session.SendCommand(new PlaceBlockCommand(topPos, sandId));
            sim.StepTicks(12);

            // Песок должен соскользнуть по диагонали вниз и оказаться на полу (Y=28) в одной из 4 соседних колонок
            Assert.Equal(CoreBlocks.AirRuntimeId, sim.Session.World.GetVoxel(topPos));

            bool landedOnGround =
                sim.Session.World.GetVoxel(new WorldBlockPos(9, 28, 8)) == sandId ||
                sim.Session.World.GetVoxel(new WorldBlockPos(7, 28, 8)) == sandId ||
                sim.Session.World.GetVoxel(new WorldBlockPos(8, 28, 9)) == sandId ||
                sim.Session.World.GetVoxel(new WorldBlockPos(8, 28, 7)) == sandId;

            Assert.True(landedOnGround, "Песок с HorizontalSlideRadius=1 должен осыпаться со столба на уровень Y=28");
        }

        [Fact]
        public void Gravel_DoesNotSlideDiagonally_BecauseSlideRadiusIsZero()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            uint gravelId = sim.GetRuntimeId(BaseBlocks.Gravel);

            // Столб из камня на Y=28..29, вокруг воздух
            sim.SetBlock(8, 28, 8, BaseBlocks.Stone);
            sim.SetBlock(8, 29, 8, BaseBlocks.Stone);

            var topPos = new WorldBlockPos(8, 30, 8);
            sim.Session.SendCommand(new PlaceBlockCommand(topPos, gravelId));
            sim.StepTicks(8);

            // Гравий (HorizontalSlideRadius = 0) должен остаться на вершине столба
            Assert.Equal(gravelId, sim.Session.World.GetVoxel(topPos));
        }

        [Theory]
        [InlineData(BaseBlocks.Torch)]
        [InlineData(BaseBlocks.Sapling)]
        public void SupportedDecor_Breaks_WhenBlockBelowIsRemoved(string decorId)
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            uint decorRuntimeId = sim.GetRuntimeId(decorId);

            // Ставим опорный камень на Y=28 и факел/саженец на Y=29
            var supportPos = new WorldBlockPos(8, 28, 8);
            var decorPos = new WorldBlockPos(8, 29, 8);
            sim.SetBlock(8, 28, 8, BaseBlocks.Stone);
            sim.Session.SendCommand(new PlaceBlockCommand(decorPos, decorRuntimeId));
            sim.StepTicks(3);

            Assert.Equal(decorRuntimeId, sim.Session.World.GetVoxel(decorPos));

            // Ломаем опорный блок снизу
            sim.Session.SendCommand(new BreakBlockCommand(supportPos));
            sim.StepTicks(5);

            Assert.Equal(CoreBlocks.AirRuntimeId, sim.Session.World.GetVoxel(decorPos));
            Assert.Equal(0, sim.Session.World.GetBlockLight(decorPos));
        }

        [Fact]
        public void Leaves_DecayWhenLogIsBroken_AndSurviveWhenConnected()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            uint logId = sim.GetRuntimeId(BaseBlocks.Log);
            uint leavesId = sim.GetRuntimeId(BaseBlocks.Leaves);

            var logPos = new WorldBlockPos(8, 29, 8);
            var nearLeafPos = new WorldBlockPos(9, 29, 8); // Расстояние 1 от бревна

            sim.SetBlock(8, 28, 8, BaseBlocks.Stone);
            sim.Session.SendCommand(new PlaceBlockCommand(logPos, logId));
            sim.Session.SendCommand(new PlaceBlockCommand(nearLeafPos, leavesId));
            sim.StepTicks(5);

            // Пока бревно на месте, листва сохраняется
            Assert.Equal(leavesId, sim.Session.World.GetVoxel(nearLeafPos));

            // Ломаем бревно — листва должна увянуть и исчезнуть
            sim.Session.SendCommand(new BreakBlockCommand(logPos));
            sim.StepTicks(5);

            Assert.Equal(CoreBlocks.AirRuntimeId, sim.Session.World.GetVoxel(nearLeafPos));
        }

        [Fact]
        public void Leaves_BetweenTwoTrees_SurviveWithinMaxRadius_WhenOneLogIsBroken()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            uint logId = sim.GetRuntimeId(BaseBlocks.Log);
            uint leavesId = sim.GetRuntimeId(BaseBlocks.Leaves);

            // Два ствола: первый на X=8, второй на X=13 (между ними 4 блока листвы на X=9, 10, 11, 12)
            var log1Pos = new WorldBlockPos(8, 29, 8);
            var log2Pos = new WorldBlockPos(13, 29, 8);

            sim.SetBlock(8, 28, 8, BaseBlocks.Stone);
            sim.SetBlock(13, 28, 8, BaseBlocks.Stone);
            sim.Session.SendCommand(new PlaceBlockCommand(log1Pos, logId));
            sim.Session.SendCommand(new PlaceBlockCommand(log2Pos, logId));

            for (int x = 9; x <= 12; x++)
            {
                sim.Session.SendCommand(new PlaceBlockCommand(new WorldBlockPos(x, 29, 8), leavesId));
            }
            sim.StepTicks(5);

            // Ломаем первый ствол на X=8 — вся цепочка листвы X=9..12 находится на расстоянии 1..4 от второго ствола (X=13) и должна выжить
            sim.Session.SendCommand(new BreakBlockCommand(log1Pos));
            sim.StepTicks(10);

            for (int x = 9; x <= 12; x++)
            {
                Assert.Equal(leavesId, sim.Session.World.GetVoxel(new WorldBlockPos(x, 29, 8)));
            }
        }
    }
}
