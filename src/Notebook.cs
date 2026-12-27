using System.Text.RegularExpressions;
using static PlainLeaf.Markdown;

namespace PlainLeaf;

/// <summary>A note. Body uses "in-app" headings: "# " here is "### " in the file.</summary>
public class Note
{
    public string Title = "";
    public string Body = "";
    /// <summary>In the file, a star after the title.</summary>
    public bool Favorite;
    /// <summary>It cannot be changed until the padlock is taken away. In the file, a padlock after the title.</summary>
    public bool Locked;
}

/// <summary>Where a folder is: "Archivio/Casa" holds the archived notes of "Casa", "Cestino/Casa" the deleted ones.</summary>
public enum Zone { Active, Archive, Trash }

public class Folder
{
    public string Name = "";
    public bool Expanded = true;
    public List<Note> Notes = [];
}

/// <summary>
/// The whole Markdown file. "# X" starts a folder, "## Y" starts a note.
/// The file is standard Markdown (CommonMark + GitHub tables and checkboxes) so that any viewer can show it;
/// the shorthands typed in the app, [[Note]] and ==highlight==, are translated on the way in and out.
/// Text found before the first heading of its level is kept as an untitled folder/note.
/// </summary>
public partial class Notebook
{
    public List<Folder> Folders = [];

    public IEnumerable<Note> Notes => Folders.SelectMany(f => f.Notes);

    // ---------- archive and trash: ordinary folders of the file, with a name known to the app ----------

    public static Zone ZoneOf(string folder)
    {
        string head = folder.Split('/')[0];
        bool In(string[] names) => names.Contains(head, StringComparer.OrdinalIgnoreCase);
        return In(L.ArchiveNames) ? Zone.Archive : In(L.TrashNames) ? Zone.Trash : Zone.Active;
    }

    /// <summary>"Archivio/Casa" → "Casa": the folder the notes come from.</summary>
    public static string Origin(string folder) => ZoneOf(folder) == Zone.Active ? folder : folder.IndexOf('/') is > 0 and var i ? folder[(i + 1)..] : "";

    public IEnumerable<Folder> In(Zone zone) => Folders.Where(f => ZoneOf(f.Name) == zone);
    public IEnumerable<Note> NotesIn(Zone zone) => In(zone).SelectMany(f => f.Notes);

    /// <summary>The folder with this name, made if missing: untitled first, archive and trash last.</summary>
    public Folder Need(string name)
    {
        if (Folders.Find(f => f.Name == name) is { } known) return known;
        var made = new Folder { Name = name };
        Folders.Insert(name == "" ? 0 : ZoneOf(name) == Zone.Active ? EndOfActive : Folders.Count, made);
        return made;
    }

    int EndOfActive => Folders.FindIndex(f => ZoneOf(f.Name) != Zone.Active) is >= 0 and var i ? i : Folders.Count;

    /// <summary>What goes with a folder. In archive and trash the untitled group stands for itself alone.</summary>
    public List<Folder> WithSubfolders(Folder f) =>
        ZoneOf(f.Name) == Zone.Active ? Subfolders(f).Prepend(f).ToList()
        : Origin(f.Name) == "" ? [f] : Folders.Where(x => x == f || x.Name.StartsWith(f.Name + "/", StringComparison.Ordinal)).ToList();

    /// <summary>Takes a note out of its folder. A folder that is there only for its notes, untitled or of archive and trash, goes when empty.</summary>
    public void Take(Note n)
    {
        if (FolderOf(n) is not { } f) return;
        f.Notes.Remove(n);
        if (f.Notes.Count == 0 && (f.Name == "" || ZoneOf(f.Name) != Zone.Active)) Folders.Remove(f);
    }

    string NameIn(Zone zone, string folder)
    {
        string origin = Origin(folder);
        if (zone == Zone.Active) return origin;
        // The name already in the file, perhaps written in another language.
        string head = In(zone).FirstOrDefault()?.Name.Split('/')[0] ?? L.Own(zone == Zone.Archive ? L.ArchiveNames : L.TrashNames);
        return origin == "" ? head : head + "/" + origin;
    }

