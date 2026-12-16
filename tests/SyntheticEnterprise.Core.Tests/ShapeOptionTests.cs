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
/// Opt-in workload shape for the ADR 0033 spikes (bead DTEnvDiscovery-dtj58.2, council 4.1 table): broad-group share grants, a deeper
/// organizational unit tree, and forest trusts. Every option is off by default and then leaves the world as it was. Each test measures the
/// property the option is for, and a paired test shows the same measure FAILS with the option off, so the measure can tell the two apart.
/// </summary>
public sealed class ShapeOptionTests
{
    private static readonly DateTimeOffset GeneratedAt = new(2026, 4, 17, 9, 30, 0, TimeSpan.Zero);
    private const int Employees = 600;
    private const int BroadMembers = 300;

    // ---------------------------------------------------------------- broad-group share grants

    /// <summary>Fraction of file shares carrying an explicit grant from a group with at least BroadMembers direct members, and how many such groups were used.</summary>
    private static (double Coverage, int GroupsUsed, int BroadGroups, int Shares) BroadCoverage(SyntheticEnterpriseWorld world)
    {
        var direct = world.GroupMemberships.GroupBy(m => m.GroupId).ToDictionary(g => g.Key, g => g.Count());
        var broad = world.Groups.Where(g => !string.Equals(g.GroupType, "Distribution", StringComparison.OrdinalIgnoreCase) && direct.GetValueOrDefault(g.Id) >= BroadMembers).Select(g => g.Id).ToHashSet();
        var shares = world.FileShares.Select(s => s.Id).ToList();
        var granted = world.RepositoryAccessGrants.Where(g => g.RepositoryType == "FileShare" && g.PrincipalType == "Group" && broad.Contains(g.PrincipalObjectId)).ToList();
        return (shares.Count == 0 ? 0 : (double)granted.Select(g => g.RepositoryId).Distinct().Count() / shares.Count, granted.Select(g => g.PrincipalObjectId).Distinct().Count(), broad.Count, shares.Count);
    }

    [Fact]
    public void Broad_Group_Grants_Reach_Most_Shares_From_At_Least_Three_Groups()
    {
        var world = Generate(repositories: new RepositoryProfile { BroadGroupShareGrantFraction = 0.9, BroadGroupShareGrantMinimumMembers = BroadMembers }, fileShares: 80);
        var (coverage, used, broad, shares) = BroadCoverage(world);
        Assert.True(shares >= 60, $"instrument: enough shares ({shares})");
        Assert.True(broad >= 3, $"instrument: at least three broad groups exist ({broad})");
        Assert.True(coverage >= 0.5, $"coverage {coverage:P0}");
        Assert.True(used >= 3, $"broad groups used: {used}");
    }

    [Fact]
    public void Broad_Group_Measure_Fails_With_The_Option_Off()
    {
        var (coverage, used, _, _) = BroadCoverage(Generate(repositories: new RepositoryProfile(), fileShares: 80));
        Assert.True(coverage < 0.5 || used < 3, $"the measure must be able to fail: coverage {coverage:P0}, groups {used}");
    }

    [Fact]
    public void Broad_Group_Grants_Add_Ntfs_Evidence_And_Keep_Every_Baseline_Grant()
    {
        var off = Generate(repositories: new RepositoryProfile(), fileShares: 40);
        var on = Generate(repositories: new RepositoryProfile { BroadGroupShareGrantFraction = 0.9, BroadGroupShareGrantMinimumMembers = BroadMembers }, fileShares: 40);
        var before = off.RepositoryAccessGrants.Select(g => (g.RepositoryId, g.PrincipalObjectId, g.AccessLevel)).ToHashSet();
        var after = on.RepositoryAccessGrants.Select(g => (g.RepositoryId, g.PrincipalObjectId, g.AccessLevel)).ToHashSet();
        Assert.True(before.IsSubsetOf(after));
        Assert.True(after.Count > before.Count);
        var ntfs = on.AccessControlEvidence.Where(e => e.TargetType == "FileShare" && e.SourceSystem == "NTFS").Select(e => (e.TargetId, e.PrincipalObjectId)).ToHashSet();
        Assert.All(on.RepositoryAccessGrants.Where(g => g.RepositoryType == "FileShare"), g => Assert.Contains((g.RepositoryId, g.PrincipalObjectId), ntfs));
    }

