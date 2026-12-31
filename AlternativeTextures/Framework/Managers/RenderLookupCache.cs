using System;
using System.Globalization;

namespace AlternativeTextures.Framework.Managers
{
    // Bounded, game-thread-only memoization. No entity or Texture2D keys/values.
    internal sealed class RenderLookupCache<T> where T : class
    {
        private const int ModelSlots = 512;
        private const int VariationSlots = 128;
        private readonly Func<string, T> lookup;
        private readonly ModelEntry[] models = new ModelEntry[ModelSlots];
        private readonly VariationEntry[] variations = new VariationEntry[VariationSlots];
        private ModelEntry lastModel;
        private VariationEntry lastVariation;
        private NumberFormatInfo format;
        private bool hasModels;

        private struct ModelEntry
        {
            internal string Id;
            internal T Model;
        }

        private struct VariationEntry
        {
            internal string Raw;
            internal int Value;
        }

        internal RenderLookupCache(Func<string, T> lookup)
        {
            this.lookup = lookup;
        }

        internal T Resolve(string id)
        {
            if (id is null || id.Length > 512)
                return lookup(id);
            if (ReferenceEquals(id, lastModel.Id) ||
                StringComparer.OrdinalIgnoreCase.Equals(id, lastModel.Id))
                return lastModel.Model;

            int slot = StringComparer.OrdinalIgnoreCase.GetHashCode(id) & (ModelSlots - 1);
            ref ModelEntry entry = ref models[slot];
            if (!StringComparer.OrdinalIgnoreCase.Equals(id, entry.Id))
            {
                // Cache null/missing models too; every registration clears this cache.
                entry = new ModelEntry { Id = id, Model = lookup(id) };
                hasModels = true;
            }
            lastModel = entry;
            return entry.Model;
        }

        internal void InvalidateModels()
        {
            if (hasModels)
                Array.Clear(models, 0, models.Length);
            hasModels = false;
            lastModel = default;
        }

        internal int ParseVariation(string raw)
        {
            NumberFormatInfo current = NumberFormatInfo.CurrentInfo;
            // Mutable/custom formats aren't stable memo keys. Preserve native parsing/exceptions.
            if (raw is null || raw.Length > 32 || !current.IsReadOnly)
                return int.Parse(raw, current);
            if (!ReferenceEquals(format, current))
            {
                Array.Clear(variations, 0, variations.Length);
                lastVariation = default;
                format = current;
            }
            if (StringComparer.Ordinal.Equals(raw, lastVariation.Raw))
                return lastVariation.Value;
            int slot = StringComparer.Ordinal.GetHashCode(raw) & (VariationSlots - 1);
            ref VariationEntry entry = ref variations[slot];
            if (!StringComparer.Ordinal.Equals(raw, entry.Raw))
                entry = new VariationEntry { Raw = raw, Value = int.Parse(raw, current) };
            lastVariation = entry;
            return entry.Value;
        }
    }
}
