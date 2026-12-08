// LoggingRulesTests.cs - checks on the sources that every method logs and every return is logged.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ChestDecor.Tests.Common;

namespace ChestDecor.Tests.Integration;

/// <summary>
///     PROJECT_RULES 8 ("with debug on, absolutely everything is tracked", user 2026-11-20): every block-bodied method
///     under src/ (not src/Testing) writes a debug line (ModLog in game code, RuleLog in the pure code), and every
///     `return` has a log line on it or right above it (blank lines and a guard's closing brace in between are skipped,
///     D-022), so no method stops silently. Origin: GunPowdered 2026-11-20 - the musket reload key failed in game and
///     nothing was logged (229 of 416 game methods had no log line). Expression-bodied members (=>) are not checked;
///     give them a block body when they decide something. PROPER logging, not just any logging (user 2026-11-25): a
///     line that only proves "the method ran" cannot show why something failed (Claude/lessons/DIAGNOSTIC_LOGGING.md 1:
///     "if this fails, will ONE log show why?"). So the tests also check that
///     - a log CALL exists (ModLog.IsDue / RuleLog.IsOn / RuleLog.Due only decide whether to log, they are not a log
///     line),
///     - a Verbose / Info / Warn / Error / Every message carries a value (an interpolated {hole}, a concatenation or a
///     variable): the inputs, the decision or the result, and is not a bare "Name()",
///     - the log on or above a `return` carries a value too (what is returned and why),
///     - every catch logs the exception it caught (the variable itself, not just "failed"). State / Decision / Check
///     carry their what / from / to / reason / expected values as arguments and count as meaningful.
/// </summary>
[TestFixture]
public class LoggingRulesTests
{
    private static readonly Regex Signature =
        new(
            @"^\s*(?:\[[^\]]*\]\s*)*(?:(?:public|internal|private|protected|static|override|virtual|sealed|unsafe|new" +
            @"|extern)\s+)*([\w<>\[\],\.\?]+(?:\s*<[^>]*>)?)\s+(\w+)\s*(<[^>]*>)?\s*\(.*\)\s*(?:where\s+[^{]*)?$");

    private static readonly Regex Return = new(@"(?<![\w.])return(\s+[^;]*)?;");

    private static readonly Regex LogCall =
        new(@"\b(?:ModLog|RuleLog)\.(Verbose|Info|Warn|Error|State|Decision|Check|CheckRange|Every)\(");

    private static readonly Regex Catch = new(@"\bcatch\b\s*(?:\(\s*([\w\.]+)(?:\s+(\w+))?\s*\))?");

    private static readonly HashSet<string> NotMethods = new()
    {
        "if", "for", "foreach", "while", "switch", "using", "lock", "catch", "return", "nameof", "typeof", "new",
        "else", "get", "set"
    };

    private static readonly HashSet<string> Structured = new() { "State", "Decision", "Check", "CheckRange" };

    private sealed class Method
    {
        public int Close;
        public string File = "";
        public string Name = "";
        public int Open;
    }

    /// <summary>One ModLog / RuleLog call: its kind, its message argument and the lines it spans (0-based).</summary>
    private sealed class LogStatement
    {
        public int First;
        public string Kind = "";
        public int Last;
        public string Message = "";
    }

    private static IEnumerable<string> SourceFiles()
    {
        return Directory.GetFiles(TestPaths.Src, "*.cs", SearchOption.AllDirectories)
            .Where(f => !IsLogListener(f) && !f.Replace('\\', '/').Contains("/src/Testing/") &&
                        Path.GetFileName(f) != "RuleLog.cs");
    }

    // code that receives every log line (a BepInEx ILogListener, Unity's logMessageReceived) must never log: each of
    // its own lines would come back to it and loop forever (KydlCore FlightListener, 2026-11-20: the log filled up and
    // Valheim did not start)
    private static bool IsLogListener(string file)
    {
        string text = File.ReadAllText(file);
        return text.Contains("ILogListener") || text.Contains("logMessageReceived");
    }

    [Test]
    public void LogListeners_NeverLog()
    {
        var looping = Directory.GetFiles(TestPaths.Src, "*.cs", SearchOption.AllDirectories).Where(IsLogListener)
            .Where(f => File.ReadAllLines(f).Any(l => MentionsLog(Code(l)))).Select(Path.GetFileName).ToList();
        Assert.That(looping, Is.Empty,
            "a log listener that logs calls itself again for every line it writes (endless loop)");
    }

    private static List<Method> Methods(string file, string[] lines)
    {
        var found = new List<Method>();
        for (int i = 0; i + 1 < lines.Length; i++)
        {
            Match m = Signature.Match(lines[i]);
            if (IsMethodStart(m, lines[i + 1]))
            {
                int close = BlockEnd(lines, i + 1);
                found.Add(new Method { File = file, Name = m.Groups[2].Value, Open = i + 1, Close = close });
            }
        }

        return found;
    }

