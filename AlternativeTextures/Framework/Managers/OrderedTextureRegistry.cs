using System;
using System.Collections.Generic;

namespace AlternativeTextures.Framework.Managers
{
    /// <summary>Registration-order indexes for texture IDs and names. All operations run on the game thread.</summary>
    internal sealed class OrderedTextureRegistry<T> where T : class
    {
        private sealed class Entry
        {
            internal readonly T Model;
            internal readonly string Id;
            internal readonly string Name;
            internal readonly bool UsesItemId;
            internal Entry(T model, string id, string name, bool usesItemId)
            {
                Model = model;
                Id = id;
                Name = name;
                UsesItemId = usesItemId;
            }
        }

        private readonly List<Entry> entries = new List<Entry>();
        // Native registration replaces exact-case IDs; lookup chooses the first case-insensitive match.
        private readonly Dictionary<string, int> exactIds = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> firstIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<int>> allNames = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<int>> itemNames = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<int>> itemIds = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);

        internal void Add(T model, string id, string name, bool usesItemId)
        {
            if (model is null || id is null || name is null)
                throw new ArgumentNullException(model is null ? nameof(model) : id is null ? nameof(id) : nameof(name));

            var entry = new Entry(model, id, name, usesItemId);
            if (exactIds.TryGetValue(id, out int position))
            {
                Entry old = entries[position];
                bool sameName = StringComparer.OrdinalIgnoreCase.Equals(old.Name, name);
                if (!sameName)
                {
                    Remove(allNames, old.Name, position);
                    Insert(allNames, name, position);
                }
                if (!sameName || old.UsesItemId != usesItemId)
                {
                    Remove(Names(old.UsesItemId), old.Name, position);
                    Insert(Names(usesItemId), name, position);
                }
                entries[position] = entry;
                return;
            }

            position = entries.Count;
            entries.Add(entry);
            exactIds.Add(id, position);
            firstIds.TryAdd(id, position);
            Insert(allNames, name, position);
            Insert(Names(usesItemId), name, position);
        }

        private Dictionary<string, List<int>> Names(bool usesItemId) => usesItemId ? itemIds : itemNames;

        private static void Insert(Dictionary<string, List<int>> index, string key, int position)
        {
            if (!index.TryGetValue(key, out var slots))
            {
                slots = new List<int>();
                index.Add(key, slots);
            }
            if (slots.Count == 0 || slots[slots.Count - 1] < position)
                slots.Add(position);
            else
                slots.Insert(~slots.BinarySearch(position), position);
        }

        private static void Remove(Dictionary<string, List<int>> index, string key, int position)
        {
            var slots = index[key];
            slots.RemoveAt(slots.BinarySearch(position));
            if (slots.Count == 0)
                index.Remove(key);
        }

        internal bool HasId(string id) => id is not null && firstIds.ContainsKey(id);

        internal T Find(string id) => id is not null && firstIds.TryGetValue(id, out int slot) ? entries[slot].Model : null;

        internal bool IsCurrent(T model, string id) =>
            id is not null && exactIds.TryGetValue(id, out int slot) && ReferenceEquals(entries[slot].Model, model);

        internal bool HasName(string name, bool usesItemId) => name is not null && Names(usesItemId).ContainsKey(name);

        internal T RandomByName(string name, Random random)
        {
            // Native guard requires at least one name-based model, but the draw then includes both kinds.
            if (!HasName(name, false))
                return null;
            var slots = allNames[name];
            return entries[slots[random.Next(slots.Count)]].Model;
        }

        internal void AppendAvailable(List<T> destination, string name, string seasonalName, bool usesItemId)
        {
            var index = Names(usesItemId);
            Append(destination, index, seasonalName);
            // Different name buckets cannot contain the same exact registered ID.
            if (!StringComparer.OrdinalIgnoreCase.Equals(name, seasonalName))
                Append(destination, index, name);
        }

        private void Append(List<T> destination, Dictionary<string, List<int>> index, string name)
        {
            if (name is not null && index.TryGetValue(name, out var slots))
                foreach (int slot in slots)
                    destination.Add(entries[slot].Model);
        }

        internal List<T> Snapshot()
        {
            var result = new List<T>(entries.Count);
            foreach (var entry in entries)
                result.Add(entry.Model);
            return result;
        }

        internal List<string> SnapshotIds()
        {
            var result = new List<string>(entries.Count);
            foreach (var entry in entries)
                result.Add(entry.Id);
            return result;
        }
    }
}
