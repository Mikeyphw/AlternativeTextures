using System;
using System.Collections.Generic;

namespace AlternativeTextures.Framework.Utilities
{
    // One scope per folder or API invocation; nothing is retained across registrations.
    internal sealed class TextureLoadScope
    {
        public bool IsPrepared { get; private set; }
        public string TileSheetPath { get; private set; }

        public void Complete(string path)
        {
            TileSheetPath = path;
            IsPrepared = true;
        }
    }

    internal sealed class TextureLoadPlan
    {
        // Color is four bytes. A single larger slice is unavoidable.
        internal const int MaxScratchPixels = 1024 * 1024;
        public int Width { get; }
        public int SliceHeight { get; }
        public int Variations { get; }
        public int PixelsPerSlice { get; }
        public int BatchSlices { get; }

        private TextureLoadPlan(int width, int height, int variations, int pixels)
        {
            Width = width;
            SliceHeight = height;
            Variations = variations;
            PixelsPerSlice = pixels;
            BatchSlices = Math.Min(variations, Math.Max(1, MaxScratchPixels / pixels));
        }

        public static bool TryCreate(int width, int sliceHeight, int sourceHeight, int variations, out TextureLoadPlan plan)
        {
            plan = null;
            if (width <= 0 || sliceHeight <= 0 || sourceHeight <= 0 || variations <= 0
                || (long)sliceHeight * variations > sourceHeight
                || (long)width * sliceHeight > int.MaxValue)
                return false;

            plan = new TextureLoadPlan(width, sliceHeight, variations, width * sliceHeight);
            return true;
        }

        public static void AppendDistinct(List<string> destination, IEnumerable<string> values)
        {
            foreach (var value in values)
                if (!destination.Contains(value))
                    destination.Add(value);
        }

        // The returned list owns all slices until the caller publishes them. On
        // transfer failure, release each newly created slice, never the source.
        public List<TTexture> Materialize<TPixel, TTexture>(int batch,
            Action<int, int, TPixel[], int> read, Func<TTexture> create,
            Action<TTexture, TPixel[], int, int> upload, Action<TTexture> dispose)
        {
            if (batch <= 0 || batch > BatchSlices)
                throw new ArgumentOutOfRangeException(nameof(batch));

            var staged = new List<TTexture>(Variations);
            var pixels = new TPixel[checked(batch * PixelsPerSlice)];
            try
            {
                for (int start = 0; start < Variations;)
                {
                    int count = Math.Min(batch, Variations - start);
                    read(start * SliceHeight, count * SliceHeight, pixels, count * PixelsPerSlice);
                    for (int offset = 0; offset < count; offset++)
                    {
                        var texture = create();
                        staged.Add(texture);
                        upload(texture, pixels, offset * PixelsPerSlice, PixelsPerSlice);
                    }
                    start += count;
                }
                return staged;
            }
            catch
            {
                foreach (var texture in staged)
                {
                    try { dispose(texture); }
                    catch { /* Preserve the original transfer failure and clean up remaining slices. */ }
                }
                throw;
            }
        }
    }
}