    /// <summary>A block-bodied method: a signature match, its opening brace on the next line, not a keyword.</summary>
    private static bool IsMethodStart(Match m, string next)
    {
        bool block = m.Success && next.Trim() == "{";
        return block && !NotMethods.Contains(m.Groups[2].Value) && !NotMethods.Contains(m.Groups[1].Value) &&
               !m.Groups[1].Value.Contains("=");
    }

    /// <summary>The line on which the block that opens at or after <paramref name="open" /> closes again.</summary>
    private static int BlockEnd(string[] lines, int open)
    {
        int depth = 0;
        bool opened = false;
        int j = open;
        for (; j < lines.Length; j++)
        {
            string code = Code(lines[j]);
            depth += code.Count(c => c == '{') - code.Count(c => c == '}');
            opened = opened || code.Contains("{");
            if (opened && depth <= 0)
            {
                break;
            }
        }

        return Math.Min(j, lines.Length - 1);
    }

    private static string Code(string line)
    {
        int c = line.IndexOf("//", StringComparison.Ordinal);
        return c >= 0 ? line.Substring(0, c) : line;
    }

    private static bool MentionsLog(string text)
    {
        return text.Contains("ModLog.") || text.Contains("RuleLog.");
    }

    /// <summary>
    ///     Every ModLog / RuleLog call of the file with its message argument (parentheses and commas are counted
    ///     outside string literals only).
    /// </summary>
    private static List<LogStatement> LogStatements(string[] lines)
    {
        string text = string.Join("\n", lines.Select(Code));
        var found = new List<LogStatement>();
        foreach (Match m in LogCall.Matches(text))
        {
            List<string> args = Arguments(text, m.Index + m.Length, out int i);
            string kind = m.Groups[1].Value;
            string message = kind == "Every" ? args.Last().Trim() : args[0].Trim();
            found.Add(new LogStatement
            {
                Kind = kind,
                Message = message,
                First = text.Take(m.Index).Count(ch => ch == '\n'),
                Last = text.Take(i).Count(ch => ch == '\n')
            });
        }

        return found;
    }

    /// <summary>
    ///     The top-level arguments of the call whose argument list starts at <paramref name="start" /> (parentheses,
    ///     brackets and commas count outside string literals only); <paramref name="end" /> is just past its ')'.
    /// </summary>
    private static List<string> Arguments(string text, int start, out int end)
    {
        var args = new List<string>();
        int depth = 1, argStart = start, i = start;
        bool inString = false;
        for (; i < text.Length && depth > 0; i++)
        {
            char c = text[i];
            if (c == '"' && (i == 0 || text[i - 1] != '\\'))
            {
                inString = !inString;
            }
            else if (!inString)
            {
                depth += Bracket(c);
                if (c == ',' && depth == 1)
                {
                    args.Add(text.Substring(argStart, i - argStart));
                    argStart = i + 1;
                }
            }
            else
            {
                // inside a string literal: nothing counts
            }
        }

        args.Add(text.Substring(argStart, Math.Max(0, i - 1 - argStart)));
        end = i;
        return args;
    }

    /// <summary>+1 for an opening, -1 for a closing parenthesis or bracket, 0 otherwise.</summary>
    private static int Bracket(char c)
    {
        int step = 0;
        if (c == '(' || c == '[')
        {
            step = 1;
        }
        else if (c == ')' || c == ']')
        {
            step = -1;
        }
        else
        {
            // any other character belongs to the current argument
        }

        return step;
    }

    /// <summary>
    ///     The message names a value (an input, a decision, a result): an interpolated {hole}, a concatenation, or a
    ///     variable.
    /// </summary>
    private static bool HasValue(string message)
    {
        if (!message.StartsWith("\"") && !message.StartsWith("$\"") && !message.StartsWith("@\""))
        {
            return message.Length > 0;
        }

        if (message.StartsWith("$\""))
        {
            return message.Contains("{");
        }

        return Regex.IsMatch(message, "\"\\s*\\+|\\+\\s*\"");
    }

    /// <summary>A bare "Name()": text that says nothing the code position does not already say.</summary>
    private static bool ContentFree(string message)
    {
        return Regex.IsMatch(message, "^\\$?\"[\\w\\.]+\\(\\)\"$");
    }

    private static bool Meaningful(LogStatement s)
    {
        return Structured.Contains(s.Kind) || (HasValue(s.Message) && !ContentFree(s.Message));
    }

    [Test]
    public void EveryMethod_WritesADebugLine()
    {
        var silent = new List<string>();
        foreach (string f in SourceFiles())
        {
            string[] lines = File.ReadAllLines(f);
            List<LogStatement> logs = LogStatements(lines);
            foreach (Method m in Methods(f, lines))
            {
                if (!logs.Any(s => s.First >= m.Open && s.First <= m.Close))
                {
                    silent.Add(Path.GetFileName(f) + ": " + m.Name);
                }
            }
        }

        Assert.That(silent, Is.Empty,
            "methods without a ModLog / RuleLog CALL (IsDue / IsOn / Due are only conditions; PROJECT_RULES 8; " +
            "Claude/lessons/scripts/add_method_logging.py adds them)");
    }

