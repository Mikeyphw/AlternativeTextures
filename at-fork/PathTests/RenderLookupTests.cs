using System;
using System.Collections.Generic;
using System.Globalization;
using AlternativeTextures.Framework.External.GenericModConfigMenu;
using AlternativeTextures.Framework.Managers;
using AlternativeTextures.Framework.Models;

internal static class RenderLookupTests
{
    private static void Require(bool result, string detail)
    {
        if (!result) throw new Exception("Render lookup: " + detail);
    }

    private static void ParseParity(RenderLookupCache<object> cache, string raw)
    {
        int expected = 0, actual = 0;
        Type nativeError = null, cacheError = null;
        try { expected = int.Parse(raw); } catch (Exception error) { nativeError = error.GetType(); }
        try { actual = cache.ParseVariation(raw); } catch (Exception error) { cacheError = error.GetType(); }
        Require(nativeError == cacheError && (nativeError is not null || expected == actual), "parse parity for " + raw);
    }

    internal static void Run()
    {
        var models = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        int lookups = 0;
        var cache = new RenderLookupCache<object>(id => {
            lookups++;
            return id is not null && models.TryGetValue(id, out var value) ? value : null;
        });
        var original = new object();
        models.Add("pack.tree", original);
        Require(ReferenceEquals(cache.Resolve("pack.tree"), original), "initial model");
        Require(ReferenceEquals(cache.Resolve("PACK.TREE"), original) && lookups == 1, "case insensitive warm hit");
        Require(cache.Resolve("missing") is null && cache.Resolve("MISSING") is null && lookups == 2, "negative warm hit");
        var added = new object();
        var replacement = new object();
        models["missing"] = added;
        models["pack.tree"] = replacement;
        cache.InvalidateModels();
        Require(ReferenceEquals(cache.Resolve("missing"), added) && ReferenceEquals(cache.Resolve("pack.tree"), replacement), "registration invalidates misses and replaced models");
        for (int i = 0; i < 3000; i++)
        {
            string key = "item-" + i;
            models.Add(key, new object());
        }
        cache.InvalidateModels();
        for (int round = 0; round < 3; round++)
            foreach (var pair in models)
                Require(ReferenceEquals(cache.Resolve(pair.Key), pair.Value), "collision and eviction parity");
        Require(cache.Resolve(null) is null, "null lookup");
        string longId = new string('x', 513);
        models.Add(longId, added);
        Require(ReferenceEquals(cache.Resolve(longId), added), "oversized key uses native lookup");

        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            var standard = CultureInfo.ReadOnly(new CultureInfo("en-US"));
            CultureInfo.CurrentCulture = standard;
            string[] samples = { "0", "-1", "001", " 42 ", "+9", "-2147483648", "2147483647", "2147483648", "", null, "bad", "~7", new string('0', 50) };
            for (int round = 0; round < 3; round++)
            {
                foreach (string sample in samples) ParseParity(cache, sample);
                for (int i = 0; i < 300; i++) ParseParity(cache, i.ToString());
            }
            var custom = (CultureInfo)standard.Clone();
            custom.NumberFormat.NegativeSign = "~";
            CultureInfo.CurrentCulture = CultureInfo.ReadOnly(custom);
            ParseParity(cache, "~7");
            ParseParity(cache, "-1");
            CultureInfo.CurrentCulture = standard;
            ParseParity(cache, "~7");
            ParseParity(cache, "-1");
            CultureInfo.CurrentCulture = custom;
            ParseParity(cache, "~7");
            custom.NumberFormat.NegativeSign = "!";
            ParseParity(cache, "~7");
            ParseParity(cache, "!7");
        }
        finally { CultureInfo.CurrentCulture = previous; }

        var config = new ModConfig();
        Require(!config.IsTextureVariationDisabled("pack.tree", 1), "empty config");
        var disabled = new DisabledTextureModel { TextureId = "PACK.TREE" };
        config.DisabledTextures.Add(disabled);
        disabled.DisabledVariations.Add(1);
        Require(config.IsTextureVariationDisabled("pack.tree", 1) && !config.IsTextureVariationDisabled("pack.tree", 2), "live mutation");
        disabled.DisabledVariations.Clear();
        Require(!config.IsTextureVariationDisabled("pack.tree", 1), "live removal");
        config.SetTextureStatus("pack.tree", 2, false);
        Require(config.IsTextureVariationDisabled("PACK.TREE", 2), "GMCM disable");
        config.SetTextureStatus("pack.tree", 2, true);
        Require(!config.IsTextureVariationDisabled("PACK.TREE", 2), "GMCM enable");
        config.DisabledTextures = new List<DisabledTextureModel> { new DisabledTextureModel { TextureId = "pack.tree", DisabledVariations = new List<int> { 3 } } };
        Require(config.IsTextureVariationDisabled("PACK.TREE", 3), "replacement list");
        config.EnableOptimizedRenderResolution = false;
        Require(config.IsTextureVariationDisabled("PACK.TREE", 3) && !config.IsTextureVariationDisabled("PACK.TREE", 2), "native config opt-out");

        Console.WriteLine("AT render lookup regression tests passed");
    }
}
