using System;
using System.Collections.Generic;
using System.Linq;

namespace ToruVox
{
    public sealed partial class InventorySystem
    {
        public sealed class FurnaceRecipe
        {
            public int InputId { get; set; }
            public int OutputId { get; set; }
            public int OutputCount { get; set; }
            public int FuelPower { get; set; }
        }

        public sealed class FurnaceSlots
        {
            public int InputId { get; set; }
            public int InputCount { get; set; }
            public int FuelId { get; set; }
            public int FuelCount { get; set; }
        }

        private FurnaceSlots _furnaceSlots = new();

        public FurnaceSlots GetFurnaceSlots() => _furnaceSlots;

        public bool CanFurnaceSmelt()
        {
            if (_furnaceSlots.InputId <= 0 || _furnaceSlots.InputCount <= 0 ||
                _furnaceSlots.FuelId <= 0 || _furnaceSlots.FuelCount <= 0)
                return false;

            var inputItem = ItemRegistry.Items.TryGetValue(_furnaceSlots.InputId, out var item);
            if (!inputItem || item.SmeltOutputId == 0)
                return false;

            var fuelItem = ItemRegistry.Items.TryGetValue(_furnaceSlots.FuelId, out var fuel);
            if (!fuelItem || fuel.FuelPower <= 0)
                return false;

            return true;
        }

        public bool SmeltOneItem()
        {
            if (!CanFurnaceSmelt())
                return false;

            var inputItem = ItemRegistry.Items[_furnaceSlots.InputId];
            var outputId = inputItem.SmeltOutputId;
            
            // Уменьшаем количество входного предмета
            _furnaceSlots.InputCount--;
            if (_furnaceSlots.InputCount <= 0)
            {
                _furnaceSlots.InputId = 0;
                _furnaceSlots.InputCount = 0;
            }

            // Уменьшаем количество топлива
            _furnaceSlots.FuelCount--;
            if (_furnaceSlots.FuelCount <= 0)
            {
                _furnaceSlots.FuelId = 0;
                _furnaceSlots.FuelCount = 0;
            }

            // Добавляем результат переплавки
            AddItem(outputId, 1);
            
            NotifyInventoryChanged();
            return true;
        }

        public void ReturnFurnaceSlots()
        {
            if (_furnaceSlots.InputId > 0 && _furnaceSlots.InputCount > 0)
            {
                AddItem(_furnaceSlots.InputId, _furnaceSlots.InputCount);
                _furnaceSlots.InputId = 0;
                _furnaceSlots.InputCount = 0;
            }

            if (_furnaceSlots.FuelId > 0 && _furnaceSlots.FuelCount > 0)
            {
                AddItem(_furnaceSlots.FuelId, _furnaceSlots.FuelCount);
                _furnaceSlots.FuelId = 0;
                _furnaceSlots.FuelCount = 0;
            }

            NotifyInventoryChanged();
        }

        public bool InteractFurnaceSlot(bool isInputSlot, int itemId, int count)
        {
            if (isInputSlot)
            {
                // Проверяем, можно ли использовать предмет как входной материал
                var itemExists = ItemRegistry.Items.TryGetValue(itemId, out var itemDef);
                if (!itemExists || itemDef.SmeltOutputId == 0)
                    return false;

                if (_furnaceSlots.InputId == itemId && _furnaceSlots.InputCount > 0)
                {
                    // Добавляем к существующему предмету
                    _furnaceSlots.InputCount += count;
                }
                else if (_furnaceSlots.InputId == 0)
                {
                    // Устанавливаем новый предмет
                    _furnaceSlots.InputId = itemId;
                    _furnaceSlots.InputCount = count;
                }
                else
                {
                    // Возвращаем старый предмет и устанавливаем новый
                    AddItem(_furnaceSlots.InputId, _furnaceSlots.InputCount);
                    _furnaceSlots.InputId = itemId;
                    _furnaceSlots.InputCount = count;
                }
            }
            else
            {
                // Проверяем, можно ли использовать предмет как топливо
                var itemExists = ItemRegistry.Items.TryGetValue(itemId, out var itemDef);
                if (!itemExists || itemDef.FuelPower == 0)
                    return false;

                if (_furnaceSlots.FuelId == itemId && _furnaceSlots.FuelCount > 0)
                {
                    // Добавляем к существующему топливу
                    _furnaceSlots.FuelCount += count;
                }
                else if (_furnaceSlots.FuelId == 0)
                {
                    // Устанавливаем новое топливо
                    _furnaceSlots.FuelId = itemId;
                    _furnaceSlots.FuelCount = count;
                }
                else
                {
                    // Возвращаем старое топливо и устанавливаем новое
                    AddItem(_furnaceSlots.FuelId, _furnaceSlots.FuelCount);
                    _furnaceSlots.FuelId = itemId;
                    _furnaceSlots.FuelCount = count;
                }
            }

            NotifyInventoryChanged();
            return true;
        }

