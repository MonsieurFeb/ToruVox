using System;
using System.Collections.Generic;
using System.Numerics;
using ToruVox.Base;
using ToruVox.Base.Blocks;
using ToruVox.Core.API;
using ToruVox.Core.Blocks;
using ToruVox.Core.Entities;
using ToruVox.Core.Items;
using ToruVox.Core.Math;
using ToruVox.Core.Modding;
using ToruVox.Core.Physics;
using ToruVox.Core.Registries;
using ToruVox.Core.Session;
using ToruVox.Core.World;

namespace ToruVox.Tests.Harness
{
    public sealed class FlatTestGenerator : IWorldGenerator
    {
        public string Id => "test:flat";
        public long SurfaceY { get; init; } = 27;

        public void GenerateColumnHeightMap(ChunkColumn column, int seed)
        {
            for (int lx = 0; lx < 16; lx++)
                for (int lz = 0; lz < 16; lz++)
                    column.SetSurfaceHeight(lx, lz, SurfaceY);
        }

        public void GenerateChunk(Chunk3D chunk, ChunkColumn column, Registry<BlockDefinition> blockRegistry, int seed)
        {
            uint stoneId = blockRegistry.GetRuntimeId(BaseBlocks.Stone);
            long baseY = chunk.Coord.Cy * 16L;

            for (int lx = 0; lx < 16; lx++)
            for (int lz = 0; lz < 16; lz++)
            for (int ly = 0; ly < 16; ly++)
            {
                if (baseY + ly <= SurfaceY)
                    chunk.SetVoxel(lx, ly, lz, stoneId);
            }
        }
    }

    public sealed class SimulationTestHarness : IDisposable
    {
        public Registry<BlockDefinition> Blocks { get; } = new();
        public Registry<ItemDefinition> Items { get; } = new();
        public List<RecipeDefinition> Recipes { get; } = new();
        public TagRegistry Tags { get; } = new();
        public GameContentContext ContentContext { get; }
        public LocalGameSession Session { get; }
        public List<ISessionEvent> CapturedEvents { get; } = new();

        public SimulationTestHarness(long surfaceY = 27)
        {
            CoreBlocks.Register(Blocks);
            ContentContext = new GameContentContext(Blocks, Items, Recipes, Tags, new List<object>());

            var baseModule = new BaseModule();
            baseModule.RegisterContent(ContentContext);
            baseModule.PostInit(ContentContext);

            var generator = new FlatTestGenerator { SurfaceY = surfaceY };
            Session = new LocalGameSession(seed: 42, Blocks, Items, Recipes, Tags, generator);

            // Bind block & tick events between session and BaseModule systems
            Session.OnBlockChanged += (w, pos, oldV, newV) => ContentContext.NotifyBlockChanged(w, pos, oldV, newV);
            Session.OnScheduledBlockTick += (w, pos) => ContentContext.NotifyScheduledTick(w, pos);
            ContentContext.OnBlockChanged += (_, pos, oldV, newV) => Session.NotifyExternalBlockChanged(pos, oldV, newV);
            ContentContext.ScheduleBlockTick = Session.ScheduleBlockTick;

            // Bind Stage 3 survival, mining, drop, pouch, and interaction hooks
            ContentContext.SpawnThrownItem = (stack, pos, vx, vy, vz, delay) =>
                Session.Entities.SpawnThrownItem(stack, pos, vx, vy, vz, delay);
            Session.Entities.OnMergeToPouch = ContentContext.MergeDroppedItemsToPouch;
            ContentContext.NotifyPlayerDied = Session.NotifyPlayerDied;
            ContentContext.NotifyPlayerStateChanged = Session.NotifyPlayerStateChanged;
            ContentContext.NotifyPlayerInventoryChanged = () =>
                Session.InventoryHandler.NotifyInventoryUpdated(Session.LocalPlayer);

            Session.OnPlayerBreakBlock += (w, p, pos, oldV) => ContentContext.NotifyPlayerBreakBlock(w, p, pos, oldV);
            Session.OnBlockInteract += (w, p, pos, normal) => ContentContext.NotifyPlayerInteractBlock(w, p, pos, normal);
            Session.OnPlayerTick += (w, p, dt) => ContentContext.NotifyPlayerTick(w, p, dt);

            // Default to Creative abilities so legacy block placement/water tests work out of the box
            Session.LocalPlayer.Abilities = PlayerAbilities.Creative();
            Session.LocalPlayer.Position = new WorldEntityPos(0.5, surfaceY + 1, 0.5);
        }

