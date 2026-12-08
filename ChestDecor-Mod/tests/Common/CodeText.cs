// CodeText.cs - C# source reduced to code only, for the tests that read source.

using System.Text;

namespace ChestDecor.Tests.Common;

/// <summary>
///     C# source as code only, for the tests that read source: strings, chars and comments become spaces (same length,
///     line breaks kept), interpolation holes stay code and their format part (after a top-level ':') is blanked.
/// </summary>
internal sealed class CodeText
{
    private readonly StringBuilder _out;
    private readonly string _text;
    private int _i;

    private CodeText(string text)
    {
        _text = text;
        _out = new StringBuilder(text);
    }

    /// <summary>The blanked code of <paramref name="text" />.</summary>
    internal static string Of(string text)
    {
        var scanner = new CodeText(text);
        scanner.Code(false);
        return scanner._out.ToString();
    }

    private char At(int k)
    {
        return k < _text.Length ? _text[k] : '\0';
    }

    private void Blank()
    {
        char c = _text[_i];
        _out[_i] = c == '\n' || c == '\r' ? c : ' ';
        _i++;
    }

    /// <summary>Walks code; inside an interpolation hole it stops at the hole's closing brace (not consumed).</summary>
    private void Code(bool inHole)
    {
        int depth = 0;
        while (_i < _text.Length)
        {
            if (inHole && HoleEnds(ref depth))
            {
                return;
            }

            if (!SkipNonCode())
            {
                _i++;
            }
        }
    }

    /// <summary>
    ///     True when the hole ends here: its closing brace, or its format part (blanked) before that brace.
    /// </summary>
    private bool HoleEnds(ref int depth)
    {
        char c = _text[_i];
        if (c == '{')
        {
            depth++;
        }
        else if (c == '}')
        {
            depth--;
        }
        else
        {
            // any other character leaves the depth as it is
        }

        bool closing = depth < 0;
        bool format = depth == 0 && c == ':' && !InsideBrackets();
        while (format && _i < _text.Length && _text[_i] != '}')
        {
            Blank();
        }

        return closing || format;
    }

    /// <summary>True when an unclosed ( or [ sits between the start of the hole and the current position.</summary>
    private bool InsideBrackets()
    {
        int depth = 0;
        for (int k = _i - 1; k >= 0 && _text[k] != '{'; k--)
        {
            depth += Bracket(_text[k]);
            if (depth < 0)
            {
                return true;
            }
        }

        return false;
    }

    private static int Bracket(char c)
    {
        if (c == ')' || c == ']')
        {
            return 1;
        }

        return c == '(' || c == '[' ? -1 : 0;
    }

    /// <summary>Blanks a comment, char or string that starts here; false when the position is plain code.</summary>
    private bool SkipNonCode()
    {
        char c = _text[_i];
        if (c == '/' && At(_i + 1) == '/')
        {
            BlankUntil("\n", false);
        }
        else if (c == '/' && At(_i + 1) == '*')
        {
            BlankUntil("*/", true);
        }
        else if (c == '\'')
        {
            BlankQuoted('\'');
        }
        else if (c == '"' || StringPrefix(c))
        {
            BlankString();
        }
        else
        {
            return false;
        }

        return true;
    }

    private bool StringPrefix(char c)
    {
        char next = At(_i + 1);
        bool prefix = c == '$' || c == '@';
        return prefix && (next == '"' || next == '$' || next == '@');
    }

    private void BlankUntil(string end, bool includeEnd)
    {
        while (_i < _text.Length && string.CompareOrdinal(_text, _i, end, 0, end.Length) != 0)
        {
            Blank();
        }

        for (int k = 0; includeEnd && k < end.Length && _i < _text.Length; k++)
        {
            Blank();
        }
    }

    private void BlankQuoted(char quote)
    {
        Blank();
        while (_i < _text.Length && _text[_i] != quote)
        {
            if (_text[_i] == '\\')
            {
                Blank();
            }

            Blank();
        }

        if (_i < _text.Length)
        {
            Blank();
        }
    }

    private void BlankString()
    {
        bool interpolated = false, verbatim = false;
        while (_text[_i] == '$' || _text[_i] == '@')
        {
            interpolated |= _text[_i] == '$';
            verbatim |= _text[_i] == '@';
            Blank();
        }

        Blank(); // opening quote
        bool closed = false;
        while (_i < _text.Length && !closed)
        {
            closed = StringStep(interpolated, verbatim);
        }
    }

    /// <summary>"" in a verbatim string or {{ in an interpolated one: an escaped character, not an end.</summary>
    private bool Doubled(bool applies, char c, char doubledChar)
    {
        return applies && c == doubledChar && At(_i + 1) == doubledChar;
    }

    /// <summary>One step inside a string; true when the closing quote was passed.</summary>
    private bool StringStep(bool interpolated, bool verbatim)
    {
        char c = _text[_i];
        bool doubled = Doubled(verbatim, c, '"') || Doubled(interpolated, c, '{');
        if ((!verbatim && c == '\\') || doubled)
        {
            Blank();
            Blank();
            return false;
        }

        if (c == '"')
        {
            Blank();
            return true;
        }

        if (interpolated && c == '{')
        {
            _i++; // the hole is code
            Code(true);
            _i++; // its closing brace
            return false;
        }

        Blank();
        return false;
    }
}
