using System.ComponentModel;
using System.Diagnostics;
using Kombos.Localization;

namespace Kombos.Services;

/// <summary>One opt-in desktop notification attempt per completed chat request.
/// Never sends user content to the desktop notification service or a shell.</summary>
internal sealed class LinuxReplyNotifications
{
    internal const string Executable="/usr/bin/notify-send";
    internal enum Outcome { Skipped, Submitted, Unavailable, Failed }
    private long _lastAttempt;
    internal static bool Available=>OperatingSystem.IsLinux()&&File.Exists(Executable);

    // Monotonic request sequence is assigned only by the owning chat window.
    // Mark an eligible completion before invoking the platform, including failure:
    // a daemon may accept a notification even if its acknowledgement is lost.
    internal bool Admit(long request,bool enabled,bool inForeground,bool saved,bool closing)
    {
        if(request<=0||!enabled||inForeground||!saved||closing)return false;
        lock(this)
        {
            if(request<=_lastAttempt)return false;
            _lastAttempt=request;return true;
        }
    }

    internal static ProcessStartInfo StartInfo(Lang language)
    {
        string title=language==Lang.EL?"Κόμβος":"Kombos";
        string body=language switch
        {
            Lang.EL=>"Η απάντησή σας είναι έτοιμη.",
            Lang.EN=>"Your reply is ready.",
            Lang.FR=>"Votre réponse est prête.",
            Lang.DE=>"Ihre Antwort ist bereit.",
            _=>throw new ArgumentOutOfRangeException(nameof(language))
        };
        var info=new ProcessStartInfo(Executable)
        {
            UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardOutput=true,RedirectStandardError=true
        };
        foreach(var argument in new[]{"-a","Kombos","-i","kombos","-u","normal","--",title,body})
            info.ArgumentList.Add(argument);
        return info;
    }

    internal async Task<Outcome> NotifyAsync(long request,bool enabled,bool inForeground,bool saved,bool closing,Lang language,CancellationToken ct)
    {
        if(ct.IsCancellationRequested||!Admit(request,enabled,inForeground,saved,closing))return Outcome.Skipped;
        if(!Available)return Outcome.Unavailable;
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(5));
        using var process=new Process{StartInfo=StartInfo(language)};
        bool started=false;
        try
        {
            limit.Token.ThrowIfCancellationRequested();
            if(!process.Start())return Outcome.Failed;
            started=true;
            await Task.WhenAll(process.StandardOutput.BaseStream.CopyToAsync(Stream.Null,limit.Token),
                process.StandardError.BaseStream.CopyToAsync(Stream.Null,limit.Token),
                process.WaitForExitAsync(limit.Token));
            return process.ExitCode==0?Outcome.Submitted:Outcome.Failed;
        }
        catch(Exception ex) when(ex is IOException or Win32Exception or InvalidOperationException or UnauthorizedAccessException or OperationCanceledException)
        {return Outcome.Failed;}
        finally
        {
            if(started)
            {
                try{if(!process.HasExited)process.Kill(entireProcessTree:true);}
                catch(Exception ex) when(ex is Win32Exception or InvalidOperationException or NotSupportedException){}
            }
        }
    }
}
