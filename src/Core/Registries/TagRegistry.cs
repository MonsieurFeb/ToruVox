using System;
using System.Collections.Generic;

namespace ToruVox.Core.Registries
{
    // Groups string keys under shared semantic tags (e.g., core:logs)
    public sealed class TagRegistry
    {
        private readonly Dictionary<string, HashSet<string>> _tags = new();

        public void Add(string tag, params string[] entryIds)
        {
            if (!_tags.TryGetValue(tag, out HashSet<string>? entries))
            {
                entries = new HashSet<string>();
                _tags[tag] = entries;
            }

            foreach (string entryId in entryIds)
            {
                entries.Add(entryId);
            }
        }

        public bool HasTag(string tag, string entryId)
        {
            return _tags.TryGetValue(tag, out HashSet<string>? entries) && entries.Contains(entryId);
        }

        public IReadOnlyCollection<string> GetEntries(string tag)
        {
            if (_tags.TryGetValue(tag, out HashSet<string>? entries))
            {
                return entries;
            }

            return Array.Empty<string>();
        }
    }
}