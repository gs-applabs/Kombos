using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Kombos;

// Optional introduction offered on the last page of setup ("--installer-intro <language>"), as in Opsis;
// the native player follows the one in GearWin. It loads no library or settings and has no network access.
// Skippable (button / Esc), gone after 22 s at the latest, and no failure here can block the setup.
internal sealed class IntroWindow:Window
{
    // Process exit codes, so a setup test can tell real playback from a fallback.
    internal const int Played=0,PosterFallback=3,Rejected=4;
    internal const string VideoSha256="b3d2f94a1b55b5abb8368f569e470a150dc93c571fa971c6d468e315904f24d4";
    internal const string PosterSha256="36843cd7bd5f52a2965865195b4f3875674cd4912cda80d42c98d10723747bfc";
    private readonly StackPanel _audio=new(){Orientation=Orientation.Horizontal,Visibility=Visibility.Collapsed,Background=SystemColors.WindowBrush};
    private readonly CheckBox _mute=new();
    private readonly Slider _volume=new(){Minimum=0,Maximum=1,Value=.72,Width=90};
    private bool _started;
    internal static string Folder=>Path.Combine(AppContext.BaseDirectory,"Assets","intro");
    private readonly DispatcherTimer _deadline=new(){Interval=TimeSpan.FromSeconds(22)};
    private readonly DispatcherTimer _fallback=new(){Interval=TimeSpan.FromSeconds(5)};
    private readonly DispatcherTimer _playbackProbe=new(){Interval=TimeSpan.FromMilliseconds(100)};
    private readonly Grid _root;
    private readonly Image _poster=new(){Stretch=Stretch.Uniform};
    // Created only after the still is on screen: without Windows Media Player (N editions) a MediaElement fails at once.
    private MediaElement? _media;
    private FileStream? _videoLock;
    private bool _closed,_posterOnly;

