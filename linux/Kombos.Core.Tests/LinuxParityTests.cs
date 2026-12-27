using Kombos.Data;
using Kombos.Localization;
using Kombos.Services;
using Kombos.Services.Lab;
using Xunit;

namespace Kombos.Core.Tests;
public sealed class LinuxParityTests
{
    [Fact]
    public void ExistingCatalogAndLocalizationAreReused()
    {
        Assert.Equal(8,Catalog.Categories.Count);
        Assert.NotEmpty(Catalog.Tools);
        Assert.NotEmpty(PromptLibrary.Items);
        Assert.All(Catalog.Tools,t=>Assert.True(UrlSafety.IsSafeWebUrl(t.Url)));
        Assert.Equal(4,Enum.GetValues<Lang>().Length);
        Assert.Equal(15,WorkflowTemplates.All.Count);
        Assert.Equal("http://127.0.0.1:11434/v1",LocalGatewayClient.Endpoint);
    }

    [Theory]
    [InlineData(Lang.EL,"el")]
    [InlineData(Lang.EN,"en")]
    [InlineData(Lang.FR,"fr")]
    [InlineData(Lang.DE,"de")]
    public void SpeechUsesFixedSystemExecutableAndStdin(Lang language,string voice)
    {
        var start=LinuxSpeechPlayback.StartInfo(language);
        Assert.Equal("/usr/bin/espeak-ng",start.FileName);
        Assert.False(start.UseShellExecute);
        Assert.True(start.RedirectStandardInput);
        Assert.True(start.RedirectStandardOutput);
        Assert.True(start.RedirectStandardError);
        Assert.Equal(new[]{"-b","1","-v",voice,"--stdin"},start.ArgumentList);
        Assert.Empty(start.StandardInputEncoding!.GetPreamble());
        Assert.True(LinuxSpeechPlayback.TryPrepare("**hello**; $(fixture)\n--help",out var plain));
        Assert.Equal("hello; $(fixture)\n--help",plain);
        Assert.False(LinuxSpeechPlayback.TryPrepare("x\0y",out _));
        Assert.False(LinuxSpeechPlayback.TryPrepare("###",out _));
        Assert.False(LinuxSpeechPlayback.TryPrepare(new string('x',16001),out _));
    }

    [Fact]
    public async Task SpeechRejectsInvalidAndPrecancelledRequestsWithoutLaunching()
    {
        using var cancelled=new CancellationTokenSource();
        cancelled.Cancel();
        Assert.Equal(LinuxSpeechPlayback.Outcome.Cancelled,
            await LinuxSpeechPlayback.SpeakAsync("fixture",Lang.EN,cancelled.Token));
        Assert.Equal(LinuxSpeechPlayback.Outcome.InvalidText,
            await LinuxSpeechPlayback.SpeakAsync("###",Lang.EN,default));
    }

    [Theory]
    [InlineData(false,false,"",false,true)]
    [InlineData(false,false,"  ",false,true)]
    [InlineData(true,false,"",false,false)]
    [InlineData(false,true,"",false,false)]
    [InlineData(false,false,"draft",false,false)]
    [InlineData(false,false,"",true,false)]
    public void NativeTrayProtectsDraftReplyAndActiveRequest(bool busy,bool unsaved,string draft,bool modal,bool expected)
        =>Assert.Equal(expected,LinuxTrayPolicy.CanChangeConversationOrExit(busy,unsaved,draft,modal));

    [Fact]
    public void ReplyNotificationAdmitsOnlySavedBackgroundOptInOnce()
    {
        var gate=new LinuxReplyNotifications();
        Assert.False(gate.Admit(1,false,false,true,false));
        Assert.False(gate.Admit(1,true,true,true,false));
        Assert.False(gate.Admit(1,true,false,false,false));
        Assert.False(gate.Admit(1,true,false,true,true));
        Assert.True(gate.Admit(1,true,false,true,false));
        Assert.False(gate.Admit(1,true,false,true,false));
        Assert.True(gate.Admit(2,true,false,true,false));
        Assert.False(gate.Admit(1,true,false,true,false));
    }

