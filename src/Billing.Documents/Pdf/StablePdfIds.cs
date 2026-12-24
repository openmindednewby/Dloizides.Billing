using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Billing.Documents;

internal static partial class StablePdfIds
{
    private const int PrefixLength = 6;
    private const int RegexTimeoutMs = 2000;
    private const int GuidBytes = 16;

    public static byte[] Apply(byte[] pdf, string seed)
    {
        var text = Encoding.Latin1.GetString(pdf);
        var prefixes = Stable(SubsetPrefix.Matches(text), StablePrefix);
        var uuids = Stable(XmpUuid.Matches(text), index => StableGuid(seed, index));
        var named = SubsetPrefix.Replace(text, match => "/" + prefixes[Value(match)] + "+");
        var stable = XmpUuid.Replace(named, match => "uuid:" + uuids[Value(match)]);
        return Encoding.Latin1.GetBytes(stable);
    }

    private static string Value(Match match) => match.Groups["value"].Value;

    private static Dictionary<string, string> Stable(MatchCollection matches, Func<int, string> replacement) =>
        matches.Select(Value).Distinct(StringComparer.Ordinal).Select((value, index) => (value, index))
            .ToDictionary(pair => pair.value, pair => replacement(pair.index), StringComparer.Ordinal);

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

    private static string StableGuid(string seed, int index) =>
        new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(seed + "#" + index.ToString(CultureInfo.InvariantCulture))).AsSpan(0, GuidBytes)).ToString();

    [GeneratedRegex(@"/(?<value>[A-Z]{6})\+", RegexOptions.ExplicitCapture, RegexTimeoutMs)]
    private static partial Regex SubsetPrefix { get; }

    [GeneratedRegex(@"uuid:(?<value>[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})", RegexOptions.ExplicitCapture, RegexTimeoutMs)]
    private static partial Regex XmpUuid { get; }
}
