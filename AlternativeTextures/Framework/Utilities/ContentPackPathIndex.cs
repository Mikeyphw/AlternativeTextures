using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace AlternativeTextures.Framework.Utilities
{
    // A fresh snapshot per folder per load/reload. Never rewrites content packs.
    internal sealed class ContentPackPathIndex
    {
        private readonly Dictionary<string, List<FileInfo>> files = new Dictionary<string, List<FileInfo>>(StringComparer.OrdinalIgnoreCase);
        private static readonly Regex Digits = new Regex(@"\d+", RegexOptions.CultureInvariant);

        internal ContentPackPathIndex(DirectoryInfo directory)
        {
            foreach (var file in directory.EnumerateFiles())
            {
                if (!files.TryGetValue(file.Name, out var matches))
                {
                    matches = new List<FileInfo>();
                    files.Add(file.Name, matches);
                }
                matches.Add(file);
            }
        }

        internal static DirectoryInfo FindTextureRoot(string packRoot)
        {
            var matches = new DirectoryInfo(packRoot).EnumerateDirectories()
                .Where(d => string.Equals(d.Name, "Textures", StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matches.Length == 0)
                throw new DirectoryNotFoundException("Missing Textures directory in " + packRoot);
            if (matches.Length != 1)
                throw new IOException("Ambiguous Textures directory (case collision) in " + packRoot);
            return matches[0];
        }

        internal FileInfo FindFile(string name)
        {
            if (!files.TryGetValue(name, out var matches))
                return null;
            if (matches.Count != 1)
                throw new IOException("Ambiguous content pack filename: " + string.Join(", ", matches.Select(f => f.FullName)));
            return matches[0];
        }

        internal string[] GetSplitTextureNames()
        {
            return files.Keys.Where(name => name.StartsWith("texture_", StringComparison.OrdinalIgnoreCase)
                    && name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                    && Digits.IsMatch(name))
                .Select(FindFile)
                .Select(file => new { file.Name, Order = int.Parse(Digits.Match(file.Name).Value, CultureInfo.InvariantCulture) })
                .OrderBy(file => file.Order)
                .ThenBy(file => file.Name, StringComparer.Ordinal)
                .Select(file => file.Name)
                .ToArray();
        }
    }
}
