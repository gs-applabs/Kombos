using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;

namespace Kombos.Services
{
    // One foreground-only command owner. No native registration, keyboard
    // hook, simulation, availability probe or arbitrary chord assignment.
    internal static class ForegroundCommands
    {
        internal const string NewChat="kombos.chat.new",Settings="kombos.settings.behavior",
            Palette="kombos.palette.open",Focus="kombos.focus.toggle",Anywhere="kombos.anywhere.open";
        internal sealed record Binding(string Id,Key Key,ModifierKeys Modifiers,string Display);
        internal static IReadOnlyList<Binding> Bindings { get; }=Array.AsReadOnly(new[]
        {
            new Binding(NewChat,Key.N,ModifierKeys.Control,"Ctrl+N"),
            new Binding(Settings,Key.OemComma,ModifierKeys.Control,"Ctrl+,"),
            new Binding(Palette,Key.K,ModifierKeys.Control,"Ctrl+K"),
            new Binding(Focus,Key.F11,ModifierKeys.None,"F11")
        });
        internal static string? Match(Key key,ModifierKeys modifiers,bool active,bool repeat,IReadOnlyCollection<string>? disabled)
        {
            if(!active||repeat)return null;
            return Bindings.FirstOrDefault(b=>b.Key==key&&b.Modifiers==modifiers&&
                !(disabled?.Contains(b.Id)??false))?.Id;
        }
        internal static bool IsManaged(Key key,ModifierKeys modifiers)=>Bindings.Any(b=>b.Key==key&&b.Modifiers==modifiers);
        internal static List<string> Normalize(IEnumerable<string>? disabled)=>
            (disabled??Array.Empty<string>()).Where(id=>Bindings.Any(b=>b.Id==id)).Distinct(StringComparer.Ordinal).ToList();
        internal static string Display(string id,IReadOnlyCollection<string>? disabled)=>
            disabled?.Contains(id)==true?"":Bindings.FirstOrDefault(b=>b.Id==id)?.Display??"";
    }
}
