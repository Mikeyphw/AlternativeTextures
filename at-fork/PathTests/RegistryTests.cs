using System;
using System.Collections.Generic;
using System.Linq;
using AlternativeTextures.Framework.Managers;

internal static class RegistryTests
{
    private sealed class Model
    {
        internal readonly string Id, Name;
        internal readonly bool UsesItemId;
        internal Model(string id, string name, bool usesItemId)
        {
            Id = id;
            Name = name;
            UsesItemId = usesItemId;
        }
    }

    private static void Require(bool condition, string description)
    {
        if (!condition) throw new Exception("Registry: " + description);
    }

    internal static void Run()
    {
        var registry = new OrderedTextureRegistry<Model>();
        var native = new List<Model>();
        void Register(Model model)
        {
            int old = native.FindIndex(t => t.Id == model.Id);
            if (old < 0) native.Add(model);
            else native[old] = model;
            registry.Add(model, model.Id, model.Name, model.UsesItemId);
        }

        var first = new Model("Pack.Tree", "Tree", false);
        var upper = new Model("PACK.TREE", "Tree", true);
        var other = new Model("Other.Tree", "Tree", false);
        Register(first);
        Register(upper);
        Register(other);
        Require(ReferenceEquals(registry.Find("pack.tree"), first), "first case-insensitive match");
        var replacement = new Model("Pack.Tree", "Tree", false);
        Register(replacement);
        Require(ReferenceEquals(registry.Find("PACK.TREE"), replacement), "exact replacement retains first slot");
        Require(!registry.IsCurrent(first, first.Id) && registry.IsCurrent(replacement, replacement.Id) && registry.IsCurrent(upper, upper.Id), "stale exact registrations");
        Register(new Model("Pack.Tree", "Tree_Spring", true));
        Require(registry.HasName("Tree_Spring", true) && registry.HasName("Tree", false), "replacement changes bucket");
        var snapshot = registry.Snapshot();
        snapshot.Clear();
        Require(registry.Snapshot().Count == 3, "snapshot cannot corrupt indexes");

        var generator = new Random(7123);
        var nativeRandom = new Random(891);
        var indexedRandom = new Random(891);
        string[] ids = { "a", "A", "b", "B", "c", "C", "d", "e", "f", "g", "h", "i", "j" };
        string[] names = { "Tree", "TREE", "Tree_Spring", "Tree_Winter", "Fence", "Fence_Spring", "OnlyIds" };
        bool Eq(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        List<Model> Available(string name, string season, bool byId)
        {
            var seasonal = native.Where(t => t.UsesItemId == byId && Eq(t.Name, season)).ToList();
            seasonal.AddRange(native.Where(t => t.UsesItemId == byId && !seasonal.Any(s => s.Id == t.Id) && Eq(t.Name, name)));
            return seasonal;
        }

        for (int iteration = 0; iteration < 1500; iteration++)
        {
            var model = new Model(ids[generator.Next(ids.Length)], names[generator.Next(names.Length)], generator.Next(2) == 0);
            Register(model);
            Require(registry.Snapshot().SequenceEqual(native), "registration order after replacement");
            Require(registry.SnapshotIds().SequenceEqual(native.Select(t => t.Id)), "exact ID ordering");
            foreach (string id in ids.Concat(new[] { "missing", "pack.tree", null }))
            {
                var expected = native.FirstOrDefault(t => Eq(t.Id, id));
                Require(registry.HasId(id) == (expected is not null) && ReferenceEquals(registry.Find(id), expected), "ID parity");
            }
            foreach (string name in names.Concat(new[] { "missing", null }))
            {
                foreach (bool byId in new[] { false, true })
                {
                    Require(registry.HasName(name, byId) == native.Any(t => t.UsesItemId == byId && Eq(t.Name, name)), "typed existence parity");
                    string seasonal = name + "_Spring";
                    var actual = new List<Model>();
                    registry.AppendAvailable(actual, name, seasonal, byId);
                    Require(actual.SequenceEqual(Available(name, seasonal, byId)), "season-first availability parity");
                    actual.Clear();
                    registry.AppendAvailable(actual, name, name, byId);
                    Require(actual.SequenceEqual(Available(name, name, byId)), "same bucket deduplication");
                }

                Model expectedRandom = null;
                if (native.Any(t => !t.UsesItemId && Eq(t.Name, name)))
                {
                    var draw = native.Where(t => Eq(t.Name, name)).ToList();
                    expectedRandom = draw[nativeRandom.Next(draw.Count)];
                }
                Require(ReferenceEquals(registry.RandomByName(name, indexedRandom), expectedRandom), "random sequence parity");
            }
        }
        Require(nativeRandom.Next() == indexedRandom.Next(), "identical RNG consumption");

        // Large registration set ensures both misses and late matches are exercised.
        var large = new OrderedTextureRegistry<Model>();
        for (int i = 0; i < 20000; i++)
        {
            string id = "model-" + i;
            large.Add(new Model(id, "name-" + i, false), id, "name-" + i, false);
        }
        Require(large.Find("MODEL-19999").Id == "model-19999" && large.Find("missing") is null, "large registry lookup");
        Console.WriteLine("AT indexed registry regression tests passed (1,500 mutation rounds, 20,000 model smoke test)");
    }
}
