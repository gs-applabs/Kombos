using System;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using Xunit;

namespace Kombos.Tests;

public sealed class KombosIntroVisualTests
{
    [Theory]
    [InlineData(0,1920,1080,false)]
    [InlineData(249,1920,1080,false)]
    [InlineData(250,0,1080,false)]
    [InlineData(250,1920,0,false)]
    [InlineData(250,1920,1080,true)]
    public void PlaybackRequiresAdvancingVideoPosition(int milliseconds,int width,int height,bool expected) =>
        Assert.Equal(expected,IntroWindow.HasPlaybackProgress(TimeSpan.FromMilliseconds(milliseconds),width,height));

    [Fact]
    public void ActualIntroControlTreeRendersVerifiedPosterInFourLocales()
    {
        var retained=Environment.GetEnvironmentVariable("KOMBOS_R7_RENDER_DIR");
        var output=retained??Path.Combine(Path.GetTempPath(),"kombos-r7-review-"+Guid.NewGuid().ToString("N"));
        var poster=Environment.GetEnvironmentVariable("KOMBOS_R7_RENDER_POSTER")??Path.Combine(IntroWindow.Folder,"poster-clean.png");
        Directory.CreateDirectory(output);
        ExceptionDispatchInfo? failure=null;
        var thread=new Thread(()=>{
            try
            {
                foreach(var language in new[]{"greek","english","french","german"})
                foreach(int dpi in new[]{96,192})
                foreach(bool controls in new[]{false,true})
                    IntroWindow.CapturePosterReview(language,poster,Path.Combine(output,$"r7-{language}-{(controls?"controls":"poster")}-{dpi}.png"),dpi,controls);
            }
            catch(Exception ex){failure=ExceptionDispatchInfo.Capture(ex);}
        }){IsBackground=true};
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        try
        {
            Assert.True(thread.Join(TimeSpan.FromSeconds(60)),"Render review timed out.");
            failure?.Throw();
            Assert.Equal(16,Directory.GetFiles(output,"*.png").Length);
        }
        finally{if(retained is null&&!thread.IsAlive)Directory.Delete(output,true);}
    }
}
