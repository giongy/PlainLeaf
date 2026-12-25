using System.Text.RegularExpressions;

namespace PlainLeaf;

/// <summary>Colours of the code blocks, by the rules of the language written after "```". Without a known language there are none.</summary>
public static class Syntax
{
    const string Slashes = @"(?<com>//[^\n]*|/\*[\s\S]*?(?:\*/|\z))";
    const string Double = @"""(?:\\[\s\S]|[^""\\\n])*""?", Single = @"'(?:\\[\s\S]|[^'\\\n])*'?";
    const string Number = @"(?<num>\b(?:0[xX][\da-fA-F_]+|0[bB][01_]+|\d[\d_]*(?:\.\d+)?(?:[eE][+-]?\d+)?)[A-Za-z]{0,3}\b)";
    static string Words(string words) => @"(?<![\w$@.-])(?<kw>" + words.Trim().Replace(' ', '|') + @")(?![\w-])";
    static string Text(params string[] kinds) => "(?<str>" + string.Join("|", kinds) + ")";

    sealed record Language(string Id, string Name, string Aliases, string Pattern, bool IgnoreCase = false)
    {
        Regex? _rx;
        public Regex Rx => _rx ??= new Regex(Pattern, RegexOptions.Multiline | RegexOptions.CultureInvariant | (IgnoreCase ? RegexOptions.IgnoreCase : 0), TimeSpan.FromSeconds(1));
    }

    static string Join(params string[] parts) => string.Join("|", parts);

    const string ScriptWords = "async await break case catch class const continue debugger default delete do else export extends false finally for from function get if import in instanceof let new null of return set static super switch this throw true try typeof undefined var void while with yield";
    const string TypeWords = " abstract any as boolean declare enum implements interface keyof namespace never number object private protected public readonly string type unknown";
    static readonly string Script = Join(Slashes, Text(Double, Single, @"`(?:\\[\s\S]|[^`\\])*`?"), Number);
    static readonly string C = Join(Slashes, @"(?<kw>^[ \t]*#[ \t]*\w+)", Text(Double, Single, @"(?<=#[ \t]*include[ \t]*)<[^>\n]*>"), Number);
    static readonly string Mark = Join(@"(?<com><!--[\s\S]*?(?:-->|\z))", @"(?<str>(?<==\s*)(?:""[^""]*""?|'[^']*'?))", @"(?<kw></?[A-Za-z][\w:.-]*|<[!?][\w-]+|[/?]?>)", @"(?<num>(?<=\s)[\w:.@#-]+(?=\s*=\s*[""']))");

    static readonly Language[] All =
    [
        new("bash", "Bash", "sh shell zsh console", Join(@"(?<com>(?<=^|[\s;])#[^\n]*)", Text(@"""(?:\\[\s\S]|[^""\\])*""?", "'[^']*'?"), @"(?<num>\$\{[^}\n]*\}|\$\w+|\$[@#?*!$])",
            Words("if then elif else fi for while until do done case esac in function return break continue exit export local readonly declare source alias unset set shift trap echo cd sudo"))),
        new("cpp", "C / C++", "c c++ h hpp cc", Join(C, Words("alignas auto bool break case catch char class const constexpr continue default delete do double else enum explicit extern false float for friend goto if inline int long mutable namespace new noexcept nullptr NULL operator override private protected public register return short signed sizeof static struct switch template this throw true try typedef typename union unsigned using virtual void volatile while"))),
        new("csharp", "C#", "cs c#", Join(Slashes, @"(?<kw>^[ \t]*#[ \t]*\w+)", Text(@"\$*""""""[\s\S]*?(?:""""""|\z)", @"(?:\$@|@\$?)""(?:""""|[^""])*""?", @"\$?" + Double, Single), Number,
            Words("abstract as async await base bool break byte case catch char checked class const continue decimal default delegate do double else enum event explicit extern false finally fixed float for foreach get goto if implicit in init int interface internal is lock long namespace new null object operator out override params private protected public readonly record ref required return sbyte sealed set short sizeof static string struct switch this throw true try typeof uint ulong unsafe ushort using var virtual void when where while with yield"))),
        new("css", "CSS", "scss less", Join(@"(?<com>/\*[\s\S]*?(?:\*/|\z))", Text(Double, Single), @"(?<kw>@[\w-]+|(?<![\w-])-{0,2}[a-z][\w-]*(?=\s*:[^{}\n]*(?:[;}]|$)))", @"(?<num>#[\da-f]{3,8}\b|(?<![\w-])-?\d*\.?\d+(?:%|[a-z]+)?)"), true),
        new("html", "HTML", "htm svg vue", Mark),
        new("java", "Java", "kotlin", Join(Slashes, Text(@"""""""[\s\S]*?(?:""""""|\z)", Double, Single), @"(?<kw>@\w+)", Number,
            Words("abstract assert boolean break byte case catch char class const continue default do double else enum extends false final finally float for fun goto if implements import instanceof int interface long native new null override package private protected public record return sealed short static strictfp super switch synchronized this throw throws transient true try val var void volatile when while yield"))),
        new("javascript", "JavaScript", "js jsx mjs", Join(Script, Words(ScriptWords))),
        new("json", "JSON", "jsonc json5", Join(Slashes, @"(?<kw>""(?:\\.|[^""\\\n])*""(?=\s*:))", Text(Double), @"(?<num>-?\b\d+(?:\.\d+)?(?:[eE][+-]?\d+)?\b)", Words("true false null"))),
        new("php", "PHP", "", Join(Slashes, @"(?<com>#(?!\[)[^\n]*)", Text(@"""(?:\\[\s\S]|[^""\\])*""?", @"'(?:\\[\s\S]|[^'\\])*'?"), @"(?<num>\$\w+)", @"(?<kw><\?(?:php|=)?|\?>)", Number,
            Words("abstract and array as break callable case catch class clone const continue declare default do echo else elseif empty enum extends false final finally fn for foreach function global goto if implements include include_once instanceof interface isset list match namespace new null or print private protected public readonly require require_once return static switch throw trait true try unset use var while xor yield")), true),
        new("powershell", "PowerShell", "ps1 ps pwsh", Join(@"(?<com><#[\s\S]*?(?:#>|\z)|(?<=^|[\s;({])#[^\n]*)", Text(@"@""[\s\S]*?(?:^""@|\z)", @"@'[\s\S]*?(?:^'@|\z)", @"""(?:`[\s\S]|""""|[^""`])*""?", "'(?:''|[^'])*'?"), @"(?<num>\$(?:\{[^}\n]*\}|[\w:]+))",
            @"(?<kw>\b[A-Za-z]+-[A-Za-z]+\b)", Words("begin break catch class continue data do dynamicparam else elseif end exit filter finally for foreach from function if in param process return switch throw trap try until using while")), true),
        new("python", "Python", "py python3", Join(@"(?<com>#[^\n]*)", @"(?<str>(?<!\w)[rbfuRBFU]{0,2}(?:""""""[\s\S]*?(?:""""""|\z)|'''[\s\S]*?(?:'''|\z)|" + Double + "|" + Single + "))", @"(?<kw>^[ \t]*@[\w.]+)", Number,
            Words("and as assert async await break case class continue def del elif else except False finally for from global if import in is lambda match None nonlocal not or pass raise return self True try while with yield"))),
        new("sql", "SQL", "tsql mysql pgsql sqlite", Join(@"(?<com>--[^\n]*|/\*[\s\S]*?(?:\*/|\z))", Text("'(?:''|[^'])*'?"), Number,
            Words("add all alter and as asc auto_increment begin between by case cast check column commit constraint create cross database declare default delete desc distinct drop else end exec exists foreign from full function group having identity if in index inner insert into is join key left like limit not null offset on or order outer over partition primary procedure references replace return right rollback select set table then top transaction trigger truncate union unique update use values view when where with")), true),
        new("typescript", "TypeScript", "ts tsx", Join(Script, Words(ScriptWords + TypeWords))),
        new("xml", "XML", "xaml xsd xsl csproj plist", Mark),
        new("yaml", "YAML", "yml", Join(@"(?<com>(?<=^|\s)#[^\n]*)", @"(?<kw>(?<=^[ \t]*(?:-[ \t]+)*)[\w./-]+(?=:(?:\s|$)))", Text(Double, "'(?:''|[^'])*'?"), Number, Words("true false null yes no on off"))),
    ];

    /// <summary>What to write after "```" and the name to show, in alphabetical order.</summary>
    public static IEnumerable<(string Id, string Name)> Languages => All.Select(l => (l.Id, l.Name));

    static Language? Find(string name) => name == "" ? null : All.FirstOrDefault(l => l.Id.Equals(name, StringComparison.OrdinalIgnoreCase) || l.Aliases.Split(' ').Contains(name.ToLowerInvariant()));

    /// <summary>The name of a language: "js" → "JavaScript"; one that is not known stays as it was written.</summary>
    public static string NameOf(string language) => Find(language)?.Name ?? language;

    static readonly (string Group, string Colour)[] Kinds = [("com", "Dim"), ("str", "Str"), ("kw", "Kw"), ("num", "Num")];

    /// <summary>The pieces to colour, with the name of their colour in the theme.</summary>
    public static List<(int Start, int Length, string Colour)> Colour(string language, string text)
    {
        var list = new List<(int, int, string)>();
        if (Find(language) is not { } l) return list;
        try
        {
            for (var m = l.Rx.Match(text); m.Success; m = m.NextMatch())
                foreach (var (group, colour) in Kinds)
                    if (m.Groups[group] is { Success: true, Length: > 0 } g) { list.Add((g.Index, g.Length, colour)); break; }
        }
        catch (RegexMatchTimeoutException) { } // what has been found is enough
        return list;
    }

    /// <summary>The same for each line, with places counted from its start.</summary>
    public static List<(int Start, int Length, string Colour)>[] ColourLines(string language, string[] lines)
    {
        var result = lines.Select(_ => new List<(int, int, string)>()).ToArray();
        int line = 0, start = 0;
        foreach (var (at, length, colour) in Colour(language, string.Join("\n", lines)))
        {
            while (at > start + lines[line].Length) start += lines[line++].Length + 1;
            for (int i = line, from = start; i < lines.Length && from < at + length; from += lines[i++].Length + 1)
            {
                int a = Math.Max(at, from), b = Math.Min(at + length, from + lines[i].Length);
                if (b > a) result[i].Add((a - from, b - a, colour));
            }
        }
        return result;
    }
}