        public void ClearFurnaceSlots()
        {
            _furnaceSlots.InputId = 0;
            _furnaceSlots.InputCount = 0;
            _furnaceSlots.FuelId = 0;
            _furnaceSlots.FuelCount = 0;
            NotifyInventoryChanged();
        }

        // Крафт в верстаке
        public sealed class CraftSlot
        {
            public int Id { get; set; }
            public int Count { get; set; }
        }

        private CraftSlot[] _craftSlots = new CraftSlot[4]; // 2x2 сетка крафта

        public CraftSlot[] GetCraftSlots() => _craftSlots;

        public bool CanCraftRecipe()
        {
            // Проверяем, есть ли рецепты для текущего состава предметов
            var pattern = new List<int>();
            foreach (var slot in _craftSlots)
            {
                if (slot != null && slot.Id > 0)
                    pattern.Add(slot.Id);
                else
                    pattern.Add(0); // Пустой слот
            }

            // Ищем подходящий рецепт
            return ItemRegistry.Recipes.Any(recipe =>
            {
                if (recipe.GridSize > 2) return false; // Только 2x2 сетка
                
                // Сравниваем паттерн рецепта с текущим составом
                var patternMatch = true;
                for (int i = 0; i < recipe.Pattern.Length; i++)
                {
                    if (recipe.Pattern[i] != pattern[i])
                    {
                        patternMatch = false;
                        break;
                    }
                }
                
                return patternMatch;
            });
        }

        public bool CraftTakeResult()
        {
            // Ищем подходящий рецепт
            var matchedRecipe = ItemRegistry.Recipes.FirstOrDefault(recipe =>
            {
                if (recipe.GridSize > 2) return false; // Только 2x2 сетка
                
                // Сравниваем паттерн рецепта с текущим составом
                var patternMatch = true;
                for (int i = 0; i < recipe.Pattern.Length; i++)
                {
                    int slotId = _craftSlots[i]?.Id ?? 0;
                    if (recipe.Pattern[i] != slotId)
                    {
                        patternMatch = false;
                        break;
                    }
                }
                
                return patternMatch;
            });

            if (matchedRecipe == null)
                return false;

            // Очищаем слоты крафта
            Array.Clear(_craftSlots, 0, _craftSlots.Length);

            // Добавляем результат крафта
            AddItem(matchedRecipe.OutId, matchedRecipe.OutCount);
            
            NotifyInventoryChanged();
            return true;
        }

        public void ReturnCraftSlots()
        {
            foreach (var slot in _craftSlots)
            {
                if (slot != null && slot.Id > 0)
                {
                    AddItem(slot.Id, slot.Count);
                }
            }
            Array.Clear(_craftSlots, 0, _craftSlots.Length);
            NotifyInventoryChanged();
        }

        public bool InteractCraftSlot(int index, int itemId, int count)
        {
            if (index < 0 || index >= _craftSlots.Length)
                return false;

            if (_craftSlots[index] != null && _craftSlots[index].Id > 0)
            {
                // Возвращаем предмет из слота
                AddItem(_craftSlots[index].Id, _craftSlots[index].Count);
                _craftSlots[index] = null;
            }
            else if (itemId > 0)
            {
                // Помещаем предмет в слот
                _craftSlots[index] = new CraftSlot { Id = itemId, Count = count };
            }

            NotifyInventoryChanged();
            return true;
        }

        public void ClearCraftSlots()
        {
            Array.Clear(_craftSlots, 0, _craftSlots.Length);
            NotifyInventoryChanged();
        }
    }
}