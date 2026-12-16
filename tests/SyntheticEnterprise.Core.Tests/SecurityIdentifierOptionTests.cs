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
/// Opt-in sIDHistory and foreign security principals (0.16.0). Both are off by default and then leave the world as it was, SIDs included. Each test
/// measures the property the option is for, and a paired test shows the same measure FAILS with the option off.
/// </summary>
public sealed class SecurityIdentifierOptionTests
{
    private static readonly DateTimeOffset GeneratedAt = new(2026, 4, 17, 9, 30, 0, TimeSpan.Zero);

    private static string DomainOf(string sid) => sid[..sid.LastIndexOf('-')];

    // ---------------------------------------------------------------- sIDHistory

    [Fact]
    public void Sid_History_Lands_On_The_Requested_Number_Of_Accounts_And_Groups_With_Retired_Domain_Sids()
    {
        var world = Generate(new IdentityProfile { SidHistory = new SidHistoryProfile { AccountCount = 50, GroupCount = 10, MaxEntriesPerObject = 3 } });
        var accounts = world.Accounts.Where(a => a.SidHistory is { Count: > 0 }).ToList();
        var groups = world.Groups.Where(g => g.SidHistory is { Count: > 0 }).ToList();
        Assert.Equal(50, accounts.Count);
        Assert.Equal(10, groups.Count);
        Assert.All(accounts.Concat<object>(groups), o => { var h = o is DirectoryAccount a ? a.SidHistory! : ((DirectoryGroup)o).SidHistory!; Assert.InRange(h.Count, 1, 3); });
        Assert.All(accounts, a => Assert.Equal("User", a.AccountType));

        var worldDomains = world.Accounts.Select(a => DomainOf(a.ObjectSid!)).Concat(world.Groups.Select(g => DomainOf(g.Sid!))).ToHashSet();
        var entries = accounts.SelectMany(a => a.SidHistory!).Concat(groups.SelectMany(g => g.SidHistory!)).ToList();
        Assert.All(entries, sid => Assert.Matches(@"^S-1-5-21-\d+-\d+-\d+-\d+$", sid));
        Assert.DoesNotContain(entries, sid => worldDomains.Contains(DomainOf(sid)));   // retired: nothing in the world resolves them
    }

    [Fact]
    public void Every_Account_And_Group_Gets_A_Unique_Sid_When_An_Sid_Option_Is_On()
    {
        var world = Generate(new IdentityProfile { SidHistory = new SidHistoryProfile { AccountCount = 5 } });
        var sids = world.Accounts.Select(a => a.ObjectSid).Concat(world.Groups.Select(g => g.Sid)).ToList();
        Assert.All(sids, sid => Assert.Matches(@"^S-1-5-21-\d+-\d+-\d+-\d+$", sid!));
        Assert.Equal(sids.Count, sids.Distinct().Count());
        Assert.Equal(1, world.Accounts.Select(a => DomainOf(a.ObjectSid!)).Distinct().Count());   // one company, one domain SID
    }

    [Fact]
    public void Sid_History_Measure_Fails_With_The_Option_Off()
    {
        var world = Generate(new IdentityProfile());
        Assert.True(world.Accounts.Count(a => a.SidHistory is { Count: > 0 }) < 50, "the measure must be able to fail");
        Assert.All(world.Accounts, a => { Assert.Null(a.ObjectSid); Assert.Null(a.SidHistory); });
        Assert.All(world.Groups, g => { Assert.Null(g.Sid); Assert.Null(g.SidHistory); });
    }

    [Fact]
    public void Sid_History_Is_Deterministic_And_Does_Not_Change_Anything_Else()
    {
        var on = new IdentityProfile { SidHistory = new SidHistoryProfile { AccountCount = 20, GroupCount = 4 } };
        Assert.Equal(Json(Generate(on).Accounts), Json(Generate(on).Accounts));
        var plain = Generate(new IdentityProfile());
        var withHistory = Generate(on);
        Assert.Equal(plain.Accounts.Select(a => a.Id), withHistory.Accounts.Select(a => a.Id));
        Assert.Equal(Json(plain.Accounts.Select(a => a with { ObjectSid = null, SidHistory = null })), Json(withHistory.Accounts.Select(a => a with { ObjectSid = null, SidHistory = null })));
    }