        public uint GetRuntimeId(string blockId) => Blocks.GetRuntimeId(blockId);

        public void SetBlock(int x, int y, int z, string blockId, uint meta = 0)
        {
            var pos = new WorldBlockPos(x, y, z);
            EnsureChunkAndFaceNeighborsLoaded(pos.ChunkCoord);
            uint voxel = GetRuntimeId(blockId) | ((meta & 0xFFF) << 20);
            Session.World.SetVoxel(pos, voxel);
        }

        public void SetAir(int x, int y, int z)
        {
            var pos = new WorldBlockPos(x, y, z);
            EnsureChunkAndFaceNeighborsLoaded(pos.ChunkCoord);
            Session.World.SetVoxel(pos, CoreBlocks.AirRuntimeId);
        }

        public void TeleportPlayer(double x, double y, double z, float yaw = 0f, float pitch = 0f, bool isGrounded = true)
        {
            Session.LocalPlayer.Position = new WorldEntityPos(x, y, z);
            Session.LocalPlayer.Yaw = yaw;
            Session.LocalPlayer.Pitch = pitch;
            Session.LocalPlayer.IsGrounded = isGrounded;
            Session.LocalPlayer.VelX = 0;
            Session.LocalPlayer.VelY = 0;
            Session.LocalPlayer.VelZ = 0;
            StepTicks(1);
        }

        public void StepTicks(int count = 1)
        {
            for (int i = 0; i < count; i++)
            {
                Session.TickOnce();
                while (Session.TryDequeueEvent(out var ev) && ev != null)
                {
                    CapturedEvents.Add(ev);
                }
            }
        }

        public Vector3 GetLookDirection()
        {
            float yaw = Session.LocalPlayer.Yaw;
            float pitch = Session.LocalPlayer.Pitch;
            float cosPitch = MathF.Cos(pitch);
            return new Vector3(
                -MathF.Sin(yaw) * cosPitch,
                MathF.Sin(pitch),
                -MathF.Cos(yaw) * cosPitch
            );
        }

        public VoxelHit RaycastFromEyes(double maxDistance = 6.5, bool hitLiquids = false)
        {
            var p = Session.LocalPlayer.Position;
            var eyePos = new WorldEntityPos(p.X, p.Y + VoxelPhysicsEngine.EyeHeight, p.Z);
            return VoxelPhysicsEngine.Raycast(Session.World, eyePos, GetLookDirection(), maxDistance, hitLiquids);
        }

        private void EnsureChunkAndFaceNeighborsLoaded(ChunkCoord3D coord)
        {
            EnsureChunkLoaded(coord);
            foreach (var neighbor in coord.GetFaceNeighbors())
            {
                EnsureChunkLoaded(neighbor);
            }
        }

        private void EnsureChunkLoaded(ChunkCoord3D coord)
        {
            if (!Session.World.TryGetColumn(coord.Cx, coord.Cz, out _))
            {
                var col = new ChunkColumn(coord.Cx, coord.Cz);
                Session.World.AddColumn(col);
            }
            if (!Session.World.TryGetChunk(coord, out _))
            {
                Session.World.AddChunk(new Chunk3D(coord));
            }
        }

        public void Dispose() => Session.Dispose();
    }
}
