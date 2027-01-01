using System.Linq;
using ToruVox.Base.Blocks;
using ToruVox.Base.Items;
using ToruVox.Base.Systems;
using ToruVox.Core.API;
using ToruVox.Core.Containers;
using ToruVox.Core.Entities;
using ToruVox.Core.Items;
using ToruVox.Core.Math;
using ToruVox.Core.World;
using ToruVox.Tests.Harness;
using Xunit;

namespace ToruVox.Tests
{
    public class MiningAndSurvivalTests
    {
        [Fact]
        public void BreakingLogInSurvival_SpawnsDroppedItem_AndPlayerPicksItUp()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            sim.Session.LocalPlayer.Abilities = PlayerAbilities.Survival();

            var logPos = new WorldBlockPos(10, 28, 8);
            sim.SetBlock(10, 28, 8, BaseBlocks.Log);

            // Position player adjacent to the log block so the drop magnet pulls it in
            sim.TeleportPlayer(9.5, 28.0, 8.5, isGrounded: true);
            sim.CapturedEvents.Clear();

            sim.Session.SendCommand(new BreakBlockCommand(logPos));
            sim.StepTicks(40);

            uint logItemId = sim.Items.GetRuntimeId(BaseBlocks.Log);
            Assert.Contains(sim.CapturedEvents.OfType<EntitySpawnedEvent>(), e => e.Stack.RuntimeItemId == logItemId);

            int totalLogsInInventory = sim.Session.LocalPlayer.Inventory.Slots
                .Where(s => s.RuntimeItemId == logItemId)
                .Sum(s => s.Count);

            Assert.Equal(1, totalLogsInInventory);
        }

        [Fact]
        public void StoneRequiresPickaxeTier_ForCobblestoneDrop_AndConsumesDurability()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            sim.Session.LocalPlayer.Abilities = PlayerAbilities.Survival();

            uint cobbleItemId = sim.Items.GetRuntimeId(BaseBlocks.Cobblestone);
            uint woodenPickId = sim.Items.GetRuntimeId(BaseItems.WoodenPickaxe);

            // 1. Breaking stone with bare hands yields no cobblestone drop
            var stonePos1 = new WorldBlockPos(12, 28, 8);
            sim.SetBlock(12, 28, 8, BaseBlocks.Stone);
            sim.CapturedEvents.Clear();
            sim.Session.SendCommand(new BreakBlockCommand(stonePos1));
            sim.StepTicks(2);

            Assert.DoesNotContain(sim.CapturedEvents.OfType<EntitySpawnedEvent>(), e => e.Stack.RuntimeItemId == cobbleItemId);

            // 2. Equip wooden pickaxe -> stone drops cobblestone and tool loses 1 durability
            ItemDefinition pickDef = sim.Items.Get(woodenPickId);
            sim.Session.LocalPlayer.Inventory.SetSlot(0, new ItemStack(woodenPickId, 1, pickDef.MaxDurability));
            sim.Session.LocalPlayer.SelectedHotbarSlot = 0;

            var stonePos2 = new WorldBlockPos(13, 28, 8);
            sim.SetBlock(13, 28, 8, BaseBlocks.Stone);
            sim.CapturedEvents.Clear();
            sim.Session.SendCommand(new BreakBlockCommand(stonePos2));
            sim.StepTicks(2);