    // ---------------------------------------------------------------- foreign security principals

    private static IdentityProfile FspProfile(int fsps = 30, int trusts = 3) => new() { InterForestTrustCount = trusts, ForeignSecurityPrincipalCount = fsps };

    [Fact]
    public void Foreign_Security_Principals_Stand_For_Accounts_Of_A_Trusted_Forest_And_Join_Groups_Of_The_Resource_Forest()
    {
        var world = Generate(FspProfile(), companies: 3);
        var storeCompany = world.IdentityStores.ToDictionary(s => s.Id, s => s.CompanyId);
        var trustedPairs = world.DirectoryTrusts.SelectMany(t => new[] { (storeCompany[t.SourceIdentityStoreId], storeCompany[t.TargetIdentityStoreId]), (storeCompany[t.TargetIdentityStoreId], storeCompany[t.SourceIdentityStoreId]) }).ToHashSet();
        var accountBySid = world.Accounts.ToDictionary(a => a.ObjectSid!, a => a);
        var groupById = world.Groups.ToDictionary(g => g.Id);
        Assert.Equal(30, world.ForeignSecurityPrincipals.Count);
        foreach (var fsp in world.ForeignSecurityPrincipals)
        {
            var member = accountBySid[fsp.Sid];
            Assert.NotEqual(fsp.CompanyId, member.CompanyId);                        // the member lives in another forest
            Assert.Contains((fsp.CompanyId, member.CompanyId), trustedPairs);        // and that forest is trusted
            var joined = world.GroupMemberships.Where(m => m.MemberObjectId == fsp.Id).ToList();
            Assert.NotEmpty(joined);
            Assert.All(joined, m => { Assert.Equal("ForeignSecurityPrincipal", m.MemberObjectType); Assert.Equal(fsp.CompanyId, groupById[m.GroupId].CompanyId); });
        }

        Assert.Equal(world.ForeignSecurityPrincipals.Count, world.ForeignSecurityPrincipals.Select(f => (f.CompanyId, f.Sid)).Distinct().Count());
    }

    [Fact]
    public void Foreign_Security_Principal_Measure_Fails_With_The_Option_Off_Or_Without_A_Trust()
    {
        Assert.Empty(Generate(new IdentityProfile { InterForestTrustCount = 3 }, companies: 3).ForeignSecurityPrincipals);
        Assert.Empty(Generate(new IdentityProfile { ForeignSecurityPrincipalCount = 30 }, companies: 3).ForeignSecurityPrincipals);   // no trust, no principal (the validator refuses this scenario)
    }

    [Fact]
    public void Foreign_Security_Principals_Are_Deterministic()
        => Assert.Equal(Json(Generate(FspProfile(), companies: 3).ForeignSecurityPrincipals), Json(Generate(FspProfile(), companies: 3).ForeignSecurityPrincipals));

    // ---------------------------------------------------------------- lifecycle and validation

    [Theory]
    [InlineData("$.identity.foreignSecurityPrincipalCount")]
    [InlineData("$.identity.sidHistory")]
    public void Declares_The_Version_That_Introduced_Each_Option(string path)
    {
        Assert.True(ScenarioOptionLifecycleRegistry.Default.TryGetIntroduction(path, out var introduction));
        Assert.Equal("0.16.0", introduction.IntroducedInVersion);
    }

