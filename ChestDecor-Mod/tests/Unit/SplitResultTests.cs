// SplitResultTests.cs - the text of a texture split and its debug line

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using ChestDecor.Core;
using ChestDecor.Features.Colours.Domain;

namespace ChestDecor.Tests.Unit;

/// <summary>The numbers a player's log shows about a texture split (per-file limit 85 %, user 2026-12-22).</summary>
[TestFixture]
public class SplitResultTests
{
    private readonly List<string> _lines = new();
    private Func<bool> _oldDebugOn;
    private Action<string> _oldSink;

    [SetUp]
    public void Capture()
    {
        _oldSink = RuleLog.Sink;
        _oldDebugOn = RuleLog.DebugOn;
        _lines.Clear();
        RuleLog.Sink = _lines.Add;
        RuleLog.DebugOn = () => true;
        // the pacing of RuleLog is shared by the whole run: a line another test wrote a moment ago would be left out
        ((IDictionary)typeof(RuleLog).GetField("LastWritten", BindingFlags.NonPublic | BindingFlags.Static)
            .GetValue(null)).Clear();
    }

    [TearDown]
    public void Back()
    {
        RuleLog.Sink = _oldSink;
        RuleLog.DebugOn = _oldDebugOn;
    }

    [Test]
    public void ToString_NamesTheNumbers_AndLogsThemWithBothCounts()
    {
        var split = new SplitResult { Separation = 0.4f, Ratio = 5.2f, MinShare = 0.12f, CountA = 88, CountB = 12 };

        string text = split.ToString();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(text, Does.StartWith("separation 0.40, ratio 5.2, smaller share 12"));
            Assert.That(_lines, Has.Member("SplitResult.ToString: returns '" + text + "' - counts A 88, B 12"));
        }
    }
}
