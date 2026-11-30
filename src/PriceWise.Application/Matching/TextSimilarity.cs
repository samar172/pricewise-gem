namespace PriceWise.Application.Matching;

/// <summary>String similarity used by the matching engine (SRS 4.7): Levenshtein ratio, Jaro-Winkler and token-set ratio, all scored 0 to 100.</summary>
public static class TextSimilarity
{
    public static int Levenshtein(string a, string b)
    {
        if (a.Length == 0) return b.Length;
        if (b.Length == 0) return a.Length;
        var prev = new int[b.Length + 1];
        var cur = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++) prev[j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            cur[0] = i;
            for (var j = 1; j <= b.Length; j++)
                cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            (prev, cur) = (cur, prev);
        }
        return prev[b.Length];
    }

    public static double LevenshteinRatio(string a, string b)
    {
        if (a.Length == 0 && b.Length == 0) return 100;
        var max = Math.Max(a.Length, b.Length);
        return 100.0 * (max - Levenshtein(a, b)) / max;
    }

    public static double JaroWinkler(string a, string b)
    {
        if (a.Length == 0 && b.Length == 0) return 100;
        if (a.Length == 0 || b.Length == 0) return 0;
        var window = Math.Max(0, Math.Max(a.Length, b.Length) / 2 - 1);
        var aMatch = new bool[a.Length];
        var bMatch = new bool[b.Length];
        var matches = 0;
        for (var i = 0; i < a.Length; i++)
        {
            var from = Math.Max(0, i - window);
            var to = Math.Min(b.Length - 1, i + window);
            for (var j = from; j <= to; j++)
            {
                if (bMatch[j] || a[i] != b[j]) continue;
                aMatch[i] = bMatch[j] = true;
                matches++;
                break;
            }
        }
        if (matches == 0) return 0;
        var t = 0;
        var k = 0;
        for (var i = 0; i < a.Length; i++)
        {
            if (!aMatch[i]) continue;
            while (!bMatch[k]) k++;
            if (a[i] != b[k]) t++;
            k++;
        }
        double m = matches;
        var jaro = (m / a.Length + m / b.Length + (m - t / 2.0) / m) / 3.0;
        var prefix = 0;
        for (var i = 0; i < Math.Min(4, Math.Min(a.Length, b.Length)); i++)
        {
            if (a[i] == b[i]) prefix++; else break;
        }
        return 100.0 * (jaro + prefix * 0.1 * (1 - jaro));
    }

    /// <summary>Order-independent comparison: shared tokens count in full, so extra words on one side cost little.</summary>
    public static double TokenSetRatio(string a, string b)
    {
        var ta = new SortedSet<string>(a.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        var tb = new SortedSet<string>(b.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (ta.Count == 0 && tb.Count == 0) return 100;
        if (ta.Count == 0 || tb.Count == 0) return 0;
        var common = ta.Intersect(tb).ToList();
        var onlyA = ta.Except(tb).ToList();
        var onlyB = tb.Except(ta).ToList();
        var s0 = string.Join(" ", common);
        var s1 = string.Join(" ", common.Concat(onlyA)).Trim();
        var s2 = string.Join(" ", common.Concat(onlyB)).Trim();
        return new[] { LevenshteinRatio(s0, s1), LevenshteinRatio(s0, s2), LevenshteinRatio(s1, s2) }.Max();
    }

    /// <summary>Title similarity T of SRS 4.7: the average of the token-set ratio and Jaro-Winkler of the normalised titles.</summary>
    public static double TitleSimilarity(string normalisedA, string normalisedB) =>
        (TokenSetRatio(normalisedA, normalisedB) + JaroWinkler(normalisedA, normalisedB)) / 2.0;
}
