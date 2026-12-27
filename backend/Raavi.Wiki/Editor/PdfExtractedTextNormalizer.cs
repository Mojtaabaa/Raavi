using System.Text;

namespace Raavi.Wiki.Editor;

/// <summary>
/// Many Persian/Arabic PDFs store glyph runs in visual (reversed) order; PdfPig's <see cref="UglyToad.PdfPig.Content.Page.Text"/>
/// returns that order. This reorders Arabic-script letter runs (and optionally RTL-heavy words) for readable logical text.
/// </summary>
public static class PdfExtractedTextNormalizer
{
    /// <returns>True when any change was applied (for import warnings).</returns>
    public static bool TryNormalize(ref string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var normalized = Normalize(text);
        if (normalized == text)
        {
            return false;
        }

        text = normalized;
        return true;
    }

    public static string Normalize(string text)
    {
        var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var sb = new StringBuilder(text.Length);
        for (var i = 0; i < lines.Length; i++)
        {
            if (i > 0)
            {
                sb.Append('\n');
            }

            sb.Append(NormalizeLine(lines[i]));
        }

        return sb.ToString();
    }

    private static string NormalizeLine(string line)
    {
        if (line.Length == 0)
        {
            return line;
        }

        var parts = new List<string>();
        var current = new StringBuilder();
        foreach (var ch in line)
        {
            if (char.IsWhiteSpace(ch))
            {
                if (current.Length > 0)
                {
                    parts.Add(FixToken(current.ToString()));
                    current.Clear();
                }

                parts.Add(ch.ToString());
            }
            else
            {
                current.Append(ch);
            }
        }

        if (current.Length > 0)
        {
            parts.Add(FixToken(current.ToString()));
        }

        return string.Concat(parts);
    }

    private static string FixToken(string token)
    {
        if (token.Length < 2 || !ContainsArabicScript(token) || CountArabicLetters(token) == 0)
        {
            return token;
        }

        // Pure Persian/Arabic tokens (no Latin letters): PDF glyph order is usually the whole word reversed.
        if (IsEntirelyArabicOrDigits(token))
        {
            return ReverseCodePoints(token);
        }

        // Mixed tokens (e.g. "01یدربراک" or "GUIDE/یدربراک"): reverse only Arabic-script runs.
        return ReverseArabicLetterRuns(token);
    }

    private static bool IsEntirelyArabicOrDigits(string token)
    {
        if (LooksLatinDominant(token))
        {
            return false;
        }

        foreach (var ch in token)
        {
            if (IsLatinLetter(ch))
            {
                return false;
            }
        }

        return true;
    }

    private static string ReverseArabicLetterRuns(string token)
    {
        var sb = new StringBuilder(token.Length);
        var run = new StringBuilder();
        var runIsArabic = false;

        void Flush()
        {
            if (run.Length == 0)
            {
                return;
            }

            if (runIsArabic && run.Length > 1)
            {
                sb.Append(ReverseCodePoints(run.ToString()));
            }
            else
            {
                sb.Append(run);
            }

            run.Clear();
        }

        foreach (var ch in token)
        {
            var arabic = IsArabicScriptChar(ch);
            if (run.Length == 0)
            {
                runIsArabic = arabic;
                run.Append(ch);
                continue;
            }

            if (arabic == runIsArabic || (!runIsArabic && arabic))
            {
                if (!runIsArabic && arabic)
                {
                    Flush();
                    runIsArabic = true;
                }

                run.Append(ch);
            }
            else
            {
                Flush();
                runIsArabic = arabic;
                run.Append(ch);
            }
        }

        Flush();
        return sb.ToString();
    }

    private static string ReverseCodePoints(string value)
    {
        var chars = value.ToCharArray();
        Array.Reverse(chars);
        return new string(chars);
    }

    private static bool ContainsArabicScript(string value)
    {
        foreach (var ch in value)
        {
            if (IsArabicScriptChar(ch))
            {
                return true;
            }
        }

        return false;
    }

    private static int CountArabicLetters(string value)
    {
        var n = 0;
        foreach (var ch in value)
        {
            if (IsArabicScriptChar(ch) && !char.IsDigit(ch))
            {
                n++;
            }
        }

        return n;
    }

    private static bool LooksLatinDominant(string value)
    {
        var latin = 0;
        var arabic = 0;
        foreach (var ch in value)
        {
            if (IsLatinLetter(ch))
            {
                latin++;
            }
            else if (IsArabicScriptChar(ch))
            {
                arabic++;
            }
        }

        return latin > arabic;
    }

    private static bool IsLatinLetter(char ch) =>
        ch is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z');

    /// <summary>Arabic, Persian, presentation forms, Arabic-Indic and Persian digits, tatweel, ZWNJ.</summary>
    private static bool IsArabicScriptChar(char ch) =>
        ch == '\u0640' || ch == '\u200c' || ch == '\u200d'
        || (ch >= '\u0600' && ch <= '\u06FF')
        || (ch >= '\u0750' && ch <= '\u077F')
        || (ch >= '\u08A0' && ch <= '\u08FF')
        || (ch >= '\uFB50' && ch <= '\uFDFF')
        || (ch >= '\uFE70' && ch <= '\uFEFF');
}