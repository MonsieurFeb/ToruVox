using System.Linq;
using ToruVox.Base.Blocks;
using ToruVox.Base.Items;
using ToruVox.Core.API;
using ToruVox.Core.Containers;
using ToruVox.Core.Entities;
using ToruVox.Core.Items;
using ToruVox.Core.Math;
using ToruVox.Core.Session;
using ToruVox.Tests.Harness;
using Xunit;

namespace ToruVox.Tests
{
    public class InventoryAndCraftingTests
    {
        [Fact]
        public void Crafting2x2_LogsToPlanks_ProducesFourPlanks()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            sim.Session.LocalPlayer.Abilities = PlayerAbilities.Survival();

            uint logItemId = sim.Items.GetRuntimeId(BaseBlocks.Log);
            uint planksItemId = sim.Items.GetRuntimeId(BaseBlocks.Planks);

            sim.Session.LocalPlayer.Inventory.SetSlot(0, new ItemStack(logItemId, 1));

            var grid = new[]
            {
                new ItemStack(logItemId, 1), ItemStack.Empty,
                ItemStack.Empty,             ItemStack.Empty
            };

            sim.Session.SendCommand(new CraftCommand(grid, Is3x3: false, CraftAll: false));
            sim.StepTicks(2);

            ItemStack cursor = sim.Session.LocalPlayer.CursorStack;
            Assert.False(cursor.IsEmpty, "Crafting 1 log in a 2x2 grid should yield 4 planks on the cursor.");
            Assert.Equal(planksItemId, cursor.RuntimeItemId);
            Assert.Equal(4, cursor.Count);
            Assert.True(sim.Session.LocalPlayer.Inventory.GetSlot(0).IsEmpty, "Source log should be consumed.");
        }

        [Fact]
        public void Crafting3x3_WoodenPickaxe_ProducesToolWithFullDurability()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            sim.Session.LocalPlayer.Abilities = PlayerAbilities.Survival();

            uint planksId = sim.Items.GetRuntimeId(BaseBlocks.Planks);
            uint stickId = sim.Items.GetRuntimeId(BaseItems.Stick);
            uint pickaxeId = sim.Items.GetRuntimeId(BaseItems.WoodenPickaxe);

            sim.Session.LocalPlayer.Inventory.SetSlot(0, new ItemStack(planksId, 3));
            sim.Session.LocalPlayer.Inventory.SetSlot(1, new ItemStack(stickId, 2));

            var plank = new ItemStack(planksId, 1);
            var stick = new ItemStack(stickId, 1);
            var grid3x3 = new[]
            {
                plank,           plank,           plank,
                ItemStack.Empty, stick,           ItemStack.Empty,
                ItemStack.Empty, stick,           ItemStack.Empty
            };

            sim.Session.SendCommand(new CraftCommand(grid3x3, Is3x3: true, CraftAll: false));
            sim.StepTicks(2);

            ItemStack cursor = sim.Session.LocalPlayer.CursorStack;
            ItemDefinition pickDef = sim.Items.Get(pickaxeId);
            Assert.Equal(pickaxeId, cursor.RuntimeItemId);
            Assert.Equal(1, cursor.Count);
            Assert.Equal(pickDef.MaxDurability, cursor.Durability);
            Assert.True(sim.Session.LocalPlayer.Inventory.GetSlot(0).IsEmpty);
            Assert.True(sim.Session.LocalPlayer.Inventory.GetSlot(1).IsEmpty);
        }

        [Fact]
        public void Inventory_ShiftClickAndSort_ConsolidatesAndMovesStacks()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            uint dirtId = sim.Items.GetRuntimeId(BaseBlocks.Dirt);
            uint stoneId = sim.Items.GetRuntimeId(BaseBlocks.Stone);

            // Place dirt in hotbar slot 0 and Shift-click to move it into main inventory (slots 9..35)
            sim.Session.LocalPlayer.Inventory.SetSlot(0, new ItemStack(dirtId, 16));
            sim.Session.SendCommand(new SlotClickCommand(
                InventoryCommandHandler.PlayerInventoryContainerId,
                SlotIndex: 0,
                Button: SlotMouseButton.Left,
                ShiftClick: true,
                DoubleClick: false));
            sim.StepTicks(2);

            Assert.True(sim.Session.LocalPlayer.Inventory.GetSlot(0).IsEmpty);
            Assert.Equal(dirtId, sim.Session.LocalPlayer.Inventory.GetSlot(9).RuntimeItemId);
            Assert.Equal(16, sim.Session.LocalPlayer.Inventory.GetSlot(9).Count);

            // Scatter stacks in main inventory and sort
            sim.Session.LocalPlayer.Inventory.SetSlot(15, new ItemStack(stoneId, 5));
            sim.Session.LocalPlayer.Inventory.SetSlot(20, new ItemStack(dirtId, 10));
            sim.Session.SendCommand(new SortContainerCommand(InventoryCommandHandler.PlayerInventoryContainerId));
            sim.StepTicks(2);

            // Merged dirt stack (26) and stone stack (5) should be compacted at the start of main inventory
            Assert.Equal(26, sim.Session.LocalPlayer.Inventory.Slots.Where(s => s.RuntimeItemId == dirtId).Sum(s => s.Count));
            Assert.Equal(5, sim.Session.LocalPlayer.Inventory.Slots.Where(s => s.RuntimeItemId == stoneId).Sum(s => s.Count));
        }

        [Fact]
        public void FurnaceSmelting_SmeltsIronOreWithCoal_IntoIronIngot()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);
            var furnacePos = new WorldBlockPos(8, 28, 8);
            sim.SetBlock(8, 28, 8, BaseStorageBlocks.Furnace);

            var furnaceEntity = new ContainerBlockEntity(
                furnacePos,
                titleKey: "base:container.furnace",
                slotCount: 3,
                recipes: sim.Recipes,
                tags: sim.Tags)
            {
                IsFurnace = true
            };

            uint ironOreId = sim.Items.GetRuntimeId(BaseBlocks.IronOre);
            uint coalId = sim.Items.GetRuntimeId(BaseItems.Coal);
            uint ironIngotId = sim.Items.GetRuntimeId(BaseItems.IronIngot);

            furnaceEntity.Inventory.SetSlot(ContainerBlockEntity.FurnaceInputSlot, new ItemStack(ironOreId, 1));
            furnaceEntity.Inventory.SetSlot(ContainerBlockEntity.FurnaceFuelSlot, new ItemStack(coalId, 1));
            sim.Session.World.SetBlockEntity(furnacePos, furnaceEntity);

            // Default smelting time is 160 ticks (8 seconds at 20 TPS)
            sim.StepTicks(165);

            ItemStack output = furnaceEntity.Inventory.GetSlot(ContainerBlockEntity.FurnaceOutputSlot);
            Assert.False(output.IsEmpty, "Furnace should produce an iron ingot after 160 ticks.");
            Assert.Equal(ironIngotId, output.RuntimeItemId);
            Assert.Equal(1, output.Count);
            Assert.True(furnaceEntity.Inventory.GetSlot(ContainerBlockEntity.FurnaceInputSlot).IsEmpty);
        }
    }
}
