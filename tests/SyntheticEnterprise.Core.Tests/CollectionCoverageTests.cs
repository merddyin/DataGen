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
/// Opt-in incomplete collection (bead DTEnvDiscovery-dtj58.2): a complete DataGen world is 6 edges per node, the pilot's collected graph
/// is 2.3. The option keeps a stated fraction of relationship rows, deterministically, protects nesting and very large groups, and with the
/// option off the world is exactly what it was.
/// </summary>
public sealed class CollectionCoverageTests
{
    private static readonly DateTimeOffset GeneratedAt = new(2026, 4, 17, 9, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Option_Is_Off_By_Default_And_An_All_Ones_Profile_Changes_Nothing()
    {
        Assert.Null(new ObservedDataProfile().CollectionCoverage);
        Assert.Equal(Serialize(Generate(null)), Serialize(Generate(new CollectionCoverageProfile())));
    }

    [Fact]
    public void Keeps_About_The_Requested_Fraction_Of_Installations_And_Admin_Assignments()
    {
        var full = Generate(null);
        var sparse = Generate(new CollectionCoverageProfile { SoftwareInstallationKeep = 0.25, EndpointAdministrativeAssignmentKeep = 0.5 });

        AssertNear(full.DeviceSoftwareInstallations.Count * 0.25, sparse.DeviceSoftwareInstallations.Count);
        AssertNear(full.ServerSoftwareInstallations.Count * 0.25, sparse.ServerSoftwareInstallations.Count, minimumTolerance: 8);
        AssertNear(full.EndpointAdministrativeAssignments.Count * 0.5, sparse.EndpointAdministrativeAssignments.Count);
        Assert.Equal(full.Devices.Count, sparse.Devices.Count);
    }

    [Fact]
    public void Kept_Rows_Are_A_Subset_Of_The_Complete_World_Rows_Unchanged()
    {
        var full = Generate(null).DeviceSoftwareInstallations.Select(i => (i.Id, i.DeviceId, i.SoftwareId)).ToHashSet();
        var sparse = Generate(new CollectionCoverageProfile { SoftwareInstallationKeep = 0.3 }).DeviceSoftwareInstallations.Select(i => (i.Id, i.DeviceId, i.SoftwareId)).ToArray();

        Assert.NotEmpty(sparse);
        Assert.All(sparse, row => Assert.Contains(row, full));
    }

    [Fact]
    public void Never_Drops_Group_In_Group_Memberships_Or_Memberships_Of_Large_Groups()
    {
        var full = Generate(null);
        var sparse = Generate(new CollectionCoverageProfile { GroupMembershipKeep = 0.1, ProtectGroupsWithAtLeastMembers = 200 });
        var fullSizes = full.GroupMemberships.GroupBy(m => m.GroupId).ToDictionary(g => g.Key, g => g.Count());
        var large = fullSizes.Where(x => x.Value >= 200).Select(x => x.Key).ToHashSet();

        Assert.NotEmpty(large);
        Assert.Equal(full.GroupMemberships.Count(m => m.MemberObjectType == "Group"), sparse.GroupMemberships.Count(m => m.MemberObjectType == "Group"));
        Assert.Equal(full.GroupMemberships.Count(m => large.Contains(m.GroupId)), sparse.GroupMemberships.Count(m => large.Contains(m.GroupId)));
        var unprotectedFull = full.GroupMemberships.Count(m => m.MemberObjectType != "Group" && !large.Contains(m.GroupId));
        var unprotectedSparse = sparse.GroupMemberships.Count(m => m.MemberObjectType != "Group" && !large.Contains(m.GroupId));
        Assert.True(unprotectedFull > 200, $"unprotected memberships in the complete world: {unprotectedFull}");
        Assert.InRange(unprotectedSparse, unprotectedFull * 0.04, unprotectedFull * 0.25);
    }

    [Fact]
    public void Is_Deterministic_For_A_Seed()
    {
        var profile = new CollectionCoverageProfile { SoftwareInstallationKeep = 0.4, GroupMembershipKeep = 0.4 };

        Assert.Equal(Serialize(Generate(profile)), Serialize(Generate(profile)));
        Assert.NotEqual(Serialize(Generate(profile)), Serialize(Generate(profile, seed: 99)));
    }

    [Fact]
    public void Declares_The_Version_That_Introduced_It()
    {
        Assert.True(ScenarioOptionLifecycleRegistry.Default.TryGetIntroduction("$.observedData.collectionCoverage", out var introduction));
        Assert.Equal("0.15.0", introduction.IntroducedInVersion);
    }

    [Theory]
    [InlineData(-0.1, 1.0)]
    [InlineData(1.5, 1.0)]
    [InlineData(1.0, -1)]
    public void Validator_Rejects_An_Out_Of_Bounds_Profile(double installKeep, double membershipKeep)
    {
        var result = Validate(new CollectionCoverageProfile { SoftwareInstallationKeep = installKeep, GroupMembershipKeep = membershipKeep });

        Assert.False(result.IsValid);
        Assert.Contains(result.Messages, message => message.Code == "observed-data-collection-coverage");
    }

    [Fact]
    public void Validator_Accepts_A_Sane_Profile()
        => Assert.DoesNotContain(Validate(new CollectionCoverageProfile { SoftwareInstallationKeep = 0.2 }).Messages, m => m.Code == "observed-data-collection-coverage");

    private static void AssertNear(double expected, int actual, double minimumTolerance = 5)
        => Assert.InRange(actual, expected - Math.Max(minimumTolerance, expected * 0.15), expected + Math.Max(minimumTolerance, expected * 0.15));

    private static string Serialize(SyntheticEnterpriseWorld w)
        => JsonSerializer.Serialize(new { w.DeviceSoftwareInstallations, w.ServerSoftwareInstallations, w.GroupMemberships, w.EndpointAdministrativeAssignments, w.EndpointLocalGroupMembers });

    private static ScenarioValidationResult Validate(CollectionCoverageProfile profile)
    {
        var services = new ServiceCollection().AddSyntheticEnterpriseCore().BuildServiceProvider();
        return services.GetRequiredService<IScenarioValidator>().Validate(new ScenarioEnvelope
        {
            Name = "Coverage Validation",
            ObservedData = new ObservedDataProfile { CollectionCoverage = profile },
            Companies = new() { new ScenarioCompanyDefinition { Name = "Cov Co", EmployeeCount = 600, Countries = new() { "United States" } } },
        });
    }

    private static SyntheticEnterpriseWorld Generate(CollectionCoverageProfile? coverage, int seed = 4127)
    {
        var services = new ServiceCollection().AddSyntheticEnterpriseCore().BuildServiceProvider();
        var generator = services.GetRequiredService<IWorldGenerator>();
        var context = new GenerationContext
        {
            Seed = seed,
            GeneratedAt = GeneratedAt,
            Scenario = new ScenarioDefinition
            {
                Name = "Coverage Test",
                Identity = new IdentityProfile { IncludeExternalWorkforce = false, IncludeB2BGuests = false },
                ObservedData = new ObservedDataProfile { CollectionCoverage = coverage },
                Companies = new()
                {
                    new ScenarioCompanyDefinition
                    {
                        Name = "Cov Co", Industry = "Manufacturing", EmployeeCount = 600, BusinessUnitCount = 2, DepartmentCountPerBusinessUnit = 2,
                        TeamCountPerDepartment = 2, OfficeCount = 2, SharedMailboxCount = 5, ServiceAccountCount = 4, ServerCount = 12,
                        IncludePrivilegedAccounts = true, Countries = new() { "United States" },
                    },
                },
            },
        };
        return generator.Generate(context, new CatalogSet()).World;
    }
}
