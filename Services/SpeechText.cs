using System.Text.RegularExpressions;

namespace Kombos.Services;

/// <summary>Common plain speech preparation. Platform engines remain separate.</summary>
internal static class SpeechText
{
    private static readonly Regex MarkdownNoise=new(@"[*_`#]+|~~",RegexOptions.Compiled);
    internal static string Plain(string text)=>MarkdownNoise.Replace(text,"");
}
