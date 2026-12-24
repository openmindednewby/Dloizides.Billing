using System.Text;
using System.Text.RegularExpressions;

namespace Billing.Documents;

internal static partial class StableFontSubsetNames
{
    private const int PrefixLength = 6;

    public static byte[] Apply(byte[] pdf)
    {
        var text = Encoding.Latin1.GetString(pdf);
        var prefixes = SubsetPrefix().Matches(text).Select(match => match.Groups[1].Value).Distinct(StringComparer.Ordinal).ToList();
        var stable = prefixes.Select((prefix, index) => (prefix, replacement: StablePrefix(index))).ToDictionary(pair => pair.prefix, pair => pair.replacement, StringComparer.Ordinal);
        var replaced = SubsetPrefix().Replace(text, match => "/" + stable[match.Groups[1].Value] + "+");
        return Encoding.Latin1.GetBytes(replaced);
    }

    private static string StablePrefix(int index)
    {
        var letters = new char[PrefixLength];
        for (var position = PrefixLength - 1; position >= 0; position--)
        {
            letters[position] = (char)('A' + (index % 26));
            index /= 26;
        }

        return new string(letters);
    }

    [GeneratedRegex(@"/([A-Z]{6})\+")]
    private static partial Regex SubsetPrefix();
}
