// TernaryRulesTests.cs - checks that no ternary operator is nested (Sonar S3358).

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ChestDecor.Tests.Common;

namespace ChestDecor.Tests.Integration;

/// <summary>
///     SonarQube S3358 "Ternary operators should not be nested" (Medium impact). User 2026-12-07 (D-024): every Medium
///     / High issue is fixed in ALL code - src, tests and the Unity scripts - not only in what one Sonar profile
///     checks. A conditional expression inside another one (in a branch, or inside an interpolated string of a branch)
///     is a finding; use if / else, a switch or a small method instead. The source is read as <see cref="CodeText" />
///     (no strings or comments); a '?' only counts when a ':' at the same bracket depth closes it before the expression
///     ends, which leaves out T?, ?. and ??.
/// </summary>
[TestFixture]
public class TernaryRulesTests
{
    private static IEnumerable<string> CodeFiles()
    {
        var roots = new List<string> { TestPaths.Src, TestPaths.TestsRoot };
        roots.AddRange(Directory.GetDirectories(TestPaths.ProjectRoot, "*-Unity")
            .Select(u => Path.Combine(u, "Assets")).Where(Directory.Exists));
        return roots.SelectMany(r => Directory.GetFiles(r, "*.cs", SearchOption.AllDirectories))
            .Where(f => !Regex.IsMatch(f.Replace('\\', '/'), "/(bin|obj|Kydl\\.Ui|Library|PackageCache|_quality)/"));
    }

    private static bool IsOpen(char c)
    {
        return c == '(' || c == '[' || c == '{';
    }

    private static bool IsClose(char c)
    {
        return c == ')' || c == ']' || c == '}';
    }

    /// <summary>The characters after a '?' that make it ?., ??, ?[ or ??= instead of a conditional.</summary>
    private static readonly char[] NotConditional = { '.', '?', '[', '=' };

    /// <summary>A '?' that can start a conditional: not part of ?., ??, ?[ or ??=.</summary>
    private static bool IsQuestion(string code, int k)
    {
        char next = k + 1 < code.Length ? code[k + 1] : '\0';
        char before = k > 0 ? code[k - 1] : '\0';
        bool partOfOther = Array.IndexOf(NotConditional, next) >= 0 || before == '?';
        return code[k] == '?' && !partOfOther;
    }

    private static bool IsColon(string code, int k)
    {
        bool doubled = (k + 1 < code.Length && code[k + 1] == ':') || (k > 0 && code[k - 1] == ':');
        return code[k] == ':' && !doubled;
    }

    /// <summary>
    ///     The ':' that closes the conditional at <paramref name="q" />, -1 when the '?' is not a conditional.
    /// </summary>
    private static int MatchingColon(string code, int q)
    {
        int depth = 0, pending = 0;
        for (int k = q + 1; k < code.Length; k++)
        {
            char c = code[k];
            depth += IsOpen(c) ? 1 : 0;
            depth -= IsClose(c) ? 1 : 0;
            bool level = depth == 0;
            if (EndsExpression(c, depth))
            {
                return -1;
            }

            pending += level && IsQuestion(code, k) ? 1 : 0;
            int colon = level && IsColon(code, k) ? pending-- : -1;
            if (colon == 0)
            {
                return k;
            }
        }

        return -1;
    }

    /// <summary>A closing bracket past the start, or ; / , at the start's own level, ends the expression.</summary>
    private static bool EndsExpression(char c, int depth)
    {
        return depth < 0 || (depth == 0 && (c == ';' || c == ','));
    }

    /// <summary>
    ///     Where the expression that starts at <paramref name="from" /> ends (;, a comma or a closing bracket).
    /// </summary>
    private static int ExpressionEnd(string code, int from)
    {
        int depth = 0;
        for (int k = from; k < code.Length; k++)
        {
            char c = code[k];
            depth += IsOpen(c) ? 1 : 0;
            depth -= IsClose(c) ? 1 : 0;
            if (EndsExpression(c, depth))
            {
                return k;
            }
        }

        return code.Length;
    }

    /// <summary>
    ///     The spans [question mark, end of the false branch] of every conditional expression in blanked code.
    /// </summary>
    internal static List<(int Question, int End)> Conditionals(string code)
    {
        var found = new List<(int, int)>();
        for (int q = 0; q < code.Length; q++)
        {
            int colon = IsQuestion(code, q) ? MatchingColon(code, q) : -1;
            if (colon >= 0)
            {
                found.Add((q, ExpressionEnd(code, colon + 1)));
            }
        }

        return found;
    }

    /// <summary>Line numbers (1-based) of conditionals that sit inside another conditional or hold one.</summary>
    internal static List<int> NestedTernaryLines(string text)
    {
        List<(int Question, int End)> all = Conditionals(CodeText.Of(text));
        return all
            .Where(c => all.Any(o => o.Question < c.Question && c.Question < o.End)
                        || all.Any(o => c.Question < o.Question && o.Question < c.End))
            .Select(c => text.Take(c.Question).Count(ch => ch == '\n') + 1)
            .Distinct()
            .ToList();
    }

    [Test]
    public void TernaryOperators_AreNotNested()
    {
        var nested = CodeFiles()
            .SelectMany(f => NestedTernaryLines(File.ReadAllText(f)).Select(n => Path.GetFileName(f) + ":" + n))
            .ToList();
        Assert.That(nested, Is.Empty,
            "nested ternary operators (Sonar S3358, Medium): use if / else, a switch or a small method (D-024)");
    }

    [TestCase("x = a ? b : c ? d : e;", true)]
    [TestCase("x = a ? (b ? 1 : 2) : 3;", true)]
    [TestCase("s = ok ? $\"t={(t != null ? t.x : 0f):0.00}\" : \"no\";", true)]
    [TestCase("bg = active ? Light : hover ? Hover : Color.clear;", true)]
    [TestCase("x = a ? b : c;", false)]
    [TestCase("x = a ? b : c; y = d ? e : f;", false)]
    [TestCase("int? n = null; var s = o?.Name ?? \"none\";", false)]
    [TestCase("s = $\"v={v:0.00} w={(w ? 1 : 0)}\";", false)]
    [TestCase("Call(a ? b : c, d ? e : f);", false)]
    [TestCase("s = \"a ? b : c ? d : e\"; // x ? y : z ? q : r", false)]
    [TestCase("Foo(name: a ? b : c);", false)]
    [TestCase("var t = global::System.String.Empty; x = a ? b : c;", false)]
    public void Detector_FindsOnlyNestedTernaries(string code, bool nested)
    {
        Assert.That(NestedTernaryLines(code).Count > 0, Is.EqualTo(nested), code);
    }
}
