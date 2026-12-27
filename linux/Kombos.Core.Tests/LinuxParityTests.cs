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
