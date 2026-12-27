using System;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using Kombos.Services.Lab;
using Xunit;

namespace Kombos.Tests;

public sealed class WorkflowGraphVisualTests
{
    [Fact]
    public void ActualWorkflowGraphRendersExistingNodesAndOutputContractsInBothThemes()
    {
        var retained=Environment.GetEnvironmentVariable("KOMBOS_WORKFLOW_RENDER_DIR");
        var output=retained??Path.Combine(Path.GetTempPath(),"kombos-graph-review-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        ExceptionDispatchInfo? failure=null;
        var thread=new Thread(()=>{
            try
            {
                foreach(var template in WorkflowTemplates.All.Where(t=>t.Id is "compare-lists" or "safe-backup"))
                foreach(var theme in new[]{"Light","Dark"})
                foreach(int dpi in new[]{96,192})
                    WorkflowGraphEditor.CaptureReview(template,theme,Path.Combine(output,$"{template.Id}-{theme}-{dpi}.png"),dpi);
            }
            catch(Exception ex){failure=ExceptionDispatchInfo.Capture(ex);}
        }){IsBackground=true};
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        try
        {
            Assert.True(thread.Join(TimeSpan.FromSeconds(90)),"Workflow visual review timed out.");
            failure?.Throw();
            Assert.Equal(8,Directory.GetFiles(output,"*.png").Length);
        }
        finally{if(retained is null&&!thread.IsAlive)Directory.Delete(output,true);}
    }
}
