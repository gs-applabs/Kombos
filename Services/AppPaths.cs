using System;
using System.IO;

namespace Kombos.Services
{
    /// <summary>Ο φάκελος δεδομένων της εφαρμογής: %AppData%\Kombos, εκτός αν οριστεί η μεταβλητή περιβάλλοντος
    /// KOMBOS_DATA_DIR (χρησιμοποιείται για απομονωμένες δοκιμές ώστε να μην αγγίζονται οι πραγματικές ρυθμίσεις).</summary>
    public static class AppPaths
    {
        public static string Root
        {
            get
            {
                var overrideDir = Environment.GetEnvironmentVariable("KOMBOS_DATA_DIR");
                if (OperatingSystem.IsLinux())
                {
                    var xdg = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
                    var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    var root = !string.IsNullOrWhiteSpace(overrideDir) ? overrideDir :
                        Path.Combine(!string.IsNullOrWhiteSpace(xdg) && Path.IsPathFullyQualified(xdg)
                            ? xdg : Path.Combine(home, ".local", "share"), "kombos");
                    if (!Path.IsPathFullyQualified(root)) throw new InvalidOperationException("Linux data path must be absolute.");
                    root = Path.GetFullPath(root);
                    Directory.CreateDirectory(root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
                    if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0 ||
                        (File.GetUnixFileMode(root) & (UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute |
                            UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute)) != 0)
                        throw new UnauthorizedAccessException("Kombos Linux data directory must be private and not a symbolic link.");
                    return root;
                }
                return !string.IsNullOrWhiteSpace(overrideDir)
                    ? overrideDir
                    : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Kombos");
            }
        }
    }
}
