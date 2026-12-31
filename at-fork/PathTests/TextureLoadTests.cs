using System;
using System.Collections.Generic;
using System.Linq;
using AlternativeTextures.Framework.Utilities;

internal static class TextureLoadTests
{
    private static void Require(bool condition, string description)
    {
        if (!condition) throw new Exception(description);
    }

    private sealed class Slice
    {
        public int[] Pixels;
        public bool Disposed;
    }

    public static void Run()
    {
        Require(!TextureLoadPlan.TryCreate(16, 16, 31, 2, out _), "Incomplete sheet");
        Require(!TextureLoadPlan.TryCreate(int.MaxValue, 2, 2, 1, out _), "Pixel overflow");
        Require(!TextureLoadPlan.TryCreate(16, int.MaxValue, int.MaxValue, 2, out _), "Height overflow");
        Require(!TextureLoadPlan.TryCreate(0, 16, 32, 2, out _), "Zero width");
        Require(!TextureLoadPlan.TryCreate(16, 0, 32, 2, out _), "Zero slice height");
        Require(TextureLoadPlan.TryCreate(1024, 512, 5 * 512, 5, out var bounded), "Large sheet");
        Require(bounded.BatchSlices == 2 && bounded.BatchSlices * bounded.PixelsPerSlice == TextureLoadPlan.MaxScratchPixels, "Buffer bound");
        Require(TextureLoadPlan.TryCreate(2048, 1024, 2048, 2, out var oversized) && oversized.BatchSlices == 1, "Single oversized slice");
        Require(TextureLoadPlan.TryCreate(3, 2, 13, 6, out var plan), "Extra trailing row allowed");
        int reads = 0;
        int[] buffer = null;
        var source = Enumerable.Range(1, 39).ToArray();
        Action<int, int, int[], int> read = (y, height, pixels, count) =>
        {
            Require(count == height * plan.Width, "Read count");
            if (buffer != null) Require(ReferenceEquals(buffer, pixels), "Scratch reused");
            buffer = pixels;
            Array.Copy(source, y * plan.Width, pixels, 0, count);
            reads++;
        };
        Action<Slice, int[], int, int> upload = (slice, pixels, offset, count) =>
        {
            slice.Pixels = pixels.Skip(offset).Take(count).ToArray();
        };
        var slices = plan.Materialize<int, Slice>(4, read, () => new Slice(), upload, s => s.Disposed = true);
        Require(reads == 2 && slices.Count == 6, "Batched readbacks and partial last batch");
        Require(slices.SelectMany(s => s.Pixels).SequenceEqual(source.Take(36)), "Exact ordered pixels");
        Require(slices.All(s => !s.Disposed), "Successful slices remain live");
        reads = 0;
        buffer = null;
        var retry = plan.Materialize<int, Slice>(1, read, () => new Slice(), upload, s => s.Disposed = true);
        Require(reads == 6 && retry.SelectMany(s => s.Pixels).SequenceEqual(slices.SelectMany(s => s.Pixels)), "Native-size fallback parity");
        buffer = null;
        var failed = new List<Slice>();
        bool threw = false;
        try
        {
            plan.Materialize<int, Slice>(4, read, () =>
            {
                var slice = new Slice();
                failed.Add(slice);
                return slice;
            }, (slice, pixels, offset, count) =>
            {
                if (failed.Count == 3) throw new InvalidOperationException("Injected upload failure");
                upload(slice, pixels, offset, count);
            }, s => s.Disposed = true);
        }
        catch (InvalidOperationException) { threw = true; }
        Require(threw && failed.Count == 3 && failed.All(s => s.Disposed), "Failed and previously staged slices disposed");
        Require(slices.All(s => !s.Disposed), "Previously published slices untouched");

        var scope = new TextureLoadScope();
        Require(!scope.IsPrepared, "Fresh scope");
        int loads = 0;
        for (int alias = 0; alias < 12; alias++)
        {
            if (!scope.IsPrepared)
            {
                loads++;
                scope.Complete("path/to/Texture.PNG");
            }
            Require(scope.TileSheetPath == "path/to/Texture.PNG", "Scalar path retained");
        }
        Require(loads == 1 && !new TextureLoadScope().IsPrepared, "Only per-registration reuse");
        var keys = new List<string> { "first", "first", "last" };
        for (int i = 0; i < 12; i++)
            TextureLoadPlan.AppendDistinct(keys, new[] { "first", "owner", "last", "Owner" });
        Require(keys.SequenceEqual(new[] { "first", "first", "last", "owner", "Owner" }), "Stable keyword membership and existing entries");
        Console.WriteLine("AT texture loading regression tests passed");
    }
}
