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
/// Group nesting is an opt-in scale shape (bead DTEnvDiscovery-dtj58.2): deep, convergent group nesting with
/// cycles, diamonds and one planted chain. Every assertion reads what the world emitted (group-in-group
/// membership records), never how it was produced. With the option off, the world must be exactly what it was.
/// </summary>
public sealed class GroupNestingTests
{
    private const string NestPrefix = "NEST-";
    private const int Hops = 9;
    private static readonly DateTimeOffset GeneratedAt = new(2026, 4, 17, 9, 30, 0, TimeSpan.Zero);

    private static readonly GroupNestingProfile Profile = new()
    {
        TierCount = 5,
        GroupsPerThousandPeople = 150,
        ExtraParentsMean = 1,
        AccountMembershipsMean = 3,
        CycleCount = 3,
        DiamondCount = 3,
        ChainHops = Hops,
    };

    [Fact]
    public void Option_Is_Off_By_Default_And_An_All_Zero_Profile_Changes_Nothing()
    {
        Assert.Null(new IdentityProfile().GroupNesting);

        var baseline = Serialize(Generate(null));
        var zeroed = Serialize(Generate(new GroupNestingProfile()));

        Assert.Equal(baseline, zeroed);
        Assert.DoesNotContain(Generate(null).Groups, group => group.Name.StartsWith(NestPrefix, StringComparison.Ordinal));
    }

