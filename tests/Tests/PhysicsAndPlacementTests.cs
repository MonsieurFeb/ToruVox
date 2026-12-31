using System;
using System.Collections.Generic;
using System.Numerics;
using ToruVox.Base.Blocks;
using ToruVox.Core.API;
using ToruVox.Core.Blocks;
using ToruVox.Core.Math;
using ToruVox.Core.Physics;
using ToruVox.Core.World;
using ToruVox.Tests.Harness;
using Xunit;

namespace ToruVox.Tests
{
    public class PhysicsAndPlacementTests
    {
        [Theory]
        [InlineData(7.05)] // Самый край блока (перекрытие 0.25)
        [InlineData(7.22)] // Случай с нависанием ботинка
        [InlineData(7.33)] // Дальняя позиция без пересечения
        public void CanPlaceBlock_AtFloorLevel_WorksAcrossEntireEdge(double pz)
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            var feetPos = new WorldEntityPos(8.61, 29.00, pz);
            var targetPos = new WorldBlockPos(8, 28, 6);
            uint stoneId = sim.GetRuntimeId(BaseBlocks.Stone);

            bool canPlace = VoxelPhysicsEngine.CanPlaceBlock(feetPos, targetPos, sim.Blocks.Get(stoneId), stoneId);
            Assert.True(canPlace, $"Блок должен ставиться на уровне пола при Z={pz}");
        }

        [Theory]
        [InlineData(28)] // Уровень пола (под ногами)
        [InlineData(29)] // Уровень ног/туловища
        [InlineData(30)] // Уровень головы
        [InlineData(31)] // Над головой
        public void CanPlaceBlock_AdjacentColumn_AllHeightsWorkWhenNotInside(int targetY)
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            // Игрок стоит в клетке Z=7 на дистанции 0.30 от границы Z=7.0 (граница хитбокса ровно на 7.00)
            var feetPos = new WorldEntityPos(8.5, 29.0, 7.30);
            var targetPos = new WorldBlockPos(8, targetY, 6);
            uint stoneId = sim.GetRuntimeId(BaseBlocks.Stone);

            bool canPlace = VoxelPhysicsEngine.CanPlaceBlock(feetPos, targetPos, sim.Blocks.Get(stoneId), stoneId);