    /// <summary>Archives, throws away or (Zone.Active) puts back in the folder it came from.</summary>
    public void Send(Note n, Zone zone)
    {
        if (FolderOf(n) is not { } from) return;
        Take(n);
        Need(NameIn(zone, from.Name)).Notes.Insert(0, n);
    }

    /// <summary>The same for a whole folder with its subfolders. The folder itself is replaced, not renamed: it can be put back as it was.</summary>
    public void Send(Folder folder, Zone zone)
    {
        var block = WithSubfolders(folder);
        Folders.RemoveAll(block.Contains);
        foreach (var f in block)
            if (f.Notes.Count > 0 || zone == Zone.Active) Need(NameIn(zone, f.Name)).Notes.InsertRange(0, f.Notes);
    }

    /// <summary>The note a link points to: "Title", "Folder/Title" or the anchor "#title". Not in the trash.</summary>
    public Note? Find(string link)
    {
        var all = In(Zone.Active).Concat(In(Zone.Archive)).SelectMany(f => f.Notes.Select(n => (F: f, N: n))).ToList();
        bool Is(string a, string b) => a.Equals(b, StringComparison.CurrentCultureIgnoreCase);
        if (link.StartsWith('#')) return all.Find(p => Slug(p.N.Title) == link[1..].ToLowerInvariant()).N;
        return all.Find(p => Is(p.N.Title, link)).N
            ?? all.Find(p => Is(p.F.Name + "/" + p.N.Title, link)).N
            ?? all.Find(p => link.Contains('/') && Is(p.N.Title, link[(link.LastIndexOf('/') + 1)..])).N;
    }

    [GeneratedRegex(@"\[\[(?<to>[^\]\[|]+)(?:\|[^\]\[]+)?\]\]|\]\((?<to>#[^)\s]+)\)")]
    private static partial Regex LinkRx();

    /// <summary>How many links join some notes to all the others, in either direction: they break when those notes leave the file.</summary>
    public int LinksAcross(ICollection<Note> some) =>
        In(Zone.Active).Concat(In(Zone.Archive)).SelectMany(f => f.Notes).Sum(n => LinkRx().Matches(n.Body).Count(m => Find(m.Groups["to"].Value) is { } to && some.Contains(to) != some.Contains(n)));