    [Theory]
    [InlineData(Lang.EL,"Η απάντησή σας είναι έτοιμη.")]
    [InlineData(Lang.EN,"Your reply is ready.")]
    [InlineData(Lang.FR,"Votre réponse est prête.")]
    [InlineData(Lang.DE,"Ihre Antwort ist bereit.")]
    public void ReplyNotificationUsesOnlyLocalizedFixedContent(Lang language,string message)
    {
        var info=LinuxReplyNotifications.StartInfo(language);
        Assert.Equal("/usr/bin/notify-send",info.FileName);
        Assert.False(info.UseShellExecute);
        Assert.Equal(new[]{"-a","Kombos","-i","kombos","-u","normal","--",language==Lang.EL?"Κόμβος":"Kombos",message},info.ArgumentList);
    }

    [Fact]
    public async Task DisabledOrCancelledNotificationsNeverLaunchPlatform()
    {
        var gate=new LinuxReplyNotifications();
        Assert.Equal(LinuxReplyNotifications.Outcome.Skipped,
            await gate.NotifyAsync(1,false,false,true,false,Lang.EN,default));
        using var cts=new CancellationTokenSource();cts.Cancel();
        Assert.Equal(LinuxReplyNotifications.Outcome.Skipped,
            await gate.NotifyAsync(2,true,false,true,false,Lang.EN,cts.Token));
    }

    [Fact]
    public void StrictLocalDiscoveryDistinguishesEmptyMalformedAndDuplicateModels()
    {
        Assert.Empty(LocalCapabilities.ParseStrictModels("""{"data":[]}"""));
        Assert.Equal(new[]{"model-a","model-b"},LocalCapabilities.ParseStrictModels(
            """{"data":[{"id":"model-a"},{"id":"model-a"},{"id":"model-b"}]}"""));
        Assert.Throws<System.Text.Json.JsonException>(()=>LocalCapabilities.ParseStrictModels("""{"error":"unavailable"}"""));
        Assert.Throws<System.Text.Json.JsonException>(()=>LocalCapabilities.ParseStrictModels("""{"data":[{"id":"invalid model"}]}"""));
    }