    [Test]
    public void EveryLogLine_CarriesAValue_NotJustThatTheCodeRan()
    {
        var empty = new List<string>();
        foreach (string f in SourceFiles())
        {
            foreach (LogStatement s in LogStatements(File.ReadAllLines(f)))
            {
                if (!Meaningful(s))
                {
                    empty.Add(Path.GetFileName(f) + ":" + (s.First + 1) + " " + s.Kind + "(" + s.Message + ")");
                }
            }
        }

        Assert.That(empty, Is.Empty,
            "log lines that name no input, decision or result (a constant text or a bare \"Name()\"): add the values " +
            "that would show why this fails - DIAGNOSTIC_LOGGING.md 1");
    }

    [Test]
    public void EveryReturn_IsLogged()
    {
        var silent = new List<string>();
        foreach (string f in SourceFiles())
        {
            string[] lines = File.ReadAllLines(f);
            List<LogStatement> logs = LogStatements(lines);
            foreach (Method m in Methods(f, lines))
            {
                silent.AddRange(SilentReturns(lines, logs, m)
                    .Select(k => Path.GetFileName(f) + ":" + (k + 1) + " in " + m.Name));
            }
        }

        Assert.That(silent, Is.Empty,
            "returns without a log call that names a value, on the line or right above it (PROJECT_RULES 8: no " +
            "method stops silently; say what is returned and why)");
    }

    /// <summary>
    ///     The lines of <paramref name="m" /> with a return that has no meaningful log call on it or ending on the code
    ///     line above it (D-022, user 2026-12-07: blank lines and the closing brace of a guard such as `if
    ///     (RuleLog.IsOn()) { ... }` are skipped - the Rider cleanup puts the guarded log in braces and a blank line
    ///     before the return).
    /// </summary>
    private static IEnumerable<int> SilentReturns(string[] lines, List<LogStatement> logs, Method m)
    {
        for (int k = m.Open + 1; k < m.Close; k++)
        {
            string code = Code(lines[k]);
            bool plainReturn = Return.IsMatch(code) && !code.Contains("yield") && !code.Contains("=>");
            int above = PreviousCodeLine(lines, k);
            if (plainReturn && !logs.Any(s => Meaningful(s) && (s.Last == k || s.Last == above)))
            {
                yield return k;
            }
        }
    }

    /// <summary>
    ///     The nearest line above <paramref name="line" /> that holds code other than a closing brace (-1 when there is
    ///     none).
    /// </summary>
    private static int PreviousCodeLine(string[] lines, int line)
    {
        int above = line - 1;
        while (above >= 0 && Code(lines[above]).Trim() is "" or "}")
        {
            above--;
        }

        return above;
    }

    [Test]
    public void EveryCatch_LogsTheExceptionItCaught()
    {
        var bad = new List<string>();
        foreach (string f in SourceFiles())
        {
            string[] lines = File.ReadAllLines(f);
            List<LogStatement> logs = LogStatements(lines);
            for (int i = 0; i < lines.Length; i++)
            {
                // the word "catch" inside a string literal (a config description) is not a catch block (ChestSnapping
                // 2026-11-26)
                string code = Regex.Replace(Code(lines[i]), "\"([^\"\\\\]|\\\\.)*\"", "\"\"");
                Match c = Catch.Match(code);
                if (!c.Success || !Regex.IsMatch(code, @"(^|[\s}])catch\b"))
                {
                    continue;
                }

                string problem = CatchProblem(lines, logs, i, c.Groups[2].Value);
                if (problem != null)
                {
                    bad.Add(Path.GetFileName(f) + ":" + (i + 1) + problem);
                }
            }
        }

        Assert.That(bad, Is.Empty,
            "a catch must log the exception: catch (SpecificException ex) -> ModLog line with ex.GetType().FullName " +
            "/ ex.Message, what the code was doing and what it does instead (DIAGNOSTIC_LOGGING.md 2)");
    }

    /// <summary>
    ///     What is wrong with the catch on line <paramref name="i" /> that names <paramref name="variable" />: no
    ///     variable, or no log call inside its block that mentions it; null when it logs the exception.
    /// </summary>
    private static string CatchProblem(string[] lines, List<LogStatement> logs, int i, string variable)
    {
        int end = BlockEnd(lines, i);
        bool logsIt = variable.Length > 0 && logs.Any(s => s.First >= i && s.First <= end &&
                                                           string.Join("\n",
                                                                   lines.Skip(s.First).Take(s.Last - s.First + 1))
                                                               .Contains(variable));
        string problem = null;
        if (variable.Length == 0)
        {
            problem = " catch without a variable";
        }
        else if (!logsIt)
        {
            problem = " catch (" + variable + ") does not log it";
        }
        else
        {
            // the catch logs the exception it caught
        }

        return problem;
    }
}
