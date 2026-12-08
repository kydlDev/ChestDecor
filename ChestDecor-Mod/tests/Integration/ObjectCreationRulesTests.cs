// ObjectCreationRulesTests.cs - checks that declarations that name their type use target-typed new().

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ChestDecor.Tests.Common;

namespace ChestDecor.Tests.Integration;

/// <summary>
///     Target-typed <c>new()</c> (user, 2026-12-07; D-023): a declaration that already names its type on the left
///     creates the object with <c>new(...)</c> / <c>new() { ... }</c>, not by writing the type a second time
///     (<c>List&lt;Button&gt; _buttons = new();</c>, not <c>
///         List&lt;Button&gt; _buttons = new
///         List&lt;Button&gt;();
///     </c>
///     ). Checked in the mod's src and tests and in the Unity project's own scripts (the synced KydlCore UI kit copy
///     Assets/Kydl.Ui is KydlCore's and is left out). Not flagged: arrays (new() cannot make one), <c>var</c>
///     declarations, plain assignments (the type is not on the line) and a creation that is only part of an expression
///     (<c>new Vector3(..) * height</c>). The Rider Full Cleanup and dotnet format keep this form: .editorconfig
///     <c>csharp_style_implicit_object_creation_when_type_is_apparent</c> and
///     <c>resharper_object_creation_when_type_evident</c>.
/// </summary>
[TestFixture]
public class ObjectCreationRulesTests
{
    private static readonly Regex Declaration = new(
        @"^\s*(?:\[[^\]]*\]\s*)*(?:(?:public|internal|private|protected|static|readonly|volatile|new)\s+)*" +
        @"(?<type>[A-Za-z_][\w\.]*(?:<[^=;()]*>)?\??)\s+[_A-Za-z]\w*\s*=\s*new\s+(?<created>[A-Za-z_][\w\.]*(?:<[^=;(" +
        @")]*>)?)\s*(?:(?<open>[\(\{])|$)");

    private static IEnumerable<string> CodeFiles()
    {
        var roots = new List<string> { TestPaths.Src, TestPaths.TestsRoot };
        roots.AddRange(Directory.GetDirectories(TestPaths.ProjectRoot, "*-Unity")
            .Select(u => Path.Combine(u, "Assets")).Where(Directory.Exists));
        return roots.SelectMany(r => Directory.GetFiles(r, "*.cs", SearchOption.AllDirectories))
            .Where(f => !Regex.IsMatch(f.Replace('\\', '/'), "/(bin|obj|Kydl\\.Ui|Library|PackageCache)/"));
    }

    /// <summary>
    ///     True when the line declares a variable or field of type T and creates it with <c>new T(...)</c> / <c>
    ///         new T {
    ///         }
    ///     </c>
    ///     as the whole value.
    /// </summary>
    internal static bool RepeatsTheType(string line)
    {
        int comment = line.IndexOf("//", StringComparison.Ordinal);
        string code = comment >= 0 ? line.Substring(0, comment) : line;
        Match m = Declaration.Match(code);
        if (!m.Success || Normalized(m.Groups["type"].Value) != Normalized(m.Groups["created"].Value))
        {
            return false;
        }

        if (!m.Groups["open"].Success)
        {
            // the initializer starts on the next line: the creation is the whole value
            return true;
        }

        string rest = RestAfterCreation(code, m.Groups["open"].Index);
        return rest.Length == 0 || rest.StartsWith(";") || rest.StartsWith("{") || rest.StartsWith(",");
    }

    private static string Normalized(string type)
    {
        return type.Replace(" ", "");
    }

    /// <summary>
    ///     The code after the bracket that closes the one at <paramref name="open" /> (empty when it closes on a later
    ///     line).
    /// </summary>
    private static string RestAfterCreation(string code, int open)
    {
        int depth = 0;
        bool inString = false;
        for (int i = open; i < code.Length; i++)
        {
            char c = code[i];
            if (c == '"' && (i == 0 || code[i - 1] != '\\'))
            {
                inString = !inString;
            }
            else if (!inString && (c == '(' || c == '{' || c == '['))
            {
                depth++;
            }
            else if (!inString && (c == ')' || c == '}' || c == ']'))
            {
                depth--;
                if (depth == 0)
                {
                    return code.Substring(i + 1).Trim();
                }
            }
            else
            {
                // any other character leaves the depth as it is
            }
        }

        return "";
    }

    [Test]
    public void Declarations_UseTargetTypedNew()
    {
        var repeated = new List<string>();
        foreach (string f in CodeFiles())
        {
            string[] lines = File.ReadAllLines(f);
            for (int i = 0; i < lines.Length; i++)
            {
                if (RepeatsTheType(lines[i]))
                {
                    repeated.Add(Path.GetFileName(f) + ":" + (i + 1) + " " + lines[i].Trim());
                }
            }
        }

        Assert.That(repeated, Is.Empty,
            "the type is written twice: use target-typed new() - 'List<Button> _buttons = new();' (D-023, user " +
            "2026-12-07)");
    }

    [TestCase("        internal readonly List<DetailRow> Rows = new List<DetailRow>();", true)]
    [TestCase("    private static readonly Vector3 Park = new Vector3(0f, -1500f, 0f);", true)]
    [TestCase("        Dictionary<string, string> En = new Dictionary<string, string>", true)]
    [TestCase("        Image image = new Image { name = \"x\" };", true)]
    [TestCase("        internal readonly List<DetailRow> Rows = new();", false)]
    [TestCase("        Vector3 pan = new Vector3(x, y, z) * height;", false)]
    [TestCase("        float[] time = new float[rows.Count];", false)]
    [TestCase("        var list = new List<int>();", false)]
    [TestCase("        top = new Vector3(wx, h, wz);", false)]
    [TestCase("        string name = new AssemblyName(args.Name).Name;", false)]
    [TestCase("        // Rows = new List<DetailRow>(); in a comment", false)]
    public void Detector_FlagsOnlyARepeatedType(string line, bool expected)
    {
        Assert.That(RepeatsTheType(line), Is.EqualTo(expected), line);
    }
}
