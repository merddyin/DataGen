using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SyntheticEnterprise.Contracts.Abstractions;
using SyntheticEnterprise.Contracts.Configuration;
using SyntheticEnterprise.Contracts.Models;
using SyntheticEnterprise.Contracts.Scenarios;
using SyntheticEnterprise.Core.Abstractions;
using SyntheticEnterprise.Core.DependencyInjection;
using SyntheticEnterprise.Core.Scenarios;
using SyntheticEnterprise.Core.Services;

namespace SyntheticEnterprise.Core.Tests;

/// <summary>
/// Opt-in explicit ACL density on file shares (bead DTEnvDiscovery-dtj58.2). Baseline shares carry about one grant each,
/// which cannot exercise file-share ACL shape at scale. The option adds grants with matching NTFS evidence, never touches
/// the baseline ones, and with the option off the world is exactly what it was.
/// </summary>
public sealed class FileShareAclDensityTests
{
    private const double Mean = 25;
    private static readonly DateTimeOffset GeneratedAt = new(2026, 4, 17, 9, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Option_Is_Off_By_Default_And_Zero_Changes_Nothing()
    {
        Assert.Equal(0, new RepositoryProfile().ExtraFileShareAceMean);
        Assert.Equal(Serialize(Generate(0, includeKey: false)), Serialize(Generate(0, includeKey: true)));
    }

    [Fact]
    public void Adds_Distinct_Grants_To_File_Shares_Near_The_Requested_Mean()
    {
        var baseline = Generate(0);
        var world = Generate(Mean);
        var shares = world.FileShares.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        var baseGrants = baseline.RepositoryAccessGrants.Count(g => g.RepositoryType == "FileShare");
        var grants = world.RepositoryAccessGrants.Where(g => g.RepositoryType == "FileShare").ToArray();

        Assert.True(shares.Count >= 6, $"shares: {shares.Count}");
        Assert.True(grants.Length - baseGrants >= shares.Count * Mean * 0.5, $"extra grants: {grants.Length - baseGrants}");
        Assert.Equal(grants.Length, grants.Select(g => (g.RepositoryId, g.PrincipalObjectId)).Distinct().Count());
    }

    // Copilot (DataGen PR #12): a mean below one used to give every share one extra entry, so 0.3 behaved like 1.
    [Fact]
    public void A_Mean_Below_One_Adds_About_That_Many_Entries_Per_Share_Not_One_Each()
    {
        const double fractional = 0.3;
        long shares = 0, extra = 0;
        for (var seed = 1; seed <= 12; seed++)
        {
            var baseline = Generate(0, seed: seed);
            var world = Generate(fractional, seed: seed);
            shares += world.FileShares.Count;
            extra += world.RepositoryAccessGrants.Count(g => g.RepositoryType == "FileShare")
                - baseline.RepositoryAccessGrants.Count(g => g.RepositoryType == "FileShare");
        }

        Assert.True(shares >= 50, $"instrument: enough shares to measure a mean ({shares})");
        var perShare = (double)extra / shares;
        Assert.True(perShare > fractional * 0.5 && perShare < fractional * 1.6, $"extra entries per share: {perShare:F3} for a mean of {fractional}");
    }

    [Fact]
    public void Every_Added_Grant_Names_A_Real_Principal_And_Has_Ntfs_Evidence()
    {
        var world = Generate(Mean);
        var groupIds = world.Groups.Select(g => g.Id).ToHashSet(StringComparer.Ordinal);
        var accountIds = world.Accounts.Select(a => a.Id).ToHashSet(StringComparer.Ordinal);

        foreach (var grant in world.RepositoryAccessGrants.Where(g => g.RepositoryType == "FileShare"))
        {
            Assert.True(
                grant.PrincipalType == "Group" ? groupIds.Contains(grant.PrincipalObjectId) : accountIds.Contains(grant.PrincipalObjectId),
                $"{grant.Id}: unknown principal {grant.PrincipalObjectId}");
        }

        var ntfs = world.AccessControlEvidence
            .Where(e => e.TargetType == "FileShare" && e.SourceSystem == "NTFS")
            .Select(e => (e.TargetId, e.PrincipalObjectId)).ToHashSet();
        var added = world.RepositoryAccessGrants.Where(g => g.RepositoryType == "FileShare").ToArray();
        Assert.All(added, grant => Assert.Contains((grant.RepositoryId, grant.PrincipalObjectId), ntfs));
    }

    [Fact]
    public void Leaves_Every_Baseline_Grant_Untouched()
    {
        var baseline = Generate(0).RepositoryAccessGrants.Select(g => (g.RepositoryId, g.PrincipalObjectId, g.AccessLevel)).ToHashSet();
        var world = Generate(Mean).RepositoryAccessGrants.Select(g => (g.RepositoryId, g.PrincipalObjectId, g.AccessLevel)).ToHashSet();

        Assert.True(baseline.IsSubsetOf(world));
    }

    [Fact]
    public void Is_Deterministic_For_A_Seed()
    {
        Assert.Equal(Serialize(Generate(Mean)), Serialize(Generate(Mean)));
        Assert.NotEqual(Serialize(Generate(Mean)), Serialize(Generate(Mean, seed: 99)));
    }

    [Fact]
    public void Declares_The_Version_That_Introduced_It()
    {
        Assert.True(ScenarioOptionLifecycleRegistry.Default.TryGetIntroduction("$.repositories.extraFileShareAceMean", out var introduction));
        Assert.Equal("0.15.0", introduction.IntroducedInVersion);
    }

    [Theory]
    [InlineData(-1, 0.07, 0.03)]
    [InlineData(5, -0.1, 0.03)]
    [InlineData(5, 1.1, 0.03)]
    [InlineData(5, 0.07, 2)]
    public void Validator_Rejects_An_Out_Of_Bounds_Profile(double mean, double accountShare, double heavy)
    {
        var result = Validate(new RepositoryProfile { ExtraFileShareAceMean = mean, ExtraFileShareAceAccountShare = accountShare, ExtraFileShareAceHeavyShareFraction = heavy });

        Assert.False(result.IsValid);
        Assert.Contains(result.Messages, message => message.Code == "repositories-file-share-aces");
    }

    [Fact]
    public void Validator_Accepts_A_Sane_Profile()
        => Assert.DoesNotContain(Validate(new RepositoryProfile { ExtraFileShareAceMean = Mean }).Messages, m => m.Code == "repositories-file-share-aces");

    private static string Serialize(SyntheticEnterpriseWorld world)
        => JsonSerializer.Serialize(new { world.RepositoryAccessGrants, world.AccessControlEvidence });

    private static ScenarioValidationResult Validate(RepositoryProfile repositories)
    {
        var services = new ServiceCollection().AddSyntheticEnterpriseCore().BuildServiceProvider();
        return services.GetRequiredService<IScenarioValidator>().Validate(new ScenarioEnvelope
        {
            Name = "File Share Acl Validation",
            Repositories = repositories,
            Companies = new() { new ScenarioCompanyDefinition { Name = "Acl Co", EmployeeCount = 600, Countries = new() { "United States" } } },
        });
    }

    private static SyntheticEnterpriseWorld Generate(double mean, int seed = 4127, bool includeKey = true)
    {
        var services = new ServiceCollection().AddSyntheticEnterpriseCore().BuildServiceProvider();
        var generator = services.GetRequiredService<IWorldGenerator>();
        var context = new GenerationContext
        {
            Seed = seed,
            GeneratedAt = GeneratedAt,
            Scenario = new ScenarioDefinition
            {
                Name = "File Share Acl Test",
                Identity = new IdentityProfile { IncludeExternalWorkforce = false, IncludeB2BGuests = false },
                Repositories = includeKey ? new RepositoryProfile { ExtraFileShareAceMean = mean } : new RepositoryProfile(),
                Companies = new()
                {
                    new ScenarioCompanyDefinition
                    {
                        Name = "Acl Co", Industry = "Manufacturing", EmployeeCount = 600, BusinessUnitCount = 2,
                        DepartmentCountPerBusinessUnit = 2, TeamCountPerDepartment = 2, OfficeCount = 2, SharedMailboxCount = 5,
                        ServiceAccountCount = 4, FileShareCount = 12, ServerCount = 10, IncludePrivilegedAccounts = true,
                        Countries = new() { "United States" },
                    },
                },
            },
        };
        return generator.Generate(context, new CatalogSet()).World;
    }
}
