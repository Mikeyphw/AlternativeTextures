using System;
using System.IO;
using System.Linq;
using AlternativeTextures.Framework.Utilities;

internal static class Program
{
    private static void Require(bool condition, string description)
    {
        if (!condition) throw new Exception(description);
    }

    private static void ThrowsIOException(Action action)
    {
        try { action(); }
        catch (IOException) { return; }
        throw new Exception("Expected IOException");
    }

    public static void Main()
    {
        RegistryTests.Run();
        RenderLookupTests.Run();
        AnimationStateTests.Run();
        TextureLoadTests.Run();
        string root = Path.Combine(Path.GetTempPath(), "at-path-tests-" + Guid.NewGuid());
        try
        {
            var directory = Directory.CreateDirectory(Path.Combine(root, "tExTuReS", "Nested", "Item"));
            foreach (var name in new[] { "Texture.JSON", "TEXTURE_10.PNG", "Texture_2.PnG", "texture_1.png", "texture_ignore.png", "other_1.png" })
                File.WriteAllText(Path.Combine(directory.FullName, name), "");
            Require(ContentPackPathIndex.FindTextureRoot(root).Name == "tExTuReS", "Root spelling");
            var index = new ContentPackPathIndex(directory);
            Require(index.FindFile("texture.json").Name == "Texture.JSON", "JSON spelling");
            Require(index.FindFile("texture.png") is null, "Missing singular");
            Require(index.GetSplitTextureNames().SequenceEqual(new[] { "texture_1.png", "Texture_2.PnG", "TEXTURE_10.PNG" }), "Numeric order and real casing");
            File.WriteAllText(Path.Combine(directory.FullName, "Texture.PNG"), "");
            Require(index.FindFile("texture.png") is null, "Snapshot");
            Require(new ContentPackPathIndex(directory).FindFile("texture.png").Name == "Texture.PNG", "Reload sees changes");
            if (!File.Exists(Path.Combine(directory.FullName, "texture.json")))
            {
                File.WriteAllText(Path.Combine(directory.FullName, "texture.json"), "");
                ThrowsIOException(() => new ContentPackPathIndex(directory).FindFile("texture.json"));
                File.WriteAllText(Path.Combine(directory.FullName, "TEXTURE_1.PNG"), "");
                ThrowsIOException(() => new ContentPackPathIndex(directory).GetSplitTextureNames());
                Directory.CreateDirectory(Path.Combine(root, "Textures"));
                ThrowsIOException(() => ContentPackPathIndex.FindTextureRoot(root));
            }
            Console.WriteLine("AT content pack path regression tests passed");
        }
        finally { Directory.Delete(root, true); }
    }
}
