using System.Collections.Generic;
using System.Linq;

using Kombos.Localization;

namespace Kombos.Services.Lab
{
    /// <summary>KOM-01 / R45-KOM-04: 15 εκτελέσιμα πρότυπα με συμβόλαιο εισόδων, παράδειγμα, dry-run και έγκριση εγγραφών.
    /// Όσα έχουν βήμα Ask χρειάζονται ρυθμισμένο πάροχο ή τοπικό μοντέλο· τα υπόλοιπα τρέχουν εντελώς τοπικά.</summary>
    internal static class WorkflowTemplates
    {
        private static string T(string el, string en, string fr, string de) => L.PickToolText(el, en, fr, de);

        private static WorkflowInput Query(string example) => new("query", T("Αναζήτηση", "Search for", "Rechercher", "Suchbegriff"), InputType.Text, example);
        private static WorkflowInput FileIn(string key, string example, string? label = null) =>
            new(key, label ?? T("Αρχείο του project", "Project file", "Fichier du projet", "Projektdatei"), InputType.ProjectFile, example);
        private static WorkflowInput Types(string example) => new("types", T("Τύποι αρχείων", "File types", "Types de fichiers", "Dateitypen"), InputType.Text, example);

        private static WorkflowStep Step(string id, StepKind kind, string after, params (string Key, string Value)[] args) =>
            new(id, kind, after.Length == 0 ? System.Array.Empty<string>() : after.Split(','), args.ToDictionary(a => a.Key, a => a.Value));

        private static WorkflowStep Save(string after, string file) => Step("save", StepKind.Write, after, ("file", file), ("content", "{{step." + after + "}}"));

        private static WorkflowTemplate Make(string id, string task, string title, string description, WorkflowInput[] inputs, params WorkflowStep[] steps) =>
            new(id, 1, title, description, task, inputs, steps);