    [Theory]
    [InlineData(-1, 0, 2, 3, 3, "identity-sid-history", "$.identity.sidHistory")]
    [InlineData(0, -1, 2, 3, 3, "identity-sid-history", "$.identity.sidHistory")]
    [InlineData(0, 0, 0, 3, 3, "identity-sid-history", "$.identity.sidHistory")]
    [InlineData(0, 0, 6, 3, 3, "identity-sid-history", "$.identity.sidHistory")]
    [InlineData(1, 1, 2, 0, -1, "identity-foreign-security-principals", "$.identity.foreignSecurityPrincipalCount")]
    [InlineData(1, 1, 2, 0, 5, "identity-foreign-security-principals", "$.identity.foreignSecurityPrincipalCount")]     // principals without a trust
    [InlineData(1, 1, 2, 2, 5, "identity-foreign-security-principals", "$.identity.foreignSecurityPrincipalCount")]     // one company only (see below)
    public void Validator_Rejects_An_Out_Of_Bounds_Option(int accounts, int groups, int maxEntries, int trusts, int fsps, string code, string path)
    {
        var companies = trusts == 2 ? 1 : 3;
        var result = Validate(new IdentityProfile { SidHistory = new SidHistoryProfile { AccountCount = accounts, GroupCount = groups, MaxEntriesPerObject = maxEntries }, InterForestTrustCount = trusts, ForeignSecurityPrincipalCount = fsps }, companies);
        Assert.False(result.IsValid);
        Assert.Equal(path, result.Messages.First(m => m.Code == code).Path);
    }

    [Fact]
    public void Validator_Rejects_Foreign_Security_Principals_Without_A_Hybrid_Directory_And_Says_Why()
    {
        // with no directory identity store there is no trust and nothing to hold a principal: the options would silently produce zero
        var off = Validate(new IdentityProfile { IncludeHybridDirectory = false, InterForestTrustCount = 2, ForeignSecurityPrincipalCount = 30 }, companies: 3);
        var message = off.Messages.First(m => m.Code == "identity-foreign-security-principals");
        Assert.Equal("$.identity.foreignSecurityPrincipalCount", message.Path);
        Assert.Contains("IncludeHybridDirectory", message.Message);
        var on = Validate(new IdentityProfile { IncludeHybridDirectory = true, InterForestTrustCount = 2, ForeignSecurityPrincipalCount = 30 }, companies: 3);
        Assert.DoesNotContain(on.Messages, m => m.Code == "identity-foreign-security-principals");
    }

    [Fact]
    public void Validator_Accepts_Sane_Values()
    {
        var result = Validate(new IdentityProfile { SidHistory = new SidHistoryProfile { AccountCount = 20_000, GroupCount = 500, MaxEntriesPerObject = 3 }, InterForestTrustCount = 2, ForeignSecurityPrincipalCount = 2_000 }, companies: 3);
        Assert.DoesNotContain(result.Messages, m => m.Code is "identity-sid-history" or "identity-foreign-security-principals");
    }

    // ---------------------------------------------------------------- helpers

    private static string Json(object value) => System.Text.Json.JsonSerializer.Serialize(value);

    private static ScenarioValidationResult Validate(IdentityProfile identity, int companies)
    {
        var services = new ServiceCollection().AddSyntheticEnterpriseCore().BuildServiceProvider();
        return services.GetRequiredService<IScenarioValidator>().Validate(new ScenarioEnvelope
        {
            Name = "Sid Option Validation",
            Identity = identity,
            Companies = Enumerable.Range(0, companies).Select(i => new ScenarioCompanyDefinition { Name = "Co " + i, EmployeeCount = 300, Countries = new() { "United States" } }).ToList(),
        });
    }

    // ---------------------------------------------------------------- identity layer regeneration

