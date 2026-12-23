using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

using Kombos.Plugins;
using Kombos.Services;

using Xunit;

namespace Kombos.Tests
{
    /// <summary>Φόρτωση plugin: μόνο εγκεκριμένα αρχεία, σωστή εύρεση της κλάσης, και scaffold που χτίζεται.</summary>
    public class PluginLoadingTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "kombos-tests-" + Guid.NewGuid().ToString("N"));
        public PluginLoadingTests() => Directory.CreateDirectory(_root);
        // Τα φορτωμένα .dll μένουν κλειδωμένα μέχρι να τελειώσει η διεργασία: καθαρισμός best-effort.
        public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

        private sealed class Host : IKombosHost
        {
            public readonly List<string> Messages = new();
            public void RegisterTool(Kombos.Models.ToolItem tool) { }
            public void RegisterSlashCommand(string command, Func<string, System.Threading.Tasks.Task<string>> handler) { }
            public void Log(string message) => Messages.Add(message);
        }

        private static string Bundled(string name) =>
            Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "PluginsBundled", name), "*.dll").Single();

        [Fact]
        public void PluginIsFoundEvenWhenALibraryAndAHostCopySortFirst()
        {
            var dir = Path.Combine(_root, "plugins", "Mine");
            Directory.CreateDirectory(dir);
            File.Copy(typeof(Xunit.Assert).Assembly.Location, Path.Combine(dir, "AAA.Library.dll"));
            File.Copy(typeof(IKombosPlugin).Assembly.Location, Path.Combine(dir, "Kombos.dll"));
            File.Copy(Bundled("Weather"), Path.Combine(dir, "KombosWeather.dll"));
            var host = new Host();

            var loaded = PluginLoader.LoadAll(Path.Combine(_root, "plugins"), host, new HashSet<string>(),
                _ => true, new PluginAllowListStore(Path.Combine(_root, "allow.json")));

            Assert.True(loaded.Count == 1, string.Join(" | ", host.Messages));
        }

        [Fact]
        public void DepsFileCannotRedirectALoadOutsideTheApprovedFiles()
        {
            var dir = Path.Combine(_root, "redirect");
            var hidden = Path.Combine(dir, "runtimes", "win", "lib", "net11.0");
            Directory.CreateDirectory(hidden);
            var main = Path.Combine(dir, "Main.dll");
            File.Copy(Bundled("Weather"), main);
            File.Copy(typeof(Xunit.Assert).Assembly.Location, Path.Combine(hidden, "Hidden.dll"));
            File.WriteAllText(Path.Combine(dir, "Main.deps.json"), """
            {"runtimeTarget":{"name":".NETCoreApp,Version=v11.0"},
             "targets":{".NETCoreApp,Version=v11.0":{
               "Main/1.0.0":{"runtime":{"Main.dll":{}}},
               "Hidden/1.0.0":{"runtimeTargets":{"runtimes/win/lib/net11.0/Hidden.dll":{"rid":"win","assetType":"runtime"}}}}},
             "libraries":{"Main/1.0.0":{"type":"project","serviceable":false,"sha512":""},
                          "Hidden/1.0.0":{"type":"project","serviceable":false,"sha512":""}}}
            """);

            // Προϋπόθεση του test: ο resolver του .NET πράγματι δείχνει στο κρυμμένο αρχείο.
            var raw = new System.Runtime.Loader.AssemblyDependencyResolver(main).ResolveAssemblyToPath(new AssemblyName("Hidden"));
            Assert.Equal(Path.Combine(hidden, "Hidden.dll"), raw, ignoreCase: true);

            var context = new PluginLoadContext("redirect", main);
            Assert.Null(context.ResolveDependency(new AssemblyName("Hidden")));
            context.Unload();
        }

        [Fact]
        public void ScaffoldReferencesTheLibraryAndEscapesTheName()
        {
            var project = PluginScaffolder.Scaffold("My \"best\" & plugin", @"C:\Apps & Tools\Kombos\Kombos.exe", _root);

            var csproj = System.Xml.Linq.XDocument.Load(Directory.GetFiles(project, "*.csproj").Single());
            Assert.Equal(@"C:\Apps & Tools\Kombos\Kombos.dll", csproj.Descendants("HintPath").Single().Value);
            var code = File.ReadAllText(Directory.GetFiles(project, "*.cs").Single());
            Assert.Contains("public string Name => \"My \\u0022best\\u0022 \\u0026 plugin\";", code);
        }
    }
}
