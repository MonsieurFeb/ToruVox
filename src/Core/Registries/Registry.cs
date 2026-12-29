using System;
using System.Collections.Generic;

namespace ToruVox.Core.Registries
{
    // Maps string keys (namespace:id) to sequential uint runtime IDs
    public sealed class Registry<T> where T : class
    {
        private readonly Dictionary<string, uint> _keyToRuntimeId = new();
        private readonly Dictionary<uint, T> _runtimeIdToItem = new();
        private readonly Dictionary<string, T> _keyToItem = new();
        private uint _nextRuntimeId = 0;

        public bool TryGet(string key, out T? item)
        {
            if (_keyToItem.TryGetValue(key, out T? foundItem))
            {
                item = foundItem;
                return true;
            }

            item = null;
            return false;
        }

        public T Get(uint runtimeId)
        {
            return _runtimeIdToItem[runtimeId];
        }

        public uint GetRuntimeId(string key)
        {
            return _keyToRuntimeId[key];
        }

        public bool Contains(string key)
        {
            return _keyToItem.ContainsKey(key);
        }

        public uint Register(string key, T item)
        {
            if (_keyToItem.ContainsKey(key))
            {
                throw new ArgumentException($"Key '{key}' is already registered.", nameof(key));
            }

            uint runtimeId = _nextRuntimeId++;
            _keyToRuntimeId[key] = runtimeId;
            _runtimeIdToItem[runtimeId] = item;
            _keyToItem[key] = item;

            return runtimeId;
        }

        public uint Override(string key, T item)
        {
            if (_keyToItem.TryGetValue(key, out T? existingItem))
            {
                uint runtimeId = _keyToRuntimeId[key];
                _runtimeIdToItem[runtimeId] = item;
                _keyToItem[key] = item;
                return runtimeId;
            }
            else
            {
                return Register(key, item);
            }
        }

        public int Count => _keyToItem.Count;

        public IReadOnlyList<T> AllByRuntimeId
        {
            get
            {
                var list = new List<T>(_runtimeIdToItem.Values);
                return list;
            }
        }
    }
}