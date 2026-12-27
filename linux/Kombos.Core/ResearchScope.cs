using Kombos.Services.Lab;

namespace Kombos.Services;

internal static class ResearchScope
{
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {".txt",".md",".csv",".json",".xml",".yaml",".yml",".log",".cs",".py",".js",".ts",".html",".css",".sql",".ini",".rst",".tex"};
    public static List<string> Files(string root,CancellationToken ct)
    {
        if(!Path.IsPathFullyQualified(root)||!Directory.Exists(root))throw new IOException("Project directory unavailable.");
        root=Path.GetFullPath(root);
        _=ProjectPaths.Resolve(root,"__kombos_scope_probe__");
        var files=new List<string>();
        var options=new EnumerationOptions {RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint|FileAttributes.Hidden|FileAttributes.System,
            IgnoreInaccessible=true,MaxRecursionDepth=8};
        int examined=0;
        foreach(var file in Directory.EnumerateFiles(root,"*",options))
        {
            ct.ThrowIfCancellationRequested();
            if(++examined>10000)throw new IOException("Project enumeration limit exceeded. Select a smaller folder.");
            var rel=Path.GetRelativePath(root,file);
            if(rel.Split(Path.DirectorySeparatorChar).Any(p=>p.StartsWith('.')||p==ProjectPaths.OutputFolder)||!Extensions.Contains(Path.GetExtension(file)))continue;
            try
            {
                if(ProjectPaths.Resolve(root,rel)!=file||!LinuxFileType.IsRegular(file))continue;
                if(new FileInfo(file).Length>Retrieval.MaxFileBytes)continue;
                files.Add(rel);
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or ArgumentException){continue;}
            if(files.Count>2000)throw new IOException("Too many eligible text files. Select a smaller folder.");
        }
        return files.OrderBy(f=>f,StringComparer.Ordinal).ToList();
    }
}