        public static IReadOnlyList<WorkflowTemplate> All => new[]
        {
            Make("cited-research", "summarize",
                T("Έρευνα με παραπομπές", "Research with citations", "Recherche avec citations", "Recherche mit Quellen"),
                T("Βρίσκει αποσπάσματα και γράφει απάντηση που τα παραπέμπει.", "Finds passages and drafts an answer citing them.", "Trouve des passages et rédige une réponse citée.", "Findet Textstellen und entwirft eine belegte Antwort."),
                new[] { Query("license terms") },
                Step("find", StepKind.Search, "", ("query", "{{input.query}}")),
                Step("answer", StepKind.Ask, "find", ("prompt", "Answer the question using only the passages below and cite them as [file:lines]. If they do not answer it, say so.\nQuestion: {{input.query}}\n\n{{step.find}}")),
                Step("report", StepKind.Compose, "find,answer", ("text", "# {{input.query}}\n\n{{step.answer}}\n\n## Sources\n\n{{step.find}}\n")),
                Save("report", "research.md")),
            Make("document-search", "general",
                T("Αναζήτηση σε έγγραφα", "Search my documents", "Chercher dans mes documents", "Dokumente durchsuchen"),
                T("Αποθηκεύει τα καλύτερα αποσπάσματα με αρχείο και γραμμές. Εντελώς τοπικό.", "Saves the best passages with file and line numbers. Fully local.", "Enregistre les meilleurs passages avec fichier et lignes. Entièrement local.", "Speichert die besten Stellen mit Datei und Zeilen. Vollständig lokal."),
                new[] { Query("invoice") },
                Step("find", StepKind.Search, "", ("query", "{{input.query}}")),
                Save("find", "passages.md")),
            Make("file-inventory", "general",
                T("Απογραφή αρχείων", "File inventory", "Inventaire des fichiers", "Dateiinventar"),
                T("CSV με διαδρομή, μέγεθος και ημερομηνία.", "CSV with path, size and date.", "CSV avec chemin, taille et date.", "CSV mit Pfad, Größe und Datum."),
                new[] { Types("*") },
                Step("list", StepKind.Inventory, "", ("extensions", "{{input.types}}"), ("details", "yes")),
                Save("list", "inventory.csv")),
            Make("safe-backup", "general",
                T("Ασφαλές αντίγραφο", "Safe backup", "Sauvegarde sûre", "Sichere Kopie"),
                T("Αντιγράφει τα επιλεγμένα αρχεία σε νέο φάκελο με SHA-256, χωρίς αντικατάσταση.", "Copies the chosen files to a new folder with SHA-256, never overwriting.", "Copie les fichiers choisis dans un nouveau dossier avec SHA-256, sans écraser.", "Kopiert die Dateien mit SHA-256 in einen neuen Ordner, ohne zu überschreiben."),
                new[] { Types("md,txt,csv") },
                Step("list", StepKind.Inventory, "", ("extensions", "{{input.types}}")),
                Step("copy", StepKind.Backup, "list", ("files", "{{step.list}}"))),
            Make("todo-checklist", "general",
                T("Λίστα εκκρεμοτήτων", "Open-items checklist", "Liste des tâches ouvertes", "Offene Punkte"),
                T("Κάθε γραμμή με τη λέξη που δίνεις γίνεται κουτάκι.", "Every line with your marker becomes a checkbox.", "Chaque ligne contenant le repère devient une case.", "Jede Zeile mit dem Stichwort wird ein Kästchen."),
                new[] { FileIn("file", "notes.md"), new WorkflowInput("marker", T("Λέξη", "Marker", "Repère", "Stichwort"), InputType.Text, "TODO") },
                Step("read", StepKind.Read, "", ("file", "{{input.file}}")),
                Step("pick", StepKind.Filter, "read", ("source", "{{step.read}}"), ("contains", "{{input.marker}}")),
                Step("list", StepKind.Checklist, "pick", ("source", "{{step.pick}}")),
                Save("list", "checklist.md")),
            Make("compare-lists", "general",
                T("Σύγκριση δύο λιστών ή πινάκων", "Compare two lists or tables", "Comparer deux listes ou tableaux", "Zwei Listen oder Tabellen vergleichen"),
                T("Δείχνει ποιες γραμμές υπάρχουν μόνο στο ένα αρχείο.", "Shows the lines found in only one file.", "Affiche les lignes présentes dans un seul fichier.", "Zeigt Zeilen, die nur in einer Datei stehen."),
                new[] { FileIn("first", "a.csv", T("Πρώτο αρχείο", "First file", "Premier fichier", "Erste Datei")), FileIn("second", "b.csv", T("Δεύτερο αρχείο", "Second file", "Second fichier", "Zweite Datei")) },
                Step("a", StepKind.Read, "", ("file", "{{input.first}}")),
                Step("b", StepKind.Read, "", ("file", "{{input.second}}")),
                Step("diff", StepKind.Compare, "a,b", ("left", "{{step.a}}"), ("right", "{{step.b}}")),
                Save("diff", "comparison.txt")),
            Make("invoice-total", "general",
                T("Σύνολο στήλης τιμολογίων", "Invoice column total", "Total d'une colonne de factures", "Spaltensumme von Rechnungen"),
                T("Αθροίζει στήλη CSV και δηλώνει όσες γραμμές παραλείφθηκαν.", "Totals a CSV column and reports skipped rows.", "Additionne une colonne CSV et signale les lignes ignorées.", "Summiert eine CSV-Spalte und meldet übersprungene Zeilen."),
                new[] { FileIn("file", "invoices.csv"), new WorkflowInput("column", T("Στήλη", "Column", "Colonne", "Spalte"), InputType.Text, "amount") },
                Step("read", StepKind.Read, "", ("file", "{{input.file}}")),
                Step("total", StepKind.Sum, "read", ("source", "{{step.read}}"), ("column", "{{input.column}}")),
                Save("total", "total.txt")),
            Make("dated-calendar", "general",
                T("Ημερολόγιο από σημειώσεις", "Calendar from notes", "Calendrier à partir de notes", "Kalender aus Notizen"),
                T("Γραμμές με ημερομηνία ΕΕΕΕ-ΜΜ-ΗΗ γίνονται αρχείο .ics.", "Lines with a yyyy-mm-dd date become an .ics file.", "Les lignes datées aaaa-mm-jj deviennent un fichier .ics.", "Zeilen mit Datum JJJJ-MM-TT werden eine .ics-Datei."),
                new[] { FileIn("file", "plan.md") },
                Step("read", StepKind.Read, "", ("file", "{{input.file}}")),
                Step("ics", StepKind.Calendar, "read", ("source", "{{step.read}}")),
                Save("ics", "calendar.ics")),
            Make("merge-unique", "general",
                T("Ένωση λιστών χωρίς διπλά", "Merge lists without duplicates", "Fusionner des listes sans doublons", "Listen ohne Duplikate vereinen"),
                T("Ενώνει δύο αρχεία, αφαιρεί διπλά και ταξινομεί.", "Joins two files, removes duplicates and sorts.", "Réunit deux fichiers, supprime les doublons et trie.", "Vereint zwei Dateien, entfernt Duplikate und sortiert."),
                new[] { FileIn("first", "a.txt", T("Πρώτο αρχείο", "First file", "Premier fichier", "Erste Datei")), FileIn("second", "b.txt", T("Δεύτερο αρχείο", "Second file", "Second fichier", "Zweite Datei")) },
                Step("a", StepKind.Read, "", ("file", "{{input.first}}")),
                Step("b", StepKind.Read, "", ("file", "{{input.second}}")),
                Step("all", StepKind.Compose, "a,b", ("text", "{{step.a}}\n{{step.b}}")),
                Step("unique", StepKind.Unique, "all", ("source", "{{step.all}}")),
                Step("sorted", StepKind.Sort, "unique", ("source", "{{step.unique}}")),
                Save("sorted", "merged.txt")),
            Make("log-errors", "code",
                T("Σφάλματα από αρχείο καταγραφής", "Errors from a log file", "Erreurs d'un journal", "Fehler aus einer Protokolldatei"),
                T("Κρατά τις γραμμές με τη λέξη, χωρίς διπλές. Τοπικό.", "Keeps the matching lines without duplicates. Local.", "Garde les lignes correspondantes sans doublons. Local.", "Behält passende Zeilen ohne Duplikate. Lokal."),
                new[] { FileIn("file", "app.txt"), new WorkflowInput("marker", T("Λέξη", "Marker", "Repère", "Stichwort"), InputType.Text, "error") },
                Step("read", StepKind.Read, "", ("file", "{{input.file}}")),
                Step("pick", StepKind.Filter, "read", ("source", "{{step.read}}"), ("contains", "{{input.marker}}")),
                Step("unique", StepKind.Unique, "pick", ("source", "{{step.pick}}")),
                Save("unique", "errors.txt")),
            Make("summarize-note", "summarize",
                T("Περίληψη σημείωσης", "Summarize a note", "Résumer une note", "Notiz zusammenfassen"),
                T("Περίληψη ενός αρχείου που επιλέγεις.", "Summary of one file you choose.", "Résumé d'un fichier choisi.", "Zusammenfassung einer gewählten Datei."),
                new[] { FileIn("file", "notes.md") },
                Step("read", StepKind.Read, "", ("file", "{{input.file}}")),
                Step("summary", StepKind.Ask, "read", ("prompt", "Summarize the document below in short bullet points. Do not add facts.\n\n{{step.read}}")),
                Save("summary", "summary.md")),
            Make("translate-document", "translate",
                T("Μετάφραση εγγράφου", "Translate a document", "Traduire un document", "Dokument übersetzen"),
                T("Μεταφράζει ένα αρχείο στη γλώσσα που δίνεις.", "Translates one file into your language.", "Traduit un fichier dans la langue voulue.", "Übersetzt eine Datei in die gewünschte Sprache."),
                new[] { FileIn("file", "letter.txt"), new WorkflowInput("language", T("Γλώσσα", "Language", "Langue", "Sprache"), InputType.Text, "English") },
                Step("read", StepKind.Read, "", ("file", "{{input.file}}")),
                Step("translation", StepKind.Ask, "read", ("prompt", "Translate into {{input.language}}. Keep the structure.\n\n{{step.read}}")),
                Save("translation", "translation.txt")),
            Make("code-review", "code",
                T("Έλεγχος αρχείου κώδικα", "Review a code file", "Relire un fichier de code", "Codedatei prüfen"),
                T("Πιθανά σφάλματα με αριθμούς γραμμής. Δεν αλλάζει τον κώδικα.", "Likely bugs with line numbers. Does not change the code.", "Bogues probables avec numéros de ligne. Ne modifie pas le code.", "Mögliche Fehler mit Zeilennummern. Ändert den Code nicht."),
                new[] { FileIn("file", "program.cs") },
                Step("read", StepKind.Read, "", ("file", "{{input.file}}")),
                Step("review", StepKind.Ask, "read", ("prompt", "Review this code. List likely bugs with line numbers; say so if you find none.\n\n{{step.read}}")),
                Save("review", "review.md")),
            Make("meeting-actions", "summarize",
                T("Ενέργειες από πρακτικά", "Action items from minutes", "Actions issues d'un compte rendu", "Aufgaben aus Protokollen"),
                T("Εξάγει ενέργειες και τις κάνει λίστα ελέγχου.", "Extracts action items into a checklist.", "Extrait les actions dans une liste à cocher.", "Zieht Aufgaben in eine Checkliste."),
                new[] { FileIn("file", "minutes.md") },
                Step("read", StepKind.Read, "", ("file", "{{input.file}}")),
                Step("actions", StepKind.Ask, "read", ("prompt", "List only the action items in these minutes, one per line, with owner and date when stated.\n\n{{step.read}}")),
                Step("list", StepKind.Checklist, "actions", ("source", "{{step.actions}}")),
                Save("list", "actions.md")),
            Make("data-report", "summarize",
                T("Αναφορά από πίνακα", "Report from a table", "Rapport à partir d'un tableau", "Bericht aus einer Tabelle"),
                T("Υπολογίζει το σύνολο τοπικά και ζητά σύντομο σχόλιο.", "Totals locally, then asks for a short commentary.", "Calcule le total localement puis demande un commentaire.", "Summiert lokal und bittet um einen kurzen Kommentar."),
                new[] { FileIn("file", "sales.csv"), new WorkflowInput("column", T("Στήλη", "Column", "Colonne", "Spalte"), InputType.Text, "amount") },
                Step("read", StepKind.Read, "", ("file", "{{input.file}}")),
                Step("total", StepKind.Sum, "read", ("source", "{{step.read}}"), ("column", "{{input.column}}")),
                Step("comment", StepKind.Ask, "read,total", ("prompt", "Write a short factual commentary. The computed totals are authoritative; do not recalculate them.\n{{step.total}}\n\nData:\n{{step.read}}")),
                Step("report", StepKind.Compose, "total,comment", ("text", "# Report\n\n```\n{{step.total}}\n```\n\n{{step.comment}}\n")),
                Save("report", "report.md")),
        };
    }
}