    [Fact]
    public void Broad_Group_Grants_Are_Deterministic_And_Off_Changes_Nothing()
    {
        var profile = new RepositoryProfile { BroadGroupShareGrantFraction = 0.5, BroadGroupShareGrantMinimumMembers = BroadMembers };
        Assert.Equal(Json(Generate(repositories: profile).RepositoryAccessGrants), Json(Generate(repositories: profile).RepositoryAccessGrants));
        Assert.Equal(0, new RepositoryProfile().BroadGroupShareGrantFraction);
        Assert.Equal(Json(Generate(repositories: new RepositoryProfile()).RepositoryAccessGrants), Json(Generate(repositories: new RepositoryProfile { BroadGroupShareGrantFraction = 0 }).RepositoryAccessGrants));
    }

    // ---------------------------------------------------------------- organizational unit depth

    private static int OuDepth(SyntheticEnterpriseWorld world)
    {
        var parent = world.OrganizationalUnits.ToDictionary(o => o.Id, o => o.ParentOuId);
        int Depth(string id) { var d = 1; var cur = id; while (parent.TryGetValue(cur, out var p) && !string.IsNullOrEmpty(p)) { d++; cur = p!; if (d > 100) throw new InvalidOperationException("cycle"); } return d; }
        return world.OrganizationalUnits.Max(o => Depth(o.Id));
    }

    [Fact]
    public void Organizational_Unit_Depth_Reaches_The_Requested_Depth()
    {
        Assert.Equal(12, OuDepth(Generate(identity: new IdentityProfile { OrganizationalUnitDepth = 12 })));
        Assert.Equal(24, OuDepth(Generate(identity: new IdentityProfile { OrganizationalUnitDepth = IdentityProfile.MaximumOrganizationalUnitDepth })));
    }

    [Fact]
    public void Organizational_Unit_Depth_Measure_Fails_With_The_Option_Off()
        => Assert.True(OuDepth(Generate(identity: new IdentityProfile())) < 12, "the measure must be able to fail");

    [Fact]
    public void Organizational_Unit_Depth_Adds_Only_The_Chain()
    {
        var off = Generate(identity: new IdentityProfile());
        var on = Generate(identity: new IdentityProfile { OrganizationalUnitDepth = 12 });
        Assert.Equal(off.OrganizationalUnits.Count + 9, on.OrganizationalUnits.Count);   // three units already lie on the path
        var baseline = off.OrganizationalUnits.Select(o => (o.Name, o.DistinguishedName)).ToHashSet();
        Assert.True(baseline.IsSubsetOf(on.OrganizationalUnits.Select(o => (o.Name, o.DistinguishedName)).ToHashSet()));
        Assert.Equal(off.OrganizationalUnits.Count, Generate(identity: new IdentityProfile { OrganizationalUnitDepth = 0 }).OrganizationalUnits.Count);
    }

    // ---------------------------------------------------------------- forest trusts

    [Fact]
    public void Forest_Trusts_Join_The_Primary_Domains_Of_Different_Companies()
    {
        var world = Generate(identity: new IdentityProfile { InterForestTrustCount = 2 }, companies: 3);
        var primary = world.IdentityStores.Where(s => s.StoreType == "ActiveDirectoryDomain" && s.EnvironmentRole == "Source").ToDictionary(s => s.Id, s => s.CompanyId);
        Assert.Equal(2, world.DirectoryTrusts.Count);
        Assert.All(world.DirectoryTrusts, t =>
        {
            Assert.True(primary.ContainsKey(t.SourceIdentityStoreId) && primary.ContainsKey(t.TargetIdentityStoreId));
            Assert.NotEqual(primary[t.SourceIdentityStoreId], primary[t.TargetIdentityStoreId]);
            Assert.Equal("Forest", t.TrustType);
        });
        Assert.Equal(2, world.DirectoryTrusts.Select(t => (t.SourceIdentityStoreId, t.TargetIdentityStoreId)).Distinct().Count());
    }

    [Fact]
    public void Forest_Trust_Measure_Fails_With_The_Option_Off()
        => Assert.True(Generate(identity: new IdentityProfile(), companies: 3).DirectoryTrusts.Count < 2, "the measure must be able to fail");

    [Fact]
    public void Forest_Trusts_Are_Never_Invented_Beyond_The_Pairs()
    {
        Assert.Equal(3, Generate(identity: new IdentityProfile { InterForestTrustCount = 50 }, companies: 3).DirectoryTrusts.Count);
        Assert.Empty(Generate(identity: new IdentityProfile { InterForestTrustCount = 5 }, companies: 1).DirectoryTrusts);
    }

    // ---------------------------------------------------------------- lifecycle and validation