    [Fact]
    public async Task CancelledLocalEvaluationDoesNotPublishLateReply()
    {
        using var cts=new CancellationTokenSource();
        var published=new List<EvalResult>();
        Task<(string Reply,long In,long Out)> Late(string model,string prompt,CancellationToken ct)
        {
            cts.Cancel();
            return Task.FromResult(("late response",1L,1L));
        }
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>LinuxEvaluationSession.RunAsync(
            "fixture",new[]{"model-a"},true,cts.Token,published.Add,Late));
        Assert.Empty(published);
    }

    [Fact]
    public async Task LocalEvaluationUsesSamePromptAndRequiresApproval()
    {
        var calls=new List<string>();
        Task<(string Reply,long In,long Out)> Call(string model,string prompt,CancellationToken ct)
        {
            calls.Add(model+":"+prompt);
            return Task.FromResult(("synthetic response",2L,3L));
        }
        var models=new[]{"model-a","model-b"};
        Assert.Empty(await LinuxEvaluationSession.RunAsync("fixture",models,false,default,fixture:Call));
        Assert.Empty(calls);
        var results=await LinuxEvaluationSession.RunAsync("fixture",models,true,default,fixture:Call);
        Assert.Equal(new[]{"model-a:fixture","model-b:fixture"},calls);
        Assert.Equal(2,results.Count);
        Assert.All(results,result=>{Assert.True(result.Success);Assert.Equal(0,result.Rating);Assert.Equal(3L,result.OutputTokens);});
        results[0].Rating=4;
        var summary=Evaluation.Summarize(results);
        Assert.Equal(4d,summary.Single(x=>x.Provider=="model-a").AverageRating);
        Assert.Null(summary.Single(x=>x.Provider=="model-b").AverageRating);
        Assert.Contains(",4,\"synthetic response\"",Evaluation.ToCsv(results));
        Assert.Throws<ArgumentException>(()=>LinuxEvaluationSession.RunAsync("fixture",new[]{"model-a","model-a"},true,default,fixture:Call));
    }

    [Fact]
    public async Task LocalEvaluationBatchUsesSamePromptsAndBoundedCalls()
    {
        var calls=new List<string>();
        Task<(string Reply,long In,long Out)> Call(string model,string prompt,CancellationToken ct)
        {
            calls.Add(model+":"+prompt);return Task.FromResult(("reply",1L,2L));
        }
        var prompts=new[]{"first","second"};var models=new[]{"model-a","model-b"};
        Assert.Empty(await LinuxEvaluationSession.RunBatchAsync(prompts,models,false,default,fixture:Call));
        Assert.Empty(calls);
        var results=await LinuxEvaluationSession.RunBatchAsync(prompts,models,true,default,fixture:Call);
        Assert.Equal(new[]{"model-a:first","model-b:first","model-a:second","model-b:second"},calls);
        Assert.Equal(new[]{1,1,2,2},results.Select(r=>r.Prompt));
        Assert.Single(results.Select(r=>r.Workload).Distinct());
        Assert.All(Evaluation.Summarize(results),row=>Assert.Equal(2,row.Runs));
        Assert.Throws<ArgumentException>(()=>LinuxEvaluationSession.RunBatchAsync(Enumerable.Repeat("x",11).ToArray(),models,true,default,fixture:Call));
        Assert.Equal(4,calls.Count);
    }

    [Fact]
    public void MoveConversationPreservesOriginalUntilSaveAndRetainsOtherRows()
    {
        var first=new Kombos.Models.Conversation{Title="First",ProjectId="old"};
        var other=new Kombos.Models.Conversation{Title="Other",ProjectId="old"};
        var rows=new List<Kombos.Models.Conversation>{first,other};
        var next=LinuxConversationAdmission.MoveToProject(rows,first.Id,"new");
        Assert.Equal("old",first.ProjectId);
        Assert.Equal("new",next[0].ProjectId);
        Assert.Equal(first.Id,next[0].Id);
        Assert.Equal(first.History,next[0].History);
        Assert.Same(other,next[1]);
        Assert.Null(LinuxConversationAdmission.MoveToProject(next,first.Id,null)[0].ProjectId);
        Assert.Throws<ArgumentException>(()=>LinuxConversationAdmission.MoveToProject(rows,"missing",null));
    }

    [Fact]
    public void CorruptConversationPrimaryCannotReplaceHealthyBackup()
    {
        var root=Path.Combine(Path.GetTempPath(),"kombos-history-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var path=Path.Combine(root,"conversations.json");
            var good=new List<Kombos.Models.Conversation>{new(){Title="Recovered"}};
            LinuxConversationAdmission.Save(path,good);
            LinuxConversationAdmission.Save(path,good);
            var backup=File.ReadAllText(path+".bak");
            File.WriteAllText(path,"{broken");
            var recovered=LinuxConversationAdmission.Load(path);
            Assert.True(recovered.ReadOnly);
            Assert.Equal("Recovered",Assert.Single(recovered.Conversations).Title);
            Assert.Throws<InvalidDataException>(()=>LinuxConversationAdmission.Save(path,new()));
            Assert.False(LinuxConversationAdmission.TrySave(path,new()));
            Assert.Equal("{broken",File.ReadAllText(path));
            Assert.Equal(backup,File.ReadAllText(path+".bak"));
            File.Delete(path);
            Assert.False(LinuxConversationAdmission.Load(path).ReadOnly);
            Assert.Single(LinuxConversationAdmission.Load(path).Conversations);
        }
        finally{Directory.Delete(root,true);}
    }

    [Fact]
    public void ChatRefreshRetainsExplicitModelAndUnsentDraft()
    {
        var models=new[]{"model-a","model-b"};
        Assert.Equal("model-a",LinuxChatContinuity.SelectModel(models,""));
        Assert.Equal("model-b",LinuxChatContinuity.SelectModel(models,"model-b"));
        Assert.Null(LinuxChatContinuity.SelectModel(models,"unavailable"));
        Assert.Null(LinuxChatContinuity.SelectModel(Array.Empty<string>(),"model-a"));
        Assert.Equal("",LinuxChatContinuity.AfterSend("sent","sent"));
        Assert.Equal("next message",LinuxChatContinuity.AfterSend("next message","sent"));
    }

    [Theory]
    [InlineData(true,0)]
    [InlineData(false,1)]
    public async Task SharedWorkflowStopsAfterCheckpointStorageFailure(bool beforeCall,int expectedCalls)
    {
        var template=new Kombos.Services.Lab.WorkflowTemplate("fixture",1,"Fixture","Synthetic","general",
            Array.Empty<Kombos.Services.Lab.WorkflowInput>(),new[]{
                new Kombos.Services.Lab.WorkflowStep("one",Kombos.Services.Lab.StepKind.Ask,Array.Empty<string>(),new(){{"prompt","first"}}),
                new Kombos.Services.Lab.WorkflowStep("two",Kombos.Services.Lab.StepKind.Ask,Array.Empty<string>(),new(){{"prompt","second"}})});
        var run=new Kombos.Services.Lab.WorkflowRun();
        int calls=0;
        var context=new Kombos.Services.Lab.WorkflowContext{MaxProviderCalls=2,
            Ask=(_,_,_)=>{calls++;return Task.FromResult("reply");},
            Checkpoint=_=>{if(beforeCall||calls>0)throw new IOException("fixture storage failure");}};
        await Assert.ThrowsAsync<Kombos.Services.Lab.WorkflowCheckpointException>(()=>
            Kombos.Services.Lab.WorkflowEngine.RunAsync(template,run,context,false));
        Assert.Equal(expectedCalls,calls);
        Assert.Equal(1,run.ProviderCalls);
    }

    [Fact]
    public void EmptyProjectRemovalCannotOrphanConversations()
    {
        var occupied=new Kombos.Models.KombosProject{Name="Occupied"};
        var empty=new Kombos.Models.KombosProject{Name="Empty"};
        var projects=new List<Kombos.Models.KombosProject>{occupied,empty};
        var rows=new List<Kombos.Models.Conversation>{new(){ProjectId=occupied.Id}};
        Assert.Throws<InvalidOperationException>(()=>LinuxConversationAdmission.RemoveEmptyProject(projects,rows,occupied.Id));
        Assert.Same(occupied,Assert.Single(LinuxConversationAdmission.RemoveEmptyProject(projects,rows,empty.Id)));
        Assert.Equal(2,projects.Count);
        Assert.Throws<ArgumentException>(()=>LinuxConversationAdmission.RemoveEmptyProject(projects,rows,"missing"));
    }

    [Fact]
    public void ProjectCatalogRoundTripsAndCorruptionIsNotOverwritten()
    {
        var root=Path.Combine(Path.GetTempPath(),"kombos-project-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var project=new Kombos.Models.KombosProject {Name="Research",Instructions="Use local sources"};
            ProjectsListStore.SaveStrict(new(){project},root);
            var loaded=Assert.Single(ProjectsListStore.LoadStrict(root));
            Assert.Equal(project.Id,loaded.Id);
            Assert.Equal(project.Instructions,loaded.Instructions);
            Assert.Throws<InvalidDataException>(()=>ProjectsListStore.SaveStrict(new(){project,project},root));
            Assert.Single(ProjectsListStore.LoadStrict(root));
            var path=Path.Combine(root,"projects-list.json");
            File.WriteAllText(path,"{broken");
            Assert.Throws<System.Text.Json.JsonException>(()=>ProjectsListStore.SaveStrict(new(){project},root));
            Assert.Equal("{broken",File.ReadAllText(path));
        }
        finally{Directory.Delete(root,true);}
    }

    [Fact]
    public void ResearchScopeUsesOnlyLocalTextAndRetainsVerifiableEvidence()
    {
        var root=Path.Combine(Path.GetTempPath(),"kombos-research-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root,"notes.txt"),"synthetic needle");
            File.WriteAllText(Path.Combine(root,".hidden.txt"),"needle");
            File.WriteAllText(Path.Combine(root,"binary.exe"),"needle");
            Directory.CreateDirectory(Path.Combine(root,"kombos-output"));
            File.WriteAllText(Path.Combine(root,"kombos-output","generated.txt"),"needle");
            if(OperatingSystem.IsLinux())File.CreateSymbolicLink(Path.Combine(root,"link.txt"),Path.Combine(root,"notes.txt"));
            Assert.Equal(new[]{"notes.txt"},ResearchScope.Files(root,CancellationToken.None));
            var hit=Assert.Single(Retrieval.Search(root,ResearchScope.Files(root,CancellationToken.None),"needle"));
            Assert.Equal(CitationState.Verified,Retrieval.Verify(root,hit.Citation));
            var notebook=new EvidenceNotebook(Path.Combine(root,"evidence.json"));
            notebook.Add(root,"needle",hit.Citation,"local note");
            Assert.Single(notebook.Load());Assert.Contains("Verified",notebook.ExportMarkdown());
            File.WriteAllText(Path.Combine(root,"notes.txt"),"changed");
            Assert.Equal(CitationState.Changed,Retrieval.Verify(root,hit.Citation));
            notebook.Purge();Assert.Empty(notebook.Load());Assert.True(File.Exists(Path.Combine(root,"notes.txt")));
        }
        finally{Directory.Delete(root,true);}
    }

    [Fact]
    public async Task NativeWorkflowDryRunApprovalAndResumeUseTheSameEngine()
    {
        var root=Path.Combine(Path.GetTempPath(),"kombos-run-"+Guid.NewGuid().ToString("N"));
        var data=root+"-state";Directory.CreateDirectory(root);Directory.CreateDirectory(data);
        try
        {
            File.WriteAllText(Path.Combine(root,"notes.txt"),"synthetic needle");
            var template=WorkflowTemplates.All.Single(t=>t.Id=="document-search");
            var args=new Dictionary<string,string>{{"query","needle"}};
            var dry=await LinuxWorkflowSession.ExecuteAsync(template,root,args,"",0,true,false,null,_=>throw new Exception("Dry run requested write"),null,default,data);
            Assert.Contains(dry,r=>r.Status=="planned");
            Assert.False(Directory.Exists(Path.Combine(root,ProjectPaths.OutputFolder)));
            Assert.False(Directory.Exists(Path.Combine(data,"workflow-runs")));
            var refused=await LinuxWorkflowSession.ExecuteAsync(template,root,args,"",0,false,false,null,_=>false,null,default,data);
            Assert.Contains(refused,r=>r.Status=="not approved");
            Assert.False(Directory.Exists(Path.Combine(root,ProjectPaths.OutputFolder)));
            var done=await LinuxWorkflowSession.ExecuteAsync(template,root,args,"",0,false,false,null,_=>true,null,default,data);
            Assert.All(done,r=>Assert.Equal("ok",r.Status));
            Assert.Single(Directory.GetFiles(Path.Combine(root,ProjectPaths.OutputFolder)));
            var resumed=await LinuxWorkflowSession.ExecuteAsync(template,root,args,"",0,false,false,null,_=>throw new Exception("Repeated approved write"),null,default,data);
            Assert.Contains(resumed,r=>r.Status=="checkpoint");
            Assert.Single(Directory.GetFiles(Path.Combine(root,ProjectPaths.OutputFolder)));
            var first=Path.Combine(data,"workflow-runs",LinuxWorkflowSession.Identity(template,root,args,"")+".json");
            var second=Path.Combine(data,"workflow-runs",LinuxWorkflowSession.Identity(template,root,args,"other-model")+".json");
            File.Copy(first,second);
            var prior=File.ReadAllBytes(second);
            await Assert.ThrowsAsync<InvalidDataException>(()=>LinuxWorkflowSession.ExecuteAsync(template,root,args,"other-model",0,false,false,null,_=>throw new Exception("Mismatched checkpoint executed"),null,default,data));
            Assert.Equal(prior,File.ReadAllBytes(second));
            var output=Assert.Single(Directory.GetFiles(Path.Combine(root,ProjectPaths.OutputFolder)));
            File.WriteAllText(output,"changed by user");
            var changed=await LinuxWorkflowSession.ExecuteAsync(template,root,args,"",0,false,false,null,
                _=>throw new Exception("Must not repeat a checkpoint write"),null,default,data);
            Assert.Contains(changed,r=>r.Status=="failed"&&r.Output.Contains("missing or changed"));
            Assert.Equal("changed by user",File.ReadAllText(output));
            Assert.Single(Directory.GetFiles(Path.Combine(root,ProjectPaths.OutputFolder)));
            File.Delete(output);
            var missing=await LinuxWorkflowSession.ExecuteAsync(template,root,args,"",0,false,false,null,
                _=>throw new Exception("Must not recreate a checkpoint write"),null,default,data);
            Assert.Contains(missing,r=>r.Status=="failed");
            Assert.Empty(Directory.GetFiles(Path.Combine(root,ProjectPaths.OutputFolder)));
        }
        finally{Directory.Delete(root,true);Directory.Delete(data,true);}
    }

    [Fact]
    public void GraphDraftPersistsAsVersionedCustomTemplateWithoutChangingBuiltin()
    {
        var root=Path.Combine(Path.GetTempPath(),"kombos-graph-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var original=WorkflowTemplates.All.Single(t=>t.Id=="compare-lists");
            var draft=WorkflowGraphDraft.AddStep(original);
            var store=new WorkflowStore(root);
            var first=store.Save(WorkflowStore.ToJson(draft));
            Assert.Equal(original.Id+"-custom",first.Id);
            var second=store.Save(WorkflowStore.ToJson(first));
            Assert.Equal(first.Version+1,second.Version);
            Assert.Equal(2,store.Load().Count);
            Assert.Equal(4,original.Steps.Count);
            Assert.Equal(5,second.Steps.Count);
            Assert.Equal(WorkflowStore.ToJson(second),WorkflowStore.ToJson(store.Load().First()));
        }
        finally{Directory.Delete(root,true);}
    }

    [Fact]
    public void LinuxPathsRejectSymlinksAndBothTraversalSeparators()
    {
        if(!OperatingSystem.IsLinux())return;
        var root=Path.Combine(Path.GetTempPath(),"kombos-linux-"+Guid.NewGuid().ToString("N"));
        var outside=root+"-other";
        Directory.CreateDirectory(root);Directory.CreateDirectory(outside);
        try
        {
            File.WriteAllText(Path.Combine(outside,"secret.txt"),"fixture");
            Directory.CreateSymbolicLink(Path.Combine(root,"link"),outside);
            Assert.Throws<UnauthorizedAccessException>(()=>ProjectPaths.Resolve(root,"link/secret.txt"));
            Assert.Throws<UnauthorizedAccessException>(()=>ProjectPaths.Resolve(root,"../outside.txt"));
            Assert.Throws<UnauthorizedAccessException>(()=>ProjectPaths.Resolve(root,@"..\outside.txt"));
            File.WriteAllText(Path.Combine(root,"A.txt"),"needle first");
            File.WriteAllText(Path.Combine(root,"a.txt"),"needle second");
            var coverage=Retrieval.SearchWithCoverage(root,new[]{"A.txt","a.txt"},"needle");
            Assert.Equal(2,coverage.IndexedFiles);
            Assert.All(coverage.Hits,h=>Assert.Equal(CitationState.Verified,Retrieval.Verify(root,h.Citation)));
        }
        finally{Directory.Delete(root,true);Directory.Delete(outside,true);}
    }
}
