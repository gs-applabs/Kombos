using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;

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
            var rootPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
            for (string? ancestor = rootPath; ancestor != null; ancestor = Path.GetDirectoryName(ancestor))
                RejectLink(ancestor);
            var rootFull = rootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var full = Path.GetFullPath(Path.Combine(rootFull, relative));
            // Με τον διαχωριστή στο τέλος της ρίζας ο αδελφός φάκελος "proj-secret" δεν περνά για "proj".
            if (!full.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase)) throw new UnauthorizedAccessException("Path is outside the project folder.");
            // Junction/symlink μέσα στο project που δείχνει έξω: δεν ακολουθείται.
            for (string? current = full;
                current != null && !string.Equals(current, rootPath, StringComparison.OrdinalIgnoreCase) &&
                current.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase);
                current = Path.GetDirectoryName(current))
                RejectLink(current);
            return full;
        }

        internal static bool IsOutputPath(string relative)
        {
            var first=relative.Replace('\\','/').Split('/')[0];
            return string.Equals(first,OutputFolder,StringComparison.OrdinalIgnoreCase);
        }

        // Common admission for text imported into conversations and workflows.
        // Generated output remains available through explicit output actions,
        // not an implicit re-import through the project index.
        internal static string ResolveIndexedFile(string root,IEnumerable<string> indexedFiles,string relative)
        {
            var path=Resolve(root,relative);
            var key=Path.GetRelativePath(root,path).Replace('\\','/');
            if(IsOutputPath(key)||!indexedFiles.Any(file=>string.Equals(file.Replace('\\','/'),key,StringComparison.OrdinalIgnoreCase)))
                throw new UnauthorizedAccessException("File is outside the selected project index.");
            var attributes=File.GetAttributes(path);
            if((attributes&(FileAttributes.Directory|FileAttributes.ReparsePoint))!=0)
                throw new UnauthorizedAccessException("Expected an indexed regular file.");
            return path;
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