    [Fact]
    public void Adds_The_Requested_Number_Of_Nested_Groups_Without_Touching_Baseline_Groups()
    {
        var baseline = Generate(null);
        var world = Generate(Profile);
        var nested = world.Groups.Where(IsNested).ToArray();
        var people = world.People.Count;
        var expectedLayered = (int)Math.Round(people * Profile.GroupsPerThousandPeople / 1000.0, MidpointRounding.AwayFromZero);

        Assert.Equal(expectedLayered + Hops, nested.Length);
        Assert.All(nested, group => Assert.Equal(world.Companies[0].Id, group.CompanyId));
        Assert.All(nested, group => Assert.StartsWith("CN=", group.DistinguishedName, StringComparison.Ordinal));
        Assert.Equal(nested.Length, nested.Select(group => group.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(
            baseline.Groups.Select(group => group.Name).OrderBy(name => name, StringComparer.Ordinal),
            world.Groups.Where(group => !IsNested(group)).Select(group => group.Name).OrderBy(name => name, StringComparer.Ordinal));
    }

    [Fact]
    public void Plants_A_Chain_Of_Exactly_The_Requested_Number_Of_Hops_From_A_User_Account()
    {
        var world = Generate(Profile);
        var graph = new GroupGraph(world);
        var chain = world.Groups.Where(group => group.Name.StartsWith(NestPrefix + "CHAIN-", StringComparison.Ordinal))
            .OrderBy(group => group.Name, StringComparer.Ordinal).ToArray();

        Assert.Equal(Hops, chain.Length);
        var foot = graph.AccountMembers(chain[0].Id);
        Assert.Contains(foot, id => world.Accounts.Single(account => account.Id == id).AccountType == "User");
        for (var i = 0; i + 1 < chain.Length; i++)
        {
            Assert.Contains(chain[i + 1].Id, graph.ParentsOf(chain[i].Id));
        }

        // Account -> chain[0] is hop 1 and each group-in-group edge is one more.
        Assert.True(graph.LongestHopsFromAnyAccount() >= Hops, $"longest chain was {graph.LongestHopsFromAnyAccount()} hops");
    }

    [Fact]
    public void Nests_Beyond_The_Baseline_Depth_Across_The_Requested_Tiers()
    {
        var baselineDepth = new GroupGraph(Generate(null)).LongestGroupNesting();
        var depth = new GroupGraph(Generate(Profile)).LongestGroupNesting();

        Assert.True(baselineDepth <= 1, $"baseline nesting depth was {baselineDepth}");
        Assert.True(depth >= Profile.TierCount - 1, $"nesting depth was {depth}");
    }

    [Fact]
    public void Adds_The_Requested_Number_Of_Disjoint_Three_Group_Cycles()
    {
        var graph = new GroupGraph(Generate(Profile));

        // Cycles are disjoint when added, but a cycle can absorb a group that reaches it through other parents, so the
        // membership is a floor: every cycle contributes at least its three groups, and at least one loop exists.
        var sizes = graph.NonTrivialComponents().ToArray();
        Assert.NotEmpty(sizes);
        Assert.True(sizes.Sum() >= 3 * Profile.CycleCount, $"groups inside cycles: {sizes.Sum()}");
    }

    // S2 spike (cycles row): the shape report counts strongly connected sets of more than one group. Hub-biased parents let
    // injected cycles merge into a few large sets, so the count fell far short of CycleCount (22 of 50+ at full scale).
    [Theory]
    [InlineData(4127)]
    [InlineData(99)]
    [InlineData(1130)]
    public void Every_Injected_Cycle_Is_Its_Own_Strongly_Connected_Set(int seed)
    {
        var dense = new GroupNestingProfile
        {
            TierCount = 6,
            GroupsPerThousandPeople = 250,
            ExtraParentsMean = 1.5,
            AccountMembershipsMean = 1,
            CycleCount = 12,
            DiamondCount = 5,
            ChainHops = 3,
        };

        var graph = new GroupGraph(Generate(dense, seed));

        var sizes = graph.NonTrivialComponents().ToArray();
        Assert.Equal(dense.CycleCount, sizes.Length);
    }

    [Fact]
    public void Adds_Convergent_Diamonds()
    {
        var graph = new GroupGraph(Generate(Profile));

        Assert.True(graph.DiamondLeaves() >= Profile.DiamondCount, $"diamond leaves: {graph.DiamondLeaves()}");
    }

    [Fact]
    public void Gives_User_Accounts_Direct_Memberships_In_The_Lowest_Tier()
    {
        var world = Generate(Profile);
        var nestedIds = world.Groups.Where(IsNested).Select(group => group.Id).ToHashSet(StringComparer.Ordinal);
        var userIds = world.Accounts.Where(account => account.AccountType == "User").Select(account => account.Id).ToHashSet(StringComparer.Ordinal);
        var direct = world.GroupMemberships.Count(m => m.MemberObjectType == "Account" && userIds.Contains(m.MemberObjectId) && nestedIds.Contains(m.GroupId));

        Assert.True(direct >= userIds.Count * Profile.AccountMembershipsMean * 0.6, $"direct nested memberships: {direct}");
    }

    [Fact]
    public void Is_Deterministic_For_A_Seed()
    {
        Assert.Equal(Serialize(Generate(Profile)), Serialize(Generate(Profile)));
        Assert.NotEqual(Serialize(Generate(Profile)), Serialize(Generate(Profile, seed: 99)));
    }

    [Fact]
    public void Declares_The_Version_That_Introduced_It()
    {
        Assert.True(ScenarioOptionLifecycleRegistry.Default.TryGetIntroduction("$.identity.groupNesting", out var introduction));
        Assert.Equal("0.15.0", introduction.IntroducedInVersion);
    }

    [Theory]
    [InlineData(-1, 0, 0)]
    [InlineData(GroupNestingProfile.MaximumTierCount + 1, 0, 0)]
    [InlineData(3, GroupNestingProfile.MaximumChainHops + 1, 0)]
    [InlineData(0, 5, 0)]          // a setting with no tiers cannot be honoured
    [InlineData(3, 0, -1)]
    public void Validator_Rejects_An_Out_Of_Bounds_Profile(int tiers, int chainHops, int cycles)
    {
        var result = Validate(new GroupNestingProfile { TierCount = tiers, ChainHops = chainHops, CycleCount = cycles, GroupsPerThousandPeople = 10 });

        Assert.False(result.IsValid);
        Assert.Contains(result.Messages, message => message.Code == "identity-group-nesting");
    }

    // Copilot (DataGen PR #12): with no tiers, ExtraParentsMean alone cannot be honoured either.
    [Fact]
    public void Validator_Rejects_ExtraParentsMean_Without_Tiers()
    {
        var result = Validate(new GroupNestingProfile { TierCount = 0, ExtraParentsMean = 2 });
        Assert.Contains(result.Messages, message => message.Code == "identity-group-nesting" && message.Severity == ScenarioValidationSeverity.Error);
    }

    [Fact]
    public void Validator_Accepts_A_Sane_Profile_And_An_Absent_One()
    {
        Assert.DoesNotContain(Validate(Profile).Messages, message => message.Code == "identity-group-nesting");
        Assert.DoesNotContain(Validate(null).Messages, message => message.Code == "identity-group-nesting");
    }

    // ---------------------------------------------------------------- helpers

    private static bool IsNested(DirectoryGroup group) => group.Name.StartsWith(NestPrefix, StringComparison.Ordinal);

    private static string Serialize(SyntheticEnterpriseWorld world)
        => JsonSerializer.Serialize(new { world.Groups, world.GroupMemberships });

    private static ScenarioValidationResult Validate(GroupNestingProfile? profile)
    {
        var services = new ServiceCollection().AddSyntheticEnterpriseCore().BuildServiceProvider();
        return services.GetRequiredService<IScenarioValidator>().Validate(new ScenarioEnvelope
        {
            Name = "Group Nesting Validation",
            Identity = new IdentityProfile { GroupNesting = profile },
            Companies = new()
            {
                new ScenarioCompanyDefinition { Name = "Nesting Co", EmployeeCount = 600, Countries = new() { "United States" } },
            },
        });
    }

    private static SyntheticEnterpriseWorld Generate(GroupNestingProfile? profile, int seed = 4127)
    {
        var services = new ServiceCollection().AddSyntheticEnterpriseCore().BuildServiceProvider();
        var generator = services.GetRequiredService<IWorldGenerator>();
        var context = new GenerationContext
        {
            Seed = seed,
            GeneratedAt = GeneratedAt,
            Scenario = new ScenarioDefinition
            {
                Name = "Group Nesting Test",
                Identity = new IdentityProfile { GroupNesting = profile, IncludeExternalWorkforce = false, IncludeB2BGuests = false },
                Companies = new()
                {
                    new ScenarioCompanyDefinition
                    {
                        Name = "Nesting Co",
                        Industry = "Manufacturing",
                        EmployeeCount = 600,
                        BusinessUnitCount = 2,
                        DepartmentCountPerBusinessUnit = 2,
                        TeamCountPerDepartment = 2,
                        OfficeCount = 2,
                        SharedMailboxCount = 5,
                        ServiceAccountCount = 4,
                        IncludePrivilegedAccounts = true,
                        Countries = new() { "United States" },
                    },
                },
            },
        };
        return generator.Generate(context, new CatalogSet()).World;
    }

    /// <summary>The group-in-group graph read back from membership records, with a small, independent SCC routine.</summary>
    private sealed class GroupGraph
    {
        private readonly Dictionary<string, List<string>> _parents = new(StringComparer.Ordinal);
        private readonly Dictionary<string, List<string>> _accountMembers = new(StringComparer.Ordinal);
        private readonly List<string> _groups;
        private int[] _comp = Array.Empty<int>();
        private List<int> _sizes = new();
        private List<int>[] _dag = Array.Empty<List<int>>();

        public GroupGraph(SyntheticEnterpriseWorld world)
        {
            _groups = world.Groups.Select(g => g.Id).ToList();
            foreach (var group in _groups) { _parents[group] = new(); _accountMembers[group] = new(); }
            foreach (var m in world.GroupMemberships)
            {
                if (m.MemberObjectType == "Group" && _parents.ContainsKey(m.MemberObjectId) && _parents.ContainsKey(m.GroupId)) _parents[m.MemberObjectId].Add(m.GroupId);
                else if (m.MemberObjectType == "Account" && _accountMembers.ContainsKey(m.GroupId)) _accountMembers[m.GroupId].Add(m.MemberObjectId);
            }
            Components();
        }

        public IReadOnlyList<string> ParentsOf(string group) => _parents[group];
        public IReadOnlyList<string> AccountMembers(string group) => _accountMembers[group];
        public IEnumerable<int> NonTrivialComponents() => _sizes.Where(size => size > 1);

        private void Components()
        {
            var index = _groups.Select((g, i) => (g, i)).ToDictionary(x => x.g, x => x.i, StringComparer.Ordinal);
            int n = _groups.Count, counter = 0, comps = 0;
            var idx = new int[n]; var low = new int[n]; var on = new bool[n]; _comp = new int[n];
            Array.Fill(idx, -1);
            var stack = new Stack<int>();
            void Visit(int v)
            {
                idx[v] = low[v] = counter++; stack.Push(v); on[v] = true;
                foreach (var pid in _parents[_groups[v]])
                {
                    var u = index[pid];
                    if (idx[u] < 0) { Visit(u); low[v] = Math.Min(low[v], low[u]); }
                    else if (on[u]) low[v] = Math.Min(low[v], idx[u]);
                }
                if (low[v] != idx[v]) return;
                int size = 0, x;
                do { x = stack.Pop(); on[x] = false; _comp[x] = comps; size++; } while (x != v);
                _sizes.Add(size); comps++;
            }
            for (var v = 0; v < n; v++) if (idx[v] < 0) Visit(v);
            _dag = Enumerable.Range(0, comps).Select(_ => new List<int>()).ToArray();
            for (var v = 0; v < n; v++)
                foreach (var pid in _parents[_groups[v]])
                {
                    var a = _comp[v]; var b = _comp[index[pid]];
                    if (a != b) _dag[a].Add(b);
                }
        }

        // Component ids are numbered sinks first, so a parent's depth is always known before its child's.
        private int[] Up()
        {
            var up = new int[_dag.Length];
            for (var c = 0; c < up.Length; c++) foreach (var d in _dag[c]) up[c] = Math.Max(up[c], up[d] + 1);
            return up;
        }

        public int LongestGroupNesting() => Up().DefaultIfEmpty(0).Max();

        public int LongestHopsFromAnyAccount()
        {
            var up = Up();
            var best = 0;
            for (var g = 0; g < _groups.Count; g++)
                if (_accountMembers[_groups[g]].Count > 0) best = Math.Max(best, up[_comp[g]] + 1);
            return best;
        }

        /// <summary>Groups that reach some ancestor along three or more distinct group-in-group paths.</summary>
        public int DiamondLeaves()
        {
            var leaves = 0;
            for (var g = 0; g < _groups.Count; g++)
            {
                var ways = new int[_dag.Length];
                ways[_comp[g]] = 1;
                var hit = false;
                for (var c = _dag.Length - 1; c >= 0; c--)
                {
                    if (ways[c] == 0) continue;
                    foreach (var d in _dag[c]) { ways[d] = Math.Min(3, ways[d] + ways[c]); if (ways[d] >= 3) hit = true; }
                }
                if (hit) leaves++;
            }
            return leaves;
        }
    }
}