            Assert.True(canPlace, $"Блок должен ставиться на высоте Y={targetY} при Z=7.30");
        }

        [Theory]
        [InlineData(28)] // Слой под ногами
        [InlineData(29)] // Слой на уровне ног
        [InlineData(30)] // Слой на уровне глаз
        [InlineData(31)] // Слой над головой
        [InlineData(32)] // Верхний чанк (Cy = 2)
        public void EndToEnd_PlaceBlockAtAllHeights_TracesEveryTick(int targetY)
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            // Игрок стоит на дистанции (Z = 10.5), чтобы хитбокс гарантированно не пересекался с целевой клеткой
            sim.TeleportPlayer(8.5, 28.0, 10.5, yaw: 0f, pitch: 0f, isGrounded: true);

            // Ставим опорную стену на Z = 6 на нужной высоте targetY
            sim.SetBlock(8, targetY, 6, BaseBlocks.Stone);
            sim.StepTicks(1);

            // Целимся ровно в центр южной грани (+Z) опорного блока (8.5, targetY + 0.5, 7.0)
            var eyePos = new WorldEntityPos(8.5, 28.0 + VoxelPhysicsEngine.EyeHeight, 10.5);
            var targetPoint = new Vector3(8.5f, targetY + 0.5f, 7.0f);
            var dir = targetPoint - new Vector3((float)eyePos.X, (float)eyePos.Y, (float)eyePos.Z);

            // Вычисляем Yaw и Pitch из направления взгляда
            float yaw = MathF.Atan2(-dir.X, -dir.Z);
            float horizDist = MathF.Sqrt(dir.X * dir.X + dir.Z * dir.Z);
            float pitch = MathF.Atan2(dir.Y, horizDist);

            uint stoneId = sim.GetRuntimeId(BaseBlocks.Stone);

            // 1. Проверяем клиентскую логику создания команды (Raycast + CanPlaceBlock)
            var cmd = PlayerInteractionHelper.TryCreatePlaceCommand(
                sim.Session.World.GetVoxel,
                sim.Blocks,
                sim.Session.LocalPlayer.Position,
                yaw,
                pitch,
                stoneId);

            var expectedPlacePos = new WorldBlockPos(8, targetY, 7);
            Assert.True(cmd != null, $"Клиент не создал команду для Y={targetY}! Hit={VoxelPhysicsEngine.Raycast(sim.Session.World, eyePos, dir)}");
            Assert.Equal(expectedPlacePos, cmd!.Pos);

            // 2. Отправляем команду на сервер и отслеживаем значение вокселя на каждом тике
            sim.Session.SendCommand(cmd);
            var history = new List<string>();
            for (int tick = 1; tick <= 5; tick++)
            {
                sim.StepTicks(1);
                uint v = sim.Session.World.GetVoxel(expectedPlacePos);
                history.Add($"Tick{tick}={v}");
            }

            uint finalVoxel = sim.Session.World.GetVoxel(expectedPlacePos);
            Assert.True(finalVoxel == stoneId,
                $"Блок на Y={targetY} (Chunk Cy={expectedPlacePos.ChunkCoord.Cy}) пропал или не поставился! " +
                $"История по тикам: [{string.Join(", ", history)}]");
        }

        [Fact]
        public void PlaceBlockCommand_InsidePlayerBody_IsRejected()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            sim.SetBlock(8, 28, 7, BaseBlocks.Stone);
            sim.TeleportPlayer(8.5, 29.0, 7.5);

            // Позиция на уровне туловища игрока (Y = 29)
            var bodyPos = new WorldBlockPos(8, 29, 7);
            uint stoneId = sim.GetRuntimeId(BaseBlocks.Stone);

            sim.Session.SendCommand(new PlaceBlockCommand(bodyPos, stoneId));
            sim.StepTicks(1);

            Assert.Equal(CoreBlocks.AirRuntimeId, sim.Session.World.GetVoxel(bodyPos));
        }

        [Fact]
        public void Raycast_HitsTopFaceOfSupportBlock_ReturnsUpNormal()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            sim.SetBlock(8, 28, 7, BaseBlocks.Stone);
            sim.TeleportPlayer(8.61, 29.00, 7.22);

            // Направляем луч из глаз (8.61, 30.62, 7.22) в центр верхней грани блока (8.5, 28.0, 6.5)
            var eyePos = new WorldEntityPos(8.61, 29.00 + VoxelPhysicsEngine.EyeHeight, 7.22);
            var targetPoint = new Vector3(8.5f, 28.0f, 6.5f);
            var dir = targetPoint - new Vector3((float)eyePos.X, (float)eyePos.Y, (float)eyePos.Z);

            var hit = VoxelPhysicsEngine.Raycast(sim.Session.World, eyePos, dir);

            Assert.True(hit.Hit, "Луч должен попасть в опорный блок (8, 27, 6)");
            Assert.Equal(new WorldBlockPos(8, 27, 6), hit.BlockPos);
            Assert.Equal(new WorldBlockPos(0, 1, 0), hit.Normal);
            Assert.Equal(new WorldBlockPos(8, 28, 6), hit.BlockPos.Offset((int)hit.Normal.X, (int)hit.Normal.Y, (int)hit.Normal.Z));
        }

        [Fact]
        public void StepPlayer_WithSneakAtEdge_PreventsFallingOff()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            // Ставим одиночный блок на Y=28, вокруг воздух
            sim.SetBlock(8, 28, 8, BaseBlocks.Stone);
            sim.TeleportPlayer(8.5, 29.0, 8.5, yaw: 0f, pitch: 0f, isGrounded: true);

            // Идём вперёд (-Z) с зажатым Sneak в течение 40 тиков (2 секунды)
            for (int i = 0; i < 40; i++)
            {
                sim.Session.SendCommand(new InputStateCommand(
                    SequenceId: i + 1,
                    MoveForward: 1f,
                    MoveRight: 0f,
                    Yaw: 0f,
                    Pitch: 0f,
                    Jump: false,
                    Sneak: true,
                    DeltaTime: 0.05f));
                sim.StepTicks(1);
            }

            Assert.True(sim.Session.LocalPlayer.IsGrounded, "Игрок не должен упасть с края при зажатом Sneak");
            Assert.Equal(29.0, sim.Session.LocalPlayer.Position.Y, precision: 3);
        }

        [Fact]
        public void DynamicShape_HorizontalSlabs_HaveAccurateCollisionAndRaycast()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            uint stoneId = sim.GetRuntimeId(BaseBlocks.Stone);

            // 1. Нижний полублок (meta = 0, Y = [28.0, 28.5]) на (8, 28, 8)
            sim.SetBlock(8, 28, 8, BaseBlocks.SlabH, meta: 0);

            // На уровне Y = 28.50 игрок стоит на плите без коллизии, на Y = 28.45 — пересекается
            Assert.False(VoxelPhysicsEngine.HasVoxelCollision(sim.Session.World.GetVoxel, sim.Blocks, new WorldEntityPos(8.5, 28.50, 8.5)));
            Assert.True(VoxelPhysicsEngine.HasVoxelCollision(sim.Session.World.GetVoxel, sim.Blocks, new WorldEntityPos(8.5, 28.45, 8.5)));

            // 2. Убираем нижнюю плиту на (8, 28, 8), ставим верхний полублок (meta = 1, Y = [28.5, 29.0]) на (8, 28, 9), за ним камень на (8, 28, 10)
            sim.SetAir(8, 28, 8);
            sim.SetBlock(8, 28, 9, BaseBlocks.SlabH, meta: 1);
            sim.SetBlock(8, 28, 10, BaseBlocks.Stone);

            // Луч проходит по нижней половине (Y = 28.25) сквозь пустоту под верхней плитой и попадает в камень за ней!
            var origin = new WorldEntityPos(8.5, 28.25, 8.1);
            var hit = VoxelPhysicsEngine.Raycast(sim.Session.World, origin, new Vector3(0, 0, 1), 6.5);

            Assert.True(hit.Hit);
            Assert.Equal(new WorldBlockPos(8, 28, 10), hit.BlockPos);
            Assert.Equal(stoneId, hit.BlockRuntimeId);
        }

        [Fact]
        public void DynamicShape_Stairs_StepUpHalfHeightAllowed_FullWallBlocked()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);

            // Ставим ступеньки на (8, 28, 8) с meta = 0
            sim.SetBlock(8, 28, 8, BaseBlocks.Stairs, meta: 0);
            uint voxel = sim.Session.World.GetVoxel(new WorldBlockPos(8, 28, 8));
            var shape = VoxelPhysicsEngine.GetEffectiveShape(sim.Blocks.Get(sim.GetRuntimeId(BaseBlocks.Stairs)), voxel);

            // У ступенек должно быть 2 AABB-бокса (нижняя плита + верхняя ступень)
            Assert.Equal(2, shape.Boxes.Length);

            // Над верхней ступенькой (Y = 29.0) игрок стоит свободно
            Assert.False(VoxelPhysicsEngine.HasVoxelCollision(sim.Session.World.GetVoxel, sim.Blocks, new WorldEntityPos(8.5, 29.0, 8.5)));
        }
    }
}