    [Theory]
    [InlineData(LayerRegenerationMode.ReplaceLayer)]
    [InlineData(LayerRegenerationMode.Merge)]
    public void Regenerating_The_Identity_Layer_Reruns_The_Sid_Stage_And_Leaves_No_Stale_Foreign_Security_Principals(LayerRegenerationMode mode)
    {
        var services = new ServiceCollection().AddSyntheticEnterpriseCore().BuildServiceProvider();
        var identity = new IdentityProfile { InterForestTrustCount = 3, ForeignSecurityPrincipalCount = 30, SidHistory = new SidHistoryProfile { AccountCount = 20, GroupCount = 4 } };
        var first = services.GetRequiredService<IWorldGenerator>().Generate(Context(identity, 3), new CatalogSet());
        Assert.Equal(30, first.World.ForeignSecurityPrincipals.Count);
        var staleIds = first.World.ForeignSecurityPrincipals.Select(f => f.Id).ToHashSet();
        var trustsBefore = first.World.DirectoryTrusts.Count;
        Assert.Equal(3, trustsBefore);

        var layered = services.GetRequiredService<ILayerProcessor>().AddIdentityLayer(first, new LayerProcessingOptions { IdentityMode = mode }).World;

        // every account and group carries a SID again, the principals are the requested number (not stale plus new) and each stands for an account that exists
        Assert.All(layered.Accounts, a => Assert.NotNull(a.ObjectSid));
        Assert.All(layered.Groups, g => Assert.NotNull(g.Sid));
        // a regeneration does not stack a second set of trusts on the first (Replace clears them; Merge keeps the originals)
        Assert.Equal(trustsBefore, layered.DirectoryTrusts.Count);
        Assert.Equal(30, layered.ForeignSecurityPrincipals.Count);
        var accountSids = layered.Accounts.Select(a => a.ObjectSid).ToHashSet();
        Assert.All(layered.ForeignSecurityPrincipals, f => Assert.Contains(f.Sid, accountSids));
        var principalIds = layered.ForeignSecurityPrincipals.Select(f => f.Id).ToHashSet();
        Assert.All(layered.GroupMemberships.Where(m => m.MemberObjectType == "ForeignSecurityPrincipal"), m => Assert.Contains(m.MemberObjectId, principalIds));
        Assert.Equal(20, layered.Accounts.Count(a => a.SidHistory is { Count: > 0 }));
    }

    private static GenerationContext Context(IdentityProfile identity, int companies)
    {
        var names = new[] { "Sid Co", "Second Co", "Third Co" };
        return new GenerationContext
        {
            Seed = 4127,
            GeneratedAt = GeneratedAt,
            Scenario = new ScenarioDefinition
            {
                Name = "Sid Option Test",
                Identity = identity with { IncludeExternalWorkforce = false, IncludeB2BGuests = false },
                Companies = names.Take(companies).Select((name, i) => new ScenarioCompanyDefinition
                {
                    Name = name, Industry = "Manufacturing", EmployeeCount = i == 0 ? 600 : 300, BusinessUnitCount = 2,
                    DepartmentCountPerBusinessUnit = 2, TeamCountPerDepartment = 2, OfficeCount = 2, SharedMailboxCount = 5,
                    ServiceAccountCount = 4, FileShareCount = 4, ServerCount = 6, IncludePrivilegedAccounts = true,
                    Countries = new() { "United States" },
                }).ToList(),
            },
        };
    }

    private static SyntheticEnterpriseWorld Generate(IdentityProfile identity, int companies = 1)
    {
        var services = new ServiceCollection().AddSyntheticEnterpriseCore().BuildServiceProvider();
        var generator = services.GetRequiredService<IWorldGenerator>();
        var names = new[] { "Sid Co", "Second Co", "Third Co" };
        var context = new GenerationContext
        {
            Seed = 4127,
            GeneratedAt = GeneratedAt,
            Scenario = new ScenarioDefinition
            {
                Name = "Sid Option Test",
                Identity = identity with { IncludeExternalWorkforce = false, IncludeB2BGuests = false },
                Companies = names.Take(companies).Select((name, i) => new ScenarioCompanyDefinition
                {
                    Name = name, Industry = "Manufacturing", EmployeeCount = i == 0 ? 600 : 300, BusinessUnitCount = 2,
                    DepartmentCountPerBusinessUnit = 2, TeamCountPerDepartment = 2, OfficeCount = 2, SharedMailboxCount = 5,
                    ServiceAccountCount = 4, FileShareCount = 4, ServerCount = 6, IncludePrivilegedAccounts = true,
                    Countries = new() { "United States" },
                }).ToList(),
            },
        };
        return generator.Generate(context, new CatalogSet()).World;
    }
}
