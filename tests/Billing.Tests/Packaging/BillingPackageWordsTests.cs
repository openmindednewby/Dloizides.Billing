using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Billing.EntityFrameworkCore;

namespace Billing.Tests.Packaging;

public sealed partial class BillingPackageWordsTests
{
    private static readonly HashSet<string> ConsumerWordHashes = new(StringComparer.Ordinal)
    {
        "6ef7f1fc577431ff119067eae8152dd190add7d9a788cdf982cfea9e13313ffb",
        "4cf4e835e228cc2d977d64f9ed2e4a80d8296b3bc9f8269ed0c7855a26ad0249",
        "9e786cce0d95f0f608958afef7a476a21f6c6fb3dce981d2ac054b5f1e9cb921",
        "f96c94f287038f69433b5a9a759654085e09564156ec90b1c8c754c8c001dc18",
        "e3456bc1f4d270f4a97933758645fdc21e39642b31ca343c1818f7972ac27906",
    };

    private static readonly string[] ScannedExtensions = [".cs", ".csproj", ".props", ".json", ".sql", ".md", ".xml"];

    [Fact]
    public void AC_L16_BillingPackage_NoConsumerProductNames_InSourceFiles()
    {
        var root = FindRepositoryRoot();
        var files = Directory.EnumerateFiles(Path.Combine(root, "src"), "*", SearchOption.AllDirectories)
            .Where(path => !IsBuildOutput(path))
            .Where(path => ScannedExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
            .Append(Path.Combine(root, "README.md"))
            .Append(Path.Combine(root, "Directory.Build.props"))
            .Where(File.Exists)
            .ToList();

        var hits = files
            .SelectMany(path => ConsumerWordsIn(File.ReadAllText(path)).Select(word => $"{Path.GetRelativePath(root, path)}: {word}"))
            .ToList();

        Assert.NotEmpty(files);
        Assert.True(hits.Count == 0, "Consumer product words in the shared package source:\n" + string.Join('\n', hits));
    }

    [Fact]
    public void AC_L16_BillingPackage_NoConsumerProductNames_InCompiledNames()
    {
        Assembly[] assemblies = [typeof(BillingAccount).Assembly, typeof(BillingDbContext).Assembly];

        var names = assemblies
            .SelectMany(assembly => assembly.GetTypes())
            .SelectMany(type => type.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Select(member => $"{type.FullName}.{member.Name}")
                .Append(type.FullName ?? type.Name))
            .Concat(assemblies.SelectMany(assembly => assembly.GetManifestResourceNames()))
            .ToList();
        var hits = names.Where(name => ConsumerWordsIn(name).Any()).Distinct(StringComparer.Ordinal).ToList();

        Assert.Contains(names, name => name.EndsWith(nameof(BillingAccount), StringComparison.Ordinal));
        Assert.True(hits.Count == 0, "Consumer product words in compiled type or member names:\n" + string.Join('\n', hits));
    }

    [Fact]
    public void ConsumerWordsIn_GenericChargeText_FindsNone()
    {
        const string text = "ParcelDepot seats per seat-day, unit:parcel, OneOff setup fee";

        var found = ConsumerWordsIn(text).ToList();

        Assert.Empty(found);
    }

    private static IEnumerable<string> ConsumerWordsIn(string text) =>
        WordRun().Matches(text)
            .SelectMany(match => Candidates(match.Value))
            .Where(candidate => ConsumerWordHashes.Contains(Sha256(candidate)))
            .Distinct(StringComparer.Ordinal);

    private static IEnumerable<string> Candidates(string run)
    {
        var parts = CamelPart().Matches(run).Select(part => part.Value).Prepend(run);
        return parts
            .Select(part => part.ToLowerInvariant())
            .SelectMany(part => part.EndsWith('s') ? new[] { part, part[..^1] } : new[] { part });
    }

    private static string Sha256(string word) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(word)));

    private static bool IsBuildOutput(string path) =>
        path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(segment => segment is "bin" or "obj");

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Billing.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Billing.slnx not found above " + AppContext.BaseDirectory);
    }

    [GeneratedRegex("[A-Za-z]+")]
    private static partial Regex WordRun();

    [GeneratedRegex("[A-Z]?[a-z]+|[A-Z]+(?![a-z])")]
    private static partial Regex CamelPart();
}
