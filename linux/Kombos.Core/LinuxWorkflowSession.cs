using System.Security.Cryptography;
using System.Text;
using Kombos.Services.Lab;

namespace Kombos.Services;

/// <summary>Local-only persisted run identity, using the existing workflow engine and JSON store.</summary>
internal sealed class LinuxWorkflowSession
{
    internal static string Identity(WorkflowTemplate template,string root,IReadOnlyDictionary<string,string> values,string model)
    {
        WorkflowEngine.CheckInputs(template,values);
        // Include the complete definition, inputs, folder, and provider identity; never reuse an unrelated result.
        var text=System.Text.Json.JsonSerializer.Serialize(new{definition=WorkflowStore.ToJson(template),root=Path.GetFullPath(root),
            inputs=values.OrderBy(x=>x.Key,StringComparer.Ordinal).ToArray(),model});
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
    }
    public static async Task<List<StepReport>> ExecuteAsync(WorkflowTemplate template,string root,
        Dictionary<string,string> inputs,string model,int cap,bool dryRun,bool fresh,
        Func<string,string,CancellationToken,Task<string>>? ask,Func<string,bool> approve,IProgress<StepReport>? progress,
        CancellationToken ct,string? dataRoot=null)
    {
        if(cap is <0 or >10)throw new ArgumentOutOfRangeException(nameof(cap));
        root=Path.GetFullPath(root);
        var files=ResearchScope.Files(root,ct);
        // Typed file inputs are restricted to the same explicit bounded local corpus.
        foreach(var input in template.Inputs.Where(i=>i.Type==InputType.ProjectFile))
        {
            if(!inputs.TryGetValue(input.Key,out var value))throw new ArgumentException("Missing project file.");
            var file=ProjectPaths.Resolve(root,value);
            if(!files.Contains(Path.GetRelativePath(root,file),StringComparer.Ordinal))throw new UnauthorizedAccessException("File outside eligible text scope.");
        }
        var id=Identity(template,root,inputs,model);
        // Persist the execution identity inside the checkpoint as well as in its filename.
        // A renamed/copied checkpoint must not replay a different project or model.
        var scopedInputs=new Dictionary<string,string>(inputs,StringComparer.Ordinal){{"$scope",id}};
        var run=new WorkflowRun{Inputs=scopedInputs};
        if(dryRun)return await WorkflowEngine.RunAsync(template,run,new WorkflowContext{
            ProjectRoot=root,ProjectFiles=files,MaxProviderCalls=cap,Progress=progress},true,ct);
        var storage=Path.GetFullPath(dataRoot??AppPaths.Root);
        var folder=ProjectPaths.Resolve(storage,"workflow-runs");
        Directory.CreateDirectory(folder);
        var lockPath=ProjectPaths.Resolve(folder,"execution.lock");
        using var gate=new FileStream(lockPath,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        var path=ProjectPaths.Resolve(folder,id+".json");
        if(!fresh&&File.Exists(path))
        {
            if(!LinuxFileType.IsRegular(path)||new FileInfo(path).Length>12*1024*1024)throw new InvalidDataException("Invalid checkpoint.");
            run=JsonFile.Load<WorkflowRun>(path)??throw new InvalidDataException("Missing checkpoint.");
            if(run.Inputs is null||run.Done is null||run.TemplateId!=template.Id||run.Version!=template.Version||
                run.ProviderCalls<0||run.ProviderCalls>10||run.Inputs.Count!=scopedInputs.Count||
                scopedInputs.Any(x=>!run.Inputs.TryGetValue(x.Key,out var value)||value!=x.Value)||
                run.Done.Any(x=>x.Value is null||x.Value.Output is null||x.Value.Signature is null||
                    !template.Steps.Any(step=>step.Id==x.Key)))
                throw new InvalidDataException("Checkpoint does not match the requested workflow.");
        }
        // Persist on the existing engine's checkpoint events, including charged provider attempts.
        return await WorkflowEngine.RunAsync(template,run,new WorkflowContext{
            ProjectRoot=root,ProjectFiles=files,MaxProviderCalls=cap,Ask=ask,ApproveWrite=approve,
            Progress=progress,Checkpoint=r=>JsonFile.Save(path,r)},false,ct);
    }
}
