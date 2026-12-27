using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Kombos.Localization;

namespace Kombos.Services;

/// <summary>Optional Linux platform adapter. Only the installed system eSpeak NG
/// executable is admitted; no shell, downloaded model, cloud or file export.</summary>
internal static class LinuxSpeechPlayback
{
    internal const int MaxCharacters=16000;
    internal const string Executable="/usr/bin/espeak-ng";
    internal enum Outcome { Completed, Unavailable, InvalidText, Cancelled, Failed }
    internal static bool Available=>OperatingSystem.IsLinux()&&File.Exists(Executable);

    internal static string Voice(Lang language)=>language switch
    {
        Lang.EL=>"el",Lang.EN=>"en",Lang.FR=>"fr",Lang.DE=>"de",
        _=>throw new ArgumentOutOfRangeException(nameof(language))
    };

    internal static bool TryPrepare(string text,out string plain)
    {
        plain="";
        if(string.IsNullOrWhiteSpace(text)||text.Length>MaxCharacters||
            text.Any(c=>char.IsControl(c)&&c is not ('\n' or '\r' or '\t')))return false;
        plain=SpeechText.Plain(text).Trim();
        return plain.Length>0;
    }

    internal static ProcessStartInfo StartInfo(Lang language)
    {
        var info=new ProcessStartInfo(Executable)
        {
            UseShellExecute=false,RedirectStandardInput=true,
            RedirectStandardOutput=true,RedirectStandardError=true,
            StandardInputEncoding=new UTF8Encoding(false,true),
            CreateNoWindow=true
        };
        info.ArgumentList.Add("-b");info.ArgumentList.Add("1");
        info.ArgumentList.Add("-v");info.ArgumentList.Add(Voice(language));
        info.ArgumentList.Add("--stdin");
        return info;
    }

    internal static async Task<Outcome> SpeakAsync(string text,Lang language,CancellationToken ct)
    {
        if(ct.IsCancellationRequested)return Outcome.Cancelled;
        if(!TryPrepare(text,out var plain))return Outcome.InvalidText;
        if(!Available)return Outcome.Unavailable;
        using var limit=CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromMinutes(20));
        using var process=new Process{StartInfo=StartInfo(language)};
        bool started=false;
        void Stop()
        {
            if(!started)return;
            try{if(!process.HasExited)process.Kill(entireProcessTree:true);}
            catch(Exception ex) when(ex is InvalidOperationException or Win32Exception or NotSupportedException){}
        }
        try
        {
            limit.Token.ThrowIfCancellationRequested();
            if(!process.Start())return Outcome.Failed;
            started=true;
            using var registration=limit.Token.Register(Stop);
            // Reply text goes only through stdin: not process arguments, files or logs.
            // Drain output without retaining diagnostics that may contain private text.
            var output=process.StandardOutput.BaseStream.CopyToAsync(Stream.Null,limit.Token);
            var errors=process.StandardError.BaseStream.CopyToAsync(Stream.Null,limit.Token);
            async Task WriteAsync()
            {
                try{await process.StandardInput.WriteAsync(plain.AsMemory(),limit.Token);}
                finally{process.StandardInput.Close();}
            }
            await Task.WhenAll(WriteAsync(),output,errors,process.WaitForExitAsync(limit.Token));
            return limit.IsCancellationRequested?Outcome.Cancelled:
                process.ExitCode==0?Outcome.Completed:Outcome.Failed;
        }
        catch(OperationCanceledException){return Outcome.Cancelled;}
        catch(Exception ex) when(ex is IOException or Win32Exception or InvalidOperationException or UnauthorizedAccessException or EncoderFallbackException)
        {return limit.IsCancellationRequested?Outcome.Cancelled:Outcome.Failed;}
        finally
        {
            Stop();
            if(started)
            {
                try{await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(2));}
                catch(Exception ex) when(ex is TimeoutException or InvalidOperationException or Win32Exception){}
            }
        }
    }
}
