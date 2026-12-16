using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using SyntheticEnterprise.Contracts.Abstractions;
using SyntheticEnterprise.Contracts.Configuration;
using SyntheticEnterprise.Core.Abstractions;
using SyntheticEnterprise.Core.DependencyInjection;
using SyntheticEnterprise.Exporting.Contracts;
using SyntheticEnterprise.Exporting.Profiles;
using SyntheticEnterprise.Exporting.Services;
using SyntheticEnterprise.Exporting.Writers;

namespace SyntheticEnterprise.Tests;

/// <summary>
/// A world generated and exported with every opt-in option off must be byte for byte what 0.15.0 wrote, so content hashes of existing exports do
/// not move for a feature nobody turned on. <see cref="Expected"/> was measured by running exactly this generation and export on the 0.15.0 source
/// (commit dba4c01), not on a fixture built for the test: it is the SHA-256 over every exported file's relative path and bytes, in path order.
/// </summary>
public sealed class AllOptionsOffExportIdentityTests
{
    private const string Expected = "3dd754b891be753458e183388aa6bd47256d736ca2d1a9273b661de7e01a547a";

    [Fact]
    public void Export_With_Every_Option_Off_Is_Byte_Identical_To_0_15_0()
    {
        using var services = new ServiceCollection().AddSyntheticEnterpriseCore().BuildServiceProvider();
        var generator = services.GetRequiredService<IWorldGenerator>();
        var scenario = new ScenarioDefinition
        {
            Name = "All Options Off",
            Timeline = new TimelineProfile { Enabled = true, StartAtUtc = "2026-01-01T00:00:00Z", DurationDays = 30, SnapshotDays = new() { 0, 10, 20, 30 } },
            Companies = new()
            {
                new ScenarioCompanyDefinition { Name = "Alpha Co", Industry = "Manufacturing", EmployeeCount = 300, BusinessUnitCount = 2, DepartmentCountPerBusinessUnit = 2, TeamCountPerDepartment = 2, OfficeCount = 2, SharedMailboxCount = 4, ServiceAccountCount = 4, FileShareCount = 6, ServerCount = 6, DatabaseCount = 3, CollaborationSiteCount = 3, IncludePrivilegedAccounts = true, Countries = new() { "United States" } },
                new ScenarioCompanyDefinition { Name = "Beta Co", Industry = "Manufacturing", EmployeeCount = 60, BusinessUnitCount = 1, DepartmentCountPerBusinessUnit = 2, TeamCountPerDepartment = 2, OfficeCount = 1, SharedMailboxCount = 2, ServiceAccountCount = 2, FileShareCount = 2, ServerCount = 3, IncludePrivilegedAccounts = true, Countries = new() { "United States" } },
            },
        };
        var result = generator.Generate(new GenerationContext { Seed = 20260722, GeneratedAt = new DateTimeOffset(2026, 7, 22, 0, 0, 0, TimeSpan.Zero), Scenario = scenario }, new CatalogSet());

        var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(temp);
        try
        {
            var coordinator = new WorldExportCoordinator(new NormalizedEntityTableProvider(), new NormalizedLinkTableProvider(), new JsonArtifactWriter(), new ExportManifestBuilder(), new ExportSummaryBuilder(), new ExportPathResolver());
            var manifest = coordinator.Export(result, new ExportRequest { Format = ExportSerializationFormat.Json, OutputPath = temp, IncludeManifest = true, IncludeSummary = true, ExportedAtUtc = new DateTimeOffset(2026, 7, 22, 0, 0, 0, TimeSpan.Zero) });
            var files = Directory.EnumerateFiles(manifest.OutputPath, "*", SearchOption.AllDirectories)
                .Select(f => Path.GetRelativePath(manifest.OutputPath, f).Replace((char)92, '/')).OrderBy(f => f, StringComparer.Ordinal).ToList();
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            foreach (var file in files)
            {
                hash.AppendData(Encoding.UTF8.GetBytes(file + (char)10));
                hash.AppendData(File.ReadAllBytes(Path.Combine(manifest.OutputPath, file.Replace('/', Path.DirectorySeparatorChar))));
            }

            var actual = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
            Assert.True(Expected == actual, $"files {files.Count}, hash {actual}");
        }
        finally { Directory.Delete(temp, true); }
    }
}
