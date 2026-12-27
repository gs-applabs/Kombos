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
            // Treat both separators as separators, including imported Windows project paths.
            var relative = relativePath.Trim().Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            if (string.IsNullOrEmpty(relative) || Path.IsPathRooted(relative) || relative.Contains(':') ||
                Array.Exists(relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                    part => part == ".." || part.EndsWith(' ') || part.EndsWith('.')))
                throw new UnauthorizedAccessException("Expected a relative project path without traversal or alternate streams.");
            var rootPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
            for (string? ancestor = rootPath; ancestor != null; ancestor = Path.GetDirectoryName(ancestor))
                RejectLink(ancestor);
            var rootFull = rootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var full = Path.GetFullPath(Path.Combine(rootFull, relative));
            // Με τον διαχωριστή στο τέλος της ρίζας ο αδελφός φάκελος "proj-secret" δεν περνά για "proj".
            if (!full.StartsWith(rootFull, comparison)) throw new UnauthorizedAccessException("Path is outside the project folder.");
            // Junction/symlink μέσα στο project που δείχνει έξω: δεν ακολουθείται.
            for (string? current = full;
                current != null && !string.Equals(current, rootPath, comparison) &&
                current.StartsWith(rootFull, comparison);
                current = Path.GetDirectoryName(current))
                RejectLink(current);
            return full;
        }

        // Do not use Exists: a dangling link can report false but still be a reparse point.
        // Missing paths are permitted for the existing explicitly approved output workflow.
        private static void RejectLink(string path)
        {
            try
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    throw new UnauthorizedAccessException("Links inside the project folder are not followed.");
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }
    }
}