            Assert.Contains(sim.CapturedEvents.OfType<EntitySpawnedEvent>(), e => e.Stack.RuntimeItemId == cobbleItemId);
            ItemStack usedPick = sim.Session.LocalPlayer.Inventory.GetSlot(0);
            Assert.Equal(pickDef.MaxDurability - 1, usedPick.Durability);
        }

        [Fact]
        public void OverflowingDroppedItems_MergeIntoFifoPouchBlock()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            sim.Session.LocalPlayer.Abilities = PlayerAbilities.Survival();
            sim.Session.World.Rules.PouchMergeThresholdCount = 4;
            sim.Session.World.Rules.PouchMergeRadiusBlocks = 2;

            // Keep player far away so items do not get magnetically picked up
            sim.TeleportPlayer(0.5, 28.0, 0.5, isGrounded: true);

            uint dirtItemId = sim.Items.GetRuntimeId(BaseBlocks.Dirt);
            var dropOrigin = new WorldEntityPos(12.5, 28.2, 12.5);

            // Spawn 5 distinct dropped item stacks (> threshold of 4)
            for (int i = 0; i < 5; i++)
            {
                sim.Session.Entities.SpawnThrownItem(new ItemStack(dirtItemId, 1), dropOrigin);
            }

            sim.StepTicks(10);

            Assert.Empty(sim.Session.Entities.ThrownItems);

            uint pouchBlockId = sim.GetRuntimeId(BaseStorageBlocks.Pouch);
            bool foundPouch = false;
            for (int dx = -2; dx <= 2 && !foundPouch; dx++)
            {
                for (int dy = 0; dy <= 2 && !foundPouch; dy++)
                {
                    for (int dz = -2; dz <= 2 && !foundPouch; dz++)
                    {
                        var checkPos = new WorldBlockPos(12 + dx, 28 + dy, 12 + dz);
                        if (Chunk3D.ExtractRuntimeId(sim.Session.World.GetVoxel(checkPos)) == pouchBlockId &&
                            sim.Session.World.GetBlockEntity(checkPos) is ContainerBlockEntity pouch)
                        {
                            int storedTotal = pouch.Inventory.Slots.Where(s => s.RuntimeItemId == dirtItemId).Sum(s => s.Count);
                            foundPouch = storedTotal == 5;
                        }
                    }
                }
            }

            Assert.True(foundPouch, "Clustered dropped items exceeding threshold should consolidate into a base:pouch block.");
        }

        [Fact]
        public void NonLethalFallDamage_ReducesHealth_AndRegeneratesOverTime()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            sim.Session.LocalPlayer.Abilities = PlayerAbilities.Survival();
            sim.Session.World.Rules.NaturalRegeneration = true;

            // Simulate a 7-block fall (4 blocks above SafeFallDistance = 3.0 -> 4 HP damage)
            sim.TeleportPlayer(10.5, 28.0, 10.5, isGrounded: false);
            sim.Session.LocalPlayer.FallDistance = 7.0;
            sim.Session.LocalPlayer.IsGrounded = true;

            sim.StepTicks(2);

            Assert.False(sim.Session.LocalPlayer.IsDead, "A 7-block fall should deal non-lethal damage.");
            Assert.Equal(16.0f, sim.Session.LocalPlayer.Health, precision: 2);

            // Advance 80 ticks (4 seconds at 20 TPS) to trigger 1 HP natural regeneration
            sim.StepTicks(SurvivalSystem.RegenIntervalTicks);
            Assert.Equal(17.0f, sim.Session.LocalPlayer.Health, precision: 2);
        }

        [Fact]
        public void LethalFallDamageInSurvival_SpawnsGravestone_WithPlayerItems()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            sim.Session.LocalPlayer.Abilities = PlayerAbilities.Survival();
            sim.Session.World.Rules.DeathPenalty = DeathPenaltyMode.Gravestone;

            uint diamondOreId = sim.Items.GetRuntimeId(BaseBlocks.DiamondOre);
            sim.Session.LocalPlayer.Inventory.SetSlot(0, new ItemStack(diamondOreId, 3));

            // Simulate lethal fall impact on stone surface Y=27 (standing Y=28.0)
            sim.TeleportPlayer(10.5, 28.0, 10.5, isGrounded: false);
            sim.Session.LocalPlayer.FallDistance = 30.0;
            sim.Session.LocalPlayer.IsGrounded = true;

            sim.StepTicks(2);

            Assert.True(sim.Session.LocalPlayer.IsDead, "Player should die after taking lethal fall damage.");
            Assert.True(sim.Session.LocalPlayer.Inventory.IsEmpty(), "Player inventory should be transferred to the gravestone.");

            uint gravestoneId = sim.GetRuntimeId(BaseStorageBlocks.Gravestone);
            bool foundGravestone = false;
            for (int dx = -2; dx <= 2 && !foundGravestone; dx++)
            {
                for (int dy = -1; dy <= 2 && !foundGravestone; dy++)
                {
                    for (int dz = -2; dz <= 2 && !foundGravestone; dz++)
                    {
                        var checkPos = new WorldBlockPos(10 + dx, 28 + dy, 10 + dz);
                        if (Chunk3D.ExtractRuntimeId(sim.Session.World.GetVoxel(checkPos)) == gravestoneId &&
                            sim.Session.World.GetBlockEntity(checkPos) is ContainerBlockEntity grave)
                        {
                            foundGravestone = grave.Inventory.Slots.Any(s => s.RuntimeItemId == diamondOreId && s.Count == 3);
                        }
                    }
                }
            }

            Assert.True(foundGravestone, "A gravestone containing the player's items should spawn near the death site.");
        }
    }
}