    [Theory]
    [InlineData("$.repositories.broadGroupShareGrantFraction")]
    [InlineData("$.identity.organizationalUnitDepth")]
    [InlineData("$.identity.interForestTrustCount")]
    public void Declares_The_Version_That_Introduced_Each_Option(string path)
    {
        Assert.True(ScenarioOptionLifecycleRegistry.Default.TryGetIntroduction(path, out var introduction));
        Assert.Equal("0.16.0", introduction.IntroducedInVersion);
    }

    [Theory]
    [InlineData(-0.1, 1000, 0, 0, "repositories-broad-group-grants")]
    [InlineData(1.1, 1000, 0, 0, "repositories-broad-group-grants")]
    [InlineData(0.5, 0, 0, 0, "repositories-broad-group-minimum-members")]
    [InlineData(0, 1000, -1, 0, "identity-organizational-unit-depth")]
    [InlineData(0, 1000, 25, 0, "identity-organizational-unit-depth")]
    [InlineData(0, 1000, 0, -1, "identity-inter-forest-trusts")]
    public void Validator_Rejects_An_Out_Of_Bounds_Option(double fraction, int minimum, int depth, int trusts, string code)
    {
        var result = Validate(new RepositoryProfile { BroadGroupShareGrantFraction = fraction, BroadGroupShareGrantMinimumMembers = minimum }, new IdentityProfile { OrganizationalUnitDepth = depth, InterForestTrustCount = trusts });
        Assert.False(result.IsValid);
        Assert.Contains(result.Messages, m => m.Code == code);
        // the message names the field that is wrong, not its neighbour
        var path = result.Messages.Single(m => m.Code == code).Path;
        Assert.Equal(code switch { "repositories-broad-group-grants" => "$.repositories.broadGroupShareGrantFraction", "repositories-broad-group-minimum-members" => "$.repositories.broadGroupShareGrantMinimumMembers", "identity-organizational-unit-depth" => "$.identity.organizationalUnitDepth", _ => "$.identity.interForestTrustCount" }, path);
    }

    [Fact]
    public void Validator_Accepts_Sane_Values()
    {
        var result = Validate(new RepositoryProfile { BroadGroupShareGrantFraction = 0.6, BroadGroupShareGrantMinimumMembers = 100000 }, new IdentityProfile { OrganizationalUnitDepth = 12, InterForestTrustCount = 2 });
        Assert.DoesNotContain(result.Messages, m => m.Code is "repositories-broad-group-grants" or "repositories-broad-group-minimum-members" or "identity-organizational-unit-depth" or "identity-inter-forest-trusts");
    }

    // ---------------------------------------------------------------- helpers

    private static string Json(object value) => JsonSerializer.Serialize(value);

    private static ScenarioValidationResult Validate(RepositoryProfile repositories, IdentityProfile identity)
    {
        var services = new ServiceCollection().AddSyntheticEnterpriseCore().BuildServiceProvider();
        return services.GetRequiredService<IScenarioValidator>().Validate(new ScenarioEnvelope
        {
            Name = "Shape Option Validation",
            Repositories = repositories,
            Identity = identity,
            Companies = new() { new ScenarioCompanyDefinition { Name = "Shape Co", EmployeeCount = Employees, Countries = new() { "United States" } } },
        });
    }

    private static SyntheticEnterpriseWorld Generate(RepositoryProfile? repositories = null, IdentityProfile? identity = null, int companies = 1, int fileShares = 12)
    {
        var services = new ServiceCollection().AddSyntheticEnterpriseCore().BuildServiceProvider();
        var generator = services.GetRequiredService<IWorldGenerator>();
        var names = new[] { "Shape Co", "Second Co", "Third Co" };
        var context = new GenerationContext
        {
            Seed = 4127,
            GeneratedAt = GeneratedAt,
            Scenario = new ScenarioDefinition
            {
                Name = "Shape Option Test",
                Identity = (identity ?? new IdentityProfile()) with { IncludeExternalWorkforce = false, IncludeB2BGuests = false },
                Repositories = repositories ?? new RepositoryProfile(),
                Companies = names.Take(companies).Select((name, i) => new ScenarioCompanyDefinition
                {
                    Name = name, Industry = "Manufacturing", EmployeeCount = i == 0 ? Employees : 40, BusinessUnitCount = 2,
                    DepartmentCountPerBusinessUnit = 2, TeamCountPerDepartment = 2, OfficeCount = 2, SharedMailboxCount = 5,
                    ServiceAccountCount = 4, FileShareCount = i == 0 ? fileShares : 4, ServerCount = 10, IncludePrivilegedAccounts = true,
                    Countries = new() { "United States" },
                }).ToList(),
            },
        };
        return generator.Generate(context, new CatalogSet()).World;
    }
}