    public Folder? FindFolder(string name) => Folders.Find(f => f.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase));

    [GeneratedRegex(@"^(#{1,6})(?:[ \t]+(.*))?$")]
    private static partial Regex HeadingRx();
    /// <summary>A space written as a code: other editors, such as Notepad, may leave it in a heading.</summary>
    [GeneratedRegex("&#(x20|32);", RegexOptions.IgnoreCase)]
    private static partial Regex SpaceRx();
    [GeneratedRegex(@"^\s*(`{3,}|~{3,})(.*)$")]
    private static partial Regex FenceRx();
    [GeneratedRegex(@"(?<![\w#&/\[(\\])#(\p{L}[\w-]*)")]
    private static partial Regex TagRx();

    /// <summary>Marks the lines that belong to a fenced code block (fences included).</summary>
    public static bool[] CodeLines(IReadOnlyList<string> lines, bool unclosedIsCode, out string? openFence)
    {
        return CodeLines(CodeBlocks(lines, unclosedIsCode, out openFence), lines.Count);
    }

    public static bool[] CodeLines(IEnumerable<CodeBlock> blocks, int count)
    {
        var code = new bool[count];
        foreach (var b in blocks) Array.Fill(code, true, b.First, b.Last - b.First + 1);
        return code;
    }

    /// <summary>A fenced block, fences included; without the last one it goes on to the end. Language: the word after the first fence.</summary>
    public readonly record struct CodeBlock(int First, int Last, bool Closed, string Language);

    public static List<CodeBlock> CodeBlocks(IReadOnlyList<string> lines, bool unclosedIsCode, out string? openFence)
    {
        var blocks = new List<CodeBlock>();
        openFence = null;
        for (int i = 0; i < lines.Count; i++)
        {
            var m = FenceRx().Match(lines[i]);
            if (!m.Success || (m.Groups[1].Value[0] == '`' && m.Groups[2].Value.Contains('`'))) continue;
            string fence = m.Groups[1].Value;
            string language = m.Groups[2].Value.Trim().Split(' ', '{', ',')[0];
            bool closed = true;
            int end = i + 1;
            for (; end < lines.Count; end++)
            {
                string t = lines[end].Trim();
                if (t.Length >= fence.Length && t.All(c => c == fence[0])) break;
            }
            if (end == lines.Count)
            {
                if (!unclosedIsCode) continue;
                openFence = fence;
                closed = false;
                end--;
            }
            blocks.Add(new CodeBlock(i, end, closed, language));
            i = end;
        }
        return blocks;
    }

    static string TrimBlank(IEnumerable<string> lines)
    {
        var l = lines.SkipWhile(string.IsNullOrWhiteSpace).ToList();
        while (l.Count > 0 && string.IsNullOrWhiteSpace(l[^1])) l.RemoveAt(l.Count - 1);
        return string.Join("\n", l);
    }

    // ---------- app shorthands <-> standard Markdown ----------

    [GeneratedRegex(@"(?<code>`+)(?!`).+?(?<!`)\k<code>(?!`)|\[\[(?<t>[^\]\[|]+)(?:\|(?<label>[^\]\[]+))?\]\]|==(?=[^\s=])(?<h>.+?)(?<=\S)==")]
    private static partial Regex ShortRx();
    [GeneratedRegex(@"(?<code>`+)(?!`).+?(?<!`)\k<code>(?!`)|(?<!!)\[(?<label>[^\]\[]+)\]\(#(?<slug>[^)\s]+)\)|<mark>(?=\S)(?<h>.+?)(?<=\S)</mark>")]
    private static partial Regex StandardRx();
    [GeneratedRegex(@"^\s*(#{1,6}(\s|$)|[-*+](\s|$)|\d+[.)](\s|$)|\||`{3}|~{3})")]
    private static partial Regex BlockRx();

    /// <summary>The anchor that Markdown viewers give to a heading: "Lista spesa!" → "lista-spesa".</summary>
    public static string Slug(string title) =>
        string.Concat(OneLine(title).ToLowerInvariant().Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_')).Replace(' ', '-');

    static string LinkSlug(string target) => Slug(target[(target.LastIndexOf('/') + 1)..]);

    static string ToStandard(string line) => ShortRx().Replace(line, m =>
    {
        if (m.Groups["h"].Success) return "<mark>" + ToStandard(m.Groups["h"].Value) + "</mark>";
        string t = m.Groups["t"].Value;
        if (m.Groups["code"].Success || LinkSlug(t) == "") return m.Value;
        return $"[{(m.Groups["label"].Success ? m.Groups["label"].Value : t)}](#{LinkSlug(t)})";
    });

    static string ToShort(string line) => StandardRx().Replace(line, m =>
    {
        if (m.Groups["h"].Success) return "==" + ToShort(m.Groups["h"].Value) + "==";
        string label = m.Groups["label"].Value;
        // A link whose text is not the note's title stays as it is: the app follows "#anchors" too.
        return m.Groups["slug"].Success && !label.Contains('|') && LinkSlug(label) == m.Groups["slug"].Value ? $"[[{label}]]" : m.Value;
    });

    static bool EndsWithBreak(string s) => s.EndsWith("  ", StringComparison.Ordinal) && s.Trim() != "";

    /// <summary>Lines of code or of a leading "---" metadata block: never touched.</summary>
    static bool[] Verbatim(string[] lines, bool unclosedIsCode, out string? open)
    {
        var skip = CodeLines(lines, unclosedIsCode, out open);
        if (lines[0].TrimEnd() == "---" && Array.FindIndex(lines, 1, l => l.TrimEnd() == "---") is > 0 and var end)
            for (int i = 0; i <= end; i++) skip[i] = true;
        return skip;
    }

    static string FromFile(string body)
    {
        var lines = Lines(body);
        var skip = Verbatim(lines, true, out _);
        for (int i = 0; i < lines.Length; i++)
            if (!skip[i]) lines[i] = ToShort(EndsWithBreak(lines[i]) ? lines[i].TrimEnd() : lines[i]);
        var result = lines.ToList();
        Underlined(result, skip);
        return string.Join("\n", result);
    }

    /// <summary>
    /// App body → file body: headings go two levels down, shorthands become standard Markdown, an open code fence is closed.
    /// Lines that follow each other get a hard break (two spaces), or viewers would join them.
    /// </summary>
    public static string ToFile(string body)
    {
        var lines = Lines(body);
        var code = Verbatim(lines, true, out var open);
        for (int i = 0; i < lines.Length; i++)
        {
            if (code[i]) continue;
            string s = lines[i], next = i + 1 < lines.Length ? lines[i + 1] : "";
            // "---" right under some text would turn that text into a heading: "***" draws the same line.
            if (i > 0 && s.Trim().Length > 0 && s.Trim().All(c => c == '-') && RuleRx().IsMatch(s) && lines[i - 1].Trim() != "" && !code[i - 1]) lines[i] = s = "***";
            bool plain = s.Trim() != "" && !RuleRx().IsMatch(s) && !HeadingRx().IsMatch(s) && !s.TrimStart().StartsWith('|');
            bool joined = next.Trim() != "" && !BlockRx().IsMatch(next) && !RuleRx().IsMatch(next) && !(next.TrimStart().StartsWith('>') && !s.TrimStart().StartsWith('>'));
            if (EndsWithBreak(s)) s = s.TrimEnd();
            lines[i] = ToStandard(s);
            if (plain && joined) lines[i] = lines[i].TrimEnd() + "  ";
        }
        for (int i = 0; i < lines.Length; i++)
            if (!code[i] && HeadingRx().Match(lines[i]) is { Success: true } m)
            {
                int n = m.Groups[1].Length;
                lines[i] = new string('#', Math.Min(n + 2, 6)) + lines[i][n..];
            }
        var text = TrimBlank(lines);
        return open == null ? text : text + "\n" + open;
    }

    public static Notebook Parse(string text)
    {
        var nb = new Notebook();
        var lines = Lines(text.TrimStart('\uFEFF'));
        var code = CodeLines(lines, false, out _);
        var folder = new Folder();
        nb.Folders.Add(folder);
        var note = new Note();
        bool explicitNote = false, explicitFolder = false;
        var buf = new List<string>();

        void EndNote()
        {
            note.Body = TrimBlank(Lines(FromFile(TrimBlank(buf))));
            if (explicitNote || note.Body != "") folder.Notes.Add(note);
            buf.Clear();
        }
        void EndFolder()
        {
            EndNote();
            if (!explicitFolder && folder.Notes.Count == 0) nb.Folders.Remove(folder);
        }

        for (int i = 0; i < lines.Length; i++)
        {
            var m = code[i] ? Match.Empty : HeadingRx().Match(lines[i]);
            int level = m.Success ? m.Groups[1].Length : 0;
            string title = OneLine(SpaceRx().Replace(m.Groups[2].Value, " "));
            if (level == 1)
            {
                EndFolder();
                nb.Folders.Add(folder = new Folder { Name = title });
                explicitFolder = true;
                note = new Note();
                explicitNote = false;
            }
            else if (level == 2)
            {
                EndNote();
                bool star = title.EndsWith(Star);
                if (star) title = title[..^1].TrimEnd();
                bool locked = title.EndsWith(Padlock, StringComparison.Ordinal);
                if (locked) title = title[..^Padlock.Length].TrimEnd();
                note = new Note { Title = title, Favorite = star, Locked = locked };
                explicitNote = true;
            }
            else buf.Add(level > 2 ? lines[i][2..] : lines[i]);
        }
        EndFolder();
        return nb;
    }

    public const char Star = '★';
    public const string Padlock = "🔒";

    /// <summary>A title as written by hand: the signs at its end would mark a favourite, or a locked note.</summary>
    public static string CleanTitle(string title)
    {
        title = OneLine(title);
        while (title.EndsWith(Star) || title.EndsWith(Padlock, StringComparison.Ordinal)) title = title[..^(title[^1] == Star ? 1 : Padlock.Length)].TrimEnd();
        return title;
    }

    public string Serialize()
    {
        var blocks = new List<string>();
        for (int f = 0; f < Folders.Count; f++)
        {
            var folder = Folders[f];
            if (f > 0 || folder.Name != "" || folder.Notes.Count == 0) blocks.Add(("# " + OneLine(folder.Name)).TrimEnd());
            for (int n = 0; n < folder.Notes.Count; n++)
            {
                var note = folder.Notes[n];
                string body = ToFile(note.Body);
                if (n > 0 || note.Title != "" || note.Favorite || note.Locked || body == "") blocks.Add(("## " + OneLine(note.Title)).TrimEnd() + (note.Locked ? " " + Padlock : "") + (note.Favorite ? " " + Star : ""));
                if (body != "") blocks.Add(body);
            }
        }
        return blocks.Count == 0 ? "" : string.Join("\n\n", blocks) + "\n";
    }

    [GeneratedRegex(@"\s+")] private static partial Regex SpacesRx();
    public static string OneLine(string s) => SpacesRx().Replace(s, " ").Trim();

    public static IEnumerable<string> Tags(string body)
    {
        var lines = Lines(body);
        var code = CodeLines(lines, true, out _);
        return lines.Where((_, i) => !code[i]).SelectMany(l => TagRx().Matches(l)).Select(m => m.Groups[1].Value.ToLowerInvariant()).Distinct();
    }

    public Folder? FolderOf(Note n) => Folders.Find(f => f.Notes.Contains(n));

    // ---------- subfolders: "Casa/Bollette" is inside "Casa", when there is a "Casa" ----------

    /// <summary>The folder that contains this one. One level only: a folder with a parent is never a parent itself.</summary>
    public Folder? Parent(Folder f) =>
        Folders.Where(p => p != f && p.Name != "" && f.Name.StartsWith(p.Name + "/", StringComparison.Ordinal)).MinBy(p => p.Name.Length);

    public List<Folder> Subfolders(Folder f) => Folders.Where(x => Parent(x) == f).ToList();

    /// <summary>The name without the parent.</summary>
    public string ShortName(Folder f) => Parent(f) is { } p ? f.Name[(p.Name.Length + 1)..] : f.Name;

    /// <summary>"Casa › Bollette"; empty for the untitled folder.</summary>
    public string PathOf(Folder f) => Parent(f) is { } p ? p.Name + " › " + ShortName(f) : f.Name;

    public void RenameFolder(Folder f, string name)
    {
        RenameFolderTo(Subfolders(f).Prepend(f).ToList(), Parent(f) is { } p ? p.Name + "/" + name : name);
    }

    public bool CanMove(Folder f, Folder? parent) => parent == null || parent != f && parent.Name != "" && f.Name != "" && Parent(parent) == null && Subfolders(f).Count == 0;

    /// <summary>Moves a folder, with its subfolders, into another one or (null) to the first level; before a given folder, or last.</summary>
    public bool MoveFolder(Folder f, Folder? parent, Folder? before = null)
    {
        if (before == f || !CanMove(f, parent)) return false;
        var block = Subfolders(f).Prepend(f).ToList();
        string name = ShortName(f);
        RenameFolderTo(block, parent == null ? name : parent.Name + "/" + name);
        Folders.RemoveAll(block.Contains);
        var last = parent == null ? null : Subfolders(parent).LastOrDefault() ?? parent;
        int at = before != null ? Folders.IndexOf(before) : last != null ? Folders.IndexOf(last) + 1 : EndOfActive;
        Folders.InsertRange(at, block);
        return true;
    }

    static void RenameFolderTo(List<Folder> block, string name)
    {
        int old = block[0].Name.Length;
        foreach (var x in block) x.Name = name + x.Name[old..];
    }

    // ---------- merge ----------

    readonly record struct Key(string Folder, string Title, int Occurrence);

    List<(Key Key, Folder Folder, Note Note)> Flat()
    {
        var seen = new Dictionary<(string, string), int>();
        var list = new List<(Key, Folder, Note)>();
        foreach (var f in Folders)
            foreach (var n in f.Notes)
            {
                var id = (OneLine(f.Name), OneLine(n.Title));
                int occ = seen.GetValueOrDefault(id);
                seen[id] = occ + 1;
                list.Add((new Key(id.Item1, id.Item2, occ), f, n));
            }
        return list;
    }

    /// <summary>
    /// Three-way merge, note by note, applied to this instance so that Note objects open in the UI survive.
    /// Nothing written by either side is dropped: when both changed the same note, both versions are kept.
    /// Returns the number of conflicts.
    /// </summary>
    public int Merge(Notebook @base, Notebook theirs, string conflictLabel)
    {
        if (Serialize() == @base.Serialize()) { Adopt(theirs); return 0; }

        var baseFlat = @base.Flat();
        var b = baseFlat.ToDictionary(x => x.Key, x => ToFile(x.Note.Body));
        var stars = baseFlat.Where(x => x.Note.Favorite).Select(x => x.Key).ToHashSet();
        var padlocks = baseFlat.Where(x => x.Note.Locked).Select(x => x.Key).ToHashSet();
        var theirFlat = theirs.Flat();
        var t = theirFlat.ToDictionary(x => x.Key, x => x.Note);
        var mineFlat = Flat();
        var mine = mineFlat.ToDictionary(x => x.Key, x => x.Note);
        int conflicts = 0;

        foreach (var (key, folder, note) in mineFlat)
        {
            string m = ToFile(note.Body);
            b.TryGetValue(key, out var old);
            if (!t.TryGetValue(key, out var their))
            {
                if (old != null && m == old) folder.Notes.Remove(note); // deleted by them, untouched by me
                continue;
            }
            if (their.Favorite != stars.Contains(key)) note.Favorite = their.Favorite; // changed by them
            if (their.Locked != padlocks.Contains(key)) note.Locked = their.Locked;
            string th = ToFile(their.Body);
            if (m == th || th == old) continue;
            if (m == old) { note.Body = their.Body; continue; }
            conflicts++;
            folder.Notes.Insert(folder.Notes.IndexOf(note) + 1, new Note { Title = $"{note.Title} ({conflictLabel})".Trim(), Body = their.Body });
        }

        var baseFolders = @base.Folders.Select(f => OneLine(f.Name)).ToHashSet();
        var theirFolders = theirs.Folders.Select(f => OneLine(f.Name)).ToHashSet();
        Folders.RemoveAll(f => f.Notes.Count == 0 && baseFolders.Contains(OneLine(f.Name)) && !theirFolders.Contains(OneLine(f.Name)));

        for (int i = 0; i < theirs.Folders.Count; i++)
        {
            string name = theirs.Folders[i].Name;
            if (!baseFolders.Contains(name)) EnsureFolder(theirs, i);
        }
        foreach (var (key, folder, note) in theirFlat)
        {
            if (mine.ContainsKey(key)) continue;
            if (b.TryGetValue(key, out var old) && ToFile(note.Body) == old) continue; // deleted by me, untouched by them
            var target = EnsureFolder(theirs, theirs.Folders.IndexOf(folder));
            int at = folder.Notes.IndexOf(note);
            int pos = at == 0 ? 0 : target.Notes.FindIndex(n => n.Title == folder.Notes[at - 1].Title) + 1;
            if (at > 0 && pos == 0) pos = target.Notes.Count;
            target.Notes.Insert(pos, new Note { Title = note.Title, Body = note.Body, Favorite = note.Favorite, Locked = note.Locked });
        }
        return conflicts;
    }

    Folder EnsureFolder(Notebook theirs, int index)
    {
        string name = theirs.Folders[index].Name;
        var f = Folders.Find(x => OneLine(x.Name) == name);
        if (f != null) return f;
        f = new Folder { Name = name };
        int pos = index == 0 ? 0 : Folders.FindIndex(x => x.Name == theirs.Folders[index - 1].Name) + 1;
        Folders.Insert(index > 0 && pos == 0 ? Folders.Count : pos, f);
        return f;
    }

    void Adopt(Notebook theirs)
    {
        var notes = Flat().ToDictionary(x => x.Key, x => x.Note);
        var expanded = Folders.GroupBy(f => f.Name).ToDictionary(g => g.Key, g => g.First());
        var result = new List<Folder>();
        var flat = theirs.Flat().ToDictionary(x => x.Note, x => x.Key);
        foreach (var tf in theirs.Folders)
        {
            if (!expanded.Remove(tf.Name, out var f)) f = new Folder { Name = tf.Name };
            f.Notes = tf.Notes.Select(n =>
            {
                if (!notes.TryGetValue(flat[n], out var mine)) return n;
                if (ToFile(mine.Body) != ToFile(n.Body)) mine.Body = n.Body;
                (mine.Favorite, mine.Locked) = (n.Favorite, n.Locked);
                return mine;
            }).ToList();
            result.Add(f);
        }
        Folders = result;
    }
}
