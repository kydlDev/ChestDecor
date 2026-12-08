// NamespaceRulesTests.cs - checks that every C# file's namespace is its folder (user, 2026-12-08).

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ChestDecor.Tests.Common;

namespace ChestDecor.Tests.Integration;

/// <summary>
///     The namespace of every class reflects where its file lives (user, 2026-12-08): the mod name plus the folders
///     below src ("src/Features/Packing/Domain/X.cs" = "Mod.Features.Packing.Domain"), and the mod name + ".Tests" plus
///     the folders below tests ("tests/Unit/X.cs" = "Mod.Tests.Unit"). Files without a namespace (assembly attributes
///     only) are skipped. Claude\tools\fix-namespaces.py moves files that do not match.
/// </summary>
[TestFixture]
public class NamespaceRulesTests
{
    private static readonly Regex NamespaceLine = new(@"^\s*namespace\s+([\w.]+)", RegexOptions.Multiline);
    private static readonly Regex Skipped = new("/(bin|obj|_quality|TestLab|\\.nuget)/");

    private static IEnumerable<string> Mismatches(string root, string rootNamespace)
    {
        foreach (string file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            string relative = file.Substring(root.Length).Replace('\\', '/');
            if (Skipped.IsMatch(relative))
            {
                continue;
            }

            Match m = NamespaceLine.Match(File.ReadAllText(file));
            if (!m.Success)
            {
                continue;
            }

            string folder = Path.GetDirectoryName(relative)?.Replace('\\', '/').Trim('/') ?? "";
            string expected = folder.Length == 0 ? rootNamespace : rootNamespace + "." + folder.Replace('/', '.');
            if (m.Groups[1].Value != expected)
            {
                yield return $"{relative.TrimStart('/')}: {m.Groups[1].Value} (should be {expected})";
            }
        }
    }

    [Test]
    public void EveryNamespace_IsItsFolder()
    {
        string mod = Path.GetFileName(TestPaths.ProjectRoot);
        List<string> wrong = Mismatches(TestPaths.Src, mod)
            .Concat(Mismatches(TestPaths.TestsRoot, mod + ".Tests")).ToList();
        Assert.That(wrong, Is.Empty,
            "namespace does not match the folder: run python Claude\\tools\\fix-namespaces.py <Mod>-Mod <Mod>");
    }
}