    private readonly bool _reportProcessExit;
    internal int Outcome { get; private set; } = Rejected;
    internal static bool HasPlaybackProgress(TimeSpan position,int width,int height) => position >= TimeSpan.FromMilliseconds(250) && width>0 && height>0;
    private void ReportOutcome(int result,string reason="unspecified")
    {
        Outcome=result;
        if(_reportProcessExit)
        {
            Environment.ExitCode=result;
            try { Console.Error.WriteLine($"Kombos intro outcome={result}; reason={reason}"); } catch { }
        }
    }
    internal IntroWindow(string? language,bool reportProcessExit=true)
    {
        _reportProcessExit=reportProcessExit;
        ReportOutcome(Rejected,"startup-pending");
        language=language?.ToLowerInvariant();
        string T(string el,string en,string fr,string de)=>language switch{"greek"=>el,"french"=>fr,"german"=>de,_=>en};
        Title=T("Κόμβος","Kombos","Kombos","Kombos")+" · GS App Labs";
        WindowStartupLocation=WindowStartupLocation.CenterScreen;Topmost=true;ResizeMode=ResizeMode.NoResize;
        SizeToContent=SizeToContent.WidthAndHeight;Background=new SolidColorBrush(Color.FromRgb(5,8,19));
        var area=SystemParameters.WorkArea;
        double width=Math.Max(1,Math.Min(1280,Math.Min(area.Width-48,(area.Height-80)*16/9)));
        _root=new Grid{Width=width,Height=width*9/16};
        _root.Children.Add(_poster);
        var skip=new Button{Content=T("Παράλειψη","Skip","Passer","Überspringen")+" ⏵",HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,
            Margin=new Thickness(0,_root.Height*.03,width*.02,0),Padding=new Thickness(14,7,14,7),FontSize=14,Cursor=Cursors.Hand,
            Background=new SolidColorBrush(Color.FromRgb(0x10,0x1B,0x30)),Foreground=new SolidColorBrush(Color.FromRgb(0xEE,0xF6,0xFF)),BorderBrush=new SolidColorBrush(Color.FromRgb(0x79,0x96,0xB6))};
        System.Windows.Automation.AutomationProperties.SetName(skip,T("Παράλειψη","Skip","Passer","Überspringen"));
        skip.Click+=(_,_)=>Finish();
        _mute.Content=T("Σίγαση","Mute","Muet","Stumm");
        System.Windows.Automation.AutomationProperties.SetName(_volume,T("Ένταση","Volume","Volume","Lautstärke"));
        _audio.Children.Add(_mute);_audio.Children.Add(_volume);
        _audio.HorizontalAlignment=HorizontalAlignment.Left;_audio.VerticalAlignment=VerticalAlignment.Top;
        _audio.Margin=new Thickness(8);
        _mute.Checked+=(_,_)=>UpdateAudio();_mute.Unchecked+=(_,_)=>UpdateAudio();
        _volume.ValueChanged+=(_,_)=>UpdateAudio();
        _root.Children.Add(_audio);
        _root.Children.Add(skip);
        Content=_root;
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){e.Handled=true;Finish();}};
        _deadline.Tick+=(_,_)=>Finish();
        _fallback.Tick+=(_,_)=>{_fallback.Stop();if(_posterOnly)Finish();else ShowPosterOnly("decoder-progress-timeout");};
        _playbackProbe.Tick+=(_,_)=>{
            if(_closed||_posterOnly||_media is null){_playbackProbe.Stop();return;}
            try
            {
                if(!HasPlaybackProgress(_media.Position,_media.NaturalVideoWidth,_media.NaturalVideoHeight))return;
                ReportOutcome(Played,"video-position-advanced");_fallback.Stop();_playbackProbe.Stop();
            }
            catch(Exception ex){ShowPosterOnly("position-probe:"+ex.GetType().Name+":"+ex.HResult);}
        };
        ContentRendered+=async (_,_)=>{if(_started)return;_started=true;Activate();skip.Focus();await StartAsync();};
        Closed+=(_,_)=>{_closed=true;_deadline.Stop();_fallback.Stop();_playbackProbe.Stop();_media?.Close();_videoLock?.Dispose();_videoLock=null;};
    }

    private void UpdateAudio(){if(_media is not null){_media.Volume=_volume.Value;_media.IsMuted=_mute.IsChecked==true;}}
    private void Finish()
    {
        if(_closed)return;
        _closed=true;
        Dispatcher.BeginInvoke(Close);
    }

    private void ShowPosterOnly(string reason)
    {
        if(_closed||_posterOnly)return;
        _posterOnly=true;ReportOutcome(_poster.Source is null?Rejected:PosterFallback,reason);_fallback.Stop();_playbackProbe.Stop();_audio.Visibility=Visibility.Collapsed;
        if(_media is not null){try{_media.Close();}catch{} _media.Visibility=Visibility.Collapsed;}
        if(_poster.Source is null){Finish();return;}
        _fallback.Interval=TimeSpan.FromSeconds(3);_fallback.Start();
    }

    private bool LoadVerifiedPoster(string path)
    {
        using var still=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(still.Length>2*1024*1024||!Convert.ToHexString(SHA256.HashData(still)).Equals(PosterSha256,StringComparison.OrdinalIgnoreCase))return false;
        still.Position=0;var poster=new BitmapImage();
        poster.BeginInit();poster.CacheOption=BitmapCacheOption.OnLoad;poster.StreamSource=still;poster.DecodePixelWidth=1280;poster.EndInit();
        _poster.Source=poster;return true;
    }

    // Render-only evidence from the actual control tree and verified poster.
    // No Show(), decoder, timer, settings or network. Audio controls are shown as a review state.
    internal static void CapturePosterReview(string language,string posterPath,string output,int dpi,bool controls)
    {
        if(dpi is not (96 or 192))throw new ArgumentOutOfRangeException(nameof(dpi));
        var window=new IntroWindow(language,reportProcessExit:false);
        try
        {
            if(!window.LoadVerifiedPoster(posterPath))throw new InvalidDataException("Review poster hash mismatch.");
            window._root.Width=800;window._root.Height=450;
            window._audio.Visibility=controls?Visibility.Visible:Visibility.Collapsed;
            window._root.Measure(new Size(800,450));window._root.Arrange(new Rect(0,0,800,450));window._root.UpdateLayout();
            var skip=(Button)window._root.Children[window._root.Children.Count-1];
            string expected=language switch{"greek"=>"Παράλειψη","french"=>"Passer","german"=>"Überspringen",_=>"Skip"};
            if(System.Windows.Automation.AutomationProperties.GetName(skip)!=expected||skip.ActualWidth<=0||skip.ActualHeight<=0)
                throw new InvalidOperationException("Review skip layout/name mismatch.");
            if(controls&&(window._audio.ActualWidth<=0||window._volume.ActualWidth<=0||
                string.IsNullOrWhiteSpace(System.Windows.Automation.AutomationProperties.GetName(window._volume))))
                throw new InvalidOperationException("Review audio layout/name mismatch.");
            if(controls)
            {
                var a=new Rect(window._audio.TranslatePoint(new Point(0,0),window._root),window._audio.RenderSize);
                var b=new Rect(skip.TranslatePoint(new Point(0,0),window._root),skip.RenderSize);
                if(a.IntersectsWith(b))throw new InvalidOperationException("Review controls overlap.");
            }
            int width=800*dpi/96,height=450*dpi/96;
            var bitmap=new RenderTargetBitmap(width,height,dpi,dpi,PixelFormats.Pbgra32);
            bitmap.Render(window._root);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream=File.Create(output);encoder.Save(stream);
        }
        finally{window.Close();}
    }

    private async Task StartAsync()
    {
        if(_closed)return;
        _deadline.Start();
        try
        {
            if(!LoadVerifiedPoster(Path.Combine(Folder,"poster-clean.png"))){ReportOutcome(Rejected,"poster-integrity");Finish();return;}
            if(!SystemParameters.ClientAreaAnimation||SystemParameters.HighContrast){ShowPosterOnly(SystemParameters.HighContrast?"high-contrast":"reduced-motion");return;}
            var video=Path.Combine(Folder,"intro.mp4");
            // Verified and played through the same locked file: only the approved bytes reach the decoder.
            var file=new FileStream(video,FileMode.Open,FileAccess.Read,FileShare.Read);
            _videoLock=file;
            if(file.Length>16*1024*1024){ReportOutcome(Rejected,"video-size");Finish();return;}
            var hash=await Task.Run(()=>Convert.ToHexString(SHA256.HashData(file)));
            if(_closed)return;
            if(!hash.Equals(VideoSha256,StringComparison.OrdinalIgnoreCase)){ReportOutcome(Rejected,"video-integrity");Finish();return;}
            // Reduced motion: the still only.
            if(!SystemParameters.ClientAreaAnimation||SystemParameters.HighContrast){ShowPosterOnly(SystemParameters.HighContrast?"high-contrast":"reduced-motion");return;}
            _fallback.Start(); // bounds the start of the decoder, not the playback
            var media=new MediaElement{LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Close,Stretch=Stretch.Uniform,Volume=.72,Opacity=0};
            _media=media;UpdateAudio();
            media.MediaOpened+=(_,_)=>{if(!_closed&&!_posterOnly){media.Opacity=1;_audio.Visibility=Visibility.Visible;_playbackProbe.Start();}};
            media.MediaEnded+=(_,_)=>Finish();
            media.MediaFailed+=(_,e)=>ShowPosterOnly("media-failed:"+e.ErrorException?.GetType().Name+":"+e.ErrorException?.HResult);
            _root.Children.Insert(1,media); // under the skip button
            media.Source=new Uri(video,UriKind.Absolute);
            media.Play();
        }
        catch(Exception ex){ShowPosterOnly("startup:"+ex.GetType().Name+":"+ex.HResult);}
    }
}
