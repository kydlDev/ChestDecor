// DiagnosticsRulesTests.cs - checks on the sources that per-frame code and features have diagnostics.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ChestDecor.Tests.Common;

namespace ChestDecor.Tests.Integration;

/// <summary>
///     Diagnostics from the start (PROJECT_RULES 28, user 2026-11-06), checked on the sources:
///     * per-frame code in a feature or an integration has a throttled status line (ModLog.Every / IsDue), so a log -
///     and KydlCore's flight
///     recorder - shows what it was doing when something went wrong;
///     * a mod whose features drive creatures (Character / MonsterAI / BaseAI / Humanoid) tracks them with KydlCore's
///     FlightRecorder. Origin: 2026-11-05 SteveTheTroll release runs, where a frozen far troll and a pinned guard
///     target were found only after lines were added. A file that only observes creatures (reads positions / names)
///     carries the comment "kydl:read-only-observer" and is exempt (user 2026-11-10). Keep these green; a deliberate
///     exception is written in docs/Architecture.md AND here.
/// </summary>
[TestFixture]
public class DiagnosticsRulesTests
{
    private static readonly Regex LineComment = new(@"//.*$", RegexOptions.Multiline);
    private static readonly Regex StringLiteral = new(@"""([^""\\]|\\.)*""");
    private static readonly Regex PerFrame = new(@"\bvoid\s+(Update|FixedUpdate|LateUpdate|Tick)\s*\(");
    private static readonly Regex Throttled = new(@"\bModLog\.(Every|IsDue)\s*\(");
    private static readonly Regex CreatureType = new(@"\b(Character|MonsterAI|BaseAI|Humanoid)\b");
    private static readonly Regex Tracks = new(@"\bFlightRecorder\.Track\s*\(");

    private static string Code(string file)
    {
        return StringLiteral.Replace(LineComment.Replace(File.ReadAllText(file), ""), "\"\"");
    }

    /// Game-side code of the features and the integrations (the pure layers have no frames; Bootstrap / Testing only
    /// dispatch).
    private static IEnumerable<string> GameSideFiles()
    {
        var files = new List<string>();
        string features = Path.Combine(TestPaths.Src, "Features");
        if (Directory.Exists(features))
        {
            foreach (string dir in Directory.GetDirectories(features, "Infrastructure", SearchOption.AllDirectories))
            {
                files.AddRange(Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories));
            }
        }

        string integrations = Path.Combine(TestPaths.Src, "Integrations");
        if (Directory.Exists(integrations))
        {
            files.AddRange(Directory.GetFiles(integrations, "*.cs", SearchOption.AllDirectories));
        }

        return files.Distinct();
    }

    [Test]
    public void PerFrameCode_HasAThrottledStatusLine()
    {
        var silent = GameSideFiles().Where(f =>
        {
            string c = Code(f);
            return PerFrame.IsMatch(c) && !Throttled.IsMatch(c);
        }).Select(Path.GetFileName).ToList();
        Assert.That(silent, Is.Empty,
            "PROJECT_RULES 28: per-frame code (Update / FixedUpdate / LateUpdate / Tick) writes ModLog.Every(key, " +
            "seconds, \"what it does now, with values and units\")");
    }

    [Test]
    public void CreatureCode_IsTrackedByTheFlightRecorder()
    {
        var files = GameSideFiles().ToList();
        // a file that only READS creatures (never moves / commands / spawns them) says so with the marker comment and
        // needs no tracking
        var driving = files
            .Where(f => CreatureType.IsMatch(Code(f)) && !File.ReadAllText(f).Contains("kydl:read-only-observer"))
            .Select(Path.GetFileName).ToList();
        bool tracks = Directory.GetFiles(TestPaths.Src, "*.cs", SearchOption.AllDirectories)
            .Any(f => Tracks.IsMatch(Code(f)));
        Assert.That(driving.Count == 0 || tracks, Is.True,
            "PROJECT_RULES 28: these files drive creatures, so the mod tracks them - FlightRecorder.Track(creature, " +
            "label, () => \"the mod's state\") where it takes one over: " +
            string.Join(", ", driving));
    }
}
