using System;
using System.IO;

namespace Kombos.Services.Lab
{
    /// <summary>Η μία πύλη προς αρχεία του ενεργού project: τίποτα έξω από τη ρίζα του.</summary>
    internal static class ProjectPaths
    {
        public const string OutputFolder = "kombos-output";

        public static string Resolve(string root, string relativePath)
        {
            if (string.IsNullOrWhiteSpace(root)) throw new InvalidOperationException("No project folder.");
            var relative = relativePath.Trim();
            if (string.IsNullOrEmpty(relative) || Path.IsPathRooted(relative) || relative.Contains(':') ||
                Array.Exists(relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                    part => part == ".." || part.EndsWith(' ') || part.EndsWith('.')))
                throw new UnauthorizedAccessException("Expected a relative project path without traversal or alternate streams.");
            var rootPath = Path.GetFullPath(root);
            if ((Directory.Exists(rootPath) || File.Exists(rootPath)) &&
                (File.GetAttributes(rootPath) & FileAttributes.ReparsePoint) != 0)
                throw new UnauthorizedAccessException("Project root cannot be a link.");
            var rootFull = rootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var full = Path.GetFullPath(Path.Combine(rootFull, relative));
            // Με τον διαχωριστή στο τέλος της ρίζας ο αδελφός φάκελος "proj-secret" δεν περνά για "proj".
            if (!full.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase)) throw new UnauthorizedAccessException("Path is outside the project folder.");
            // Junction/symlink μέσα στο project που δείχνει έξω: δεν ακολουθείται.
            for (var current = full; current.Length >= rootFull.Length; current = Path.GetDirectoryName(current)!)
                if ((File.Exists(current) || Directory.Exists(current)) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    throw new UnauthorizedAccessException("Links inside the project folder are not followed.");
            return full;
        }
    }
}
