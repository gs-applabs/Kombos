using System.Text.Json;
using Kombos.Models;

namespace Kombos.Services;

/// <summary>Strict admission for the existing conversation format. A corrupt primary
/// is never rotated over the last good backup by the Linux host.</summary>
internal static class LinuxConversationAdmission
{
    internal sealed record Snapshot(List<Conversation> Conversations,bool ReadOnly);
    private static List<Conversation>? Read(string path)
    {
        try
        {
            var rows=JsonSerializer.Deserialize<List<Conversation>>(File.ReadAllText(path))
                ??throw new InvalidDataException("Null conversation catalog.");
            Validate(rows);return rows;
        }
        catch(FileNotFoundException){return null;}
        catch(DirectoryNotFoundException){return null;}
    }
    private static void Validate(List<Conversation> rows)
    {
        var ids=new HashSet<string>(StringComparer.Ordinal);
        foreach(var c in rows)
            if(c==null||string.IsNullOrWhiteSpace(c.Id)||!ids.Add(c.Id)||c.Title==null||
                c.History==null||c.History.Any(t=>t==null||t.Role==null||t.Content==null))
                throw new InvalidDataException("Invalid conversation catalog.");
    }
    private static bool Recoverable(Exception ex)=>ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException;
    internal static Snapshot Load(string path)
    {
        try
        {
            var primary=Read(path);
            if(primary!=null)return new(primary,false);
            var backup=Read(path+".bak");
            return new(backup??new(),false);
        }
        catch(Exception ex) when(Recoverable(ex))
        {
            try{return new(Read(path+".bak")??new(),true);}
            catch(Exception backupError) when(Recoverable(backupError)){return new(new(),true);}
        }
    }
    // Prepare a new snapshot without mutating the live conversation or its history.
    internal static List<Conversation> MoveToProject(List<Conversation> rows,string conversationId,string? projectId)
    {
        Validate(rows);
        if(!rows.Any(c=>c.Id==conversationId))throw new ArgumentException("Conversation not found.");
        return rows.Select(c=>c.Id!=conversationId?c:new Conversation
        {
            Id=c.Id,Title=c.Title,History=c.History,UpdatedAtUtc=c.UpdatedAtUtc,ProjectId=projectId
        }).ToList();
    }

    internal static List<KombosProject> RemoveEmptyProject(List<KombosProject> projects,List<Conversation> conversations,string projectId)
    {
        Validate(conversations);
        if(!projects.Any(p=>p.Id==projectId))throw new ArgumentException("Project not found.");
        if(conversations.Any(c=>c.ProjectId==projectId))
            throw new InvalidOperationException("Move conversations before deleting their project.");
        return projects.Where(p=>p.Id!=projectId).ToList();
    }

    internal static bool TrySave(string path,List<Conversation> rows)
    {
        try{Save(path,rows);return true;}
        catch(Exception ex) when(Recoverable(ex)){return false;}
    }
    internal static void Save(string path,List<Conversation> rows)
    {
        // Check the existing data again immediately before the normal atomic write.
        // Never allow a broken primary to replace a healthy backup.
        if(Load(path).ReadOnly)throw new InvalidDataException("Conversation catalog requires recovery.");
        Validate(rows);
        ConversationStore.WriteAtomic(path,ConversationStore.Serialize(rows));
    }
}
