using SyntheticEnterprise.Contracts.Configuration;
using SyntheticEnterprise.Contracts.Models;

namespace SyntheticEnterprise.Core.Generation.Identity;

/// <summary>
/// Plans the opt-in layered group nesting (<see cref="GroupNestingProfile"/>, introduced in 0.15.0). The plan adds
/// groups and memberships only; it never changes a baseline record, and it is a pure function of the profile, the
/// company's people and accounts and the seed-independent <see cref="StableHash"/>, so a profile reproduces the same
/// shape on every run. Tier 0 holds the groups accounts belong to; each group joins groups in the tiers above it.
/// </summary>
internal static class GroupNestingPlanner
{
    private const string Domain = "GroupNesting";
    private const double TierRatio = 0.55;

    public sealed record Plan(IReadOnlyList<DirectoryGroup> Groups, IReadOnlyList<DirectoryGroupMembership> Memberships);

    public static Plan Build(
        GroupNestingProfile profile,
        Company company,
        int peopleCount,
        IReadOnlyList<DirectoryAccount> userAccounts,
        Func<string, string, string, DirectoryGroup> createGroup,
        Func<string, string, string, DirectoryGroupMembership> createMembership)
    {
        var groups = new List<DirectoryGroup>();
        var memberships = new List<DirectoryGroupMembership>();
        if (profile.TierCount <= 0)
        {
            return new Plan(groups, memberships);
        }

        var tierCount = profile.TierCount;
        var layered = (int)Math.Round(peopleCount * profile.GroupsPerThousandPeople / 1000.0, MidpointRounding.AwayFromZero);
        layered = Math.Max(layered, tierCount);

        // Tier sizes fall geometrically; whatever rounding leaves over goes to tier 0.
        var sizes = new int[tierCount];
        var weightSum = 0.0;
        var weight = 1.0;
        for (var t = 0; t < tierCount; t++) { weightSum += weight; weight *= TierRatio; }
        weight = 1.0;
        var assigned = 0;
        for (var t = 1; t < tierCount; t++)
        {
            weight *= TierRatio;
            sizes[t] = Math.Max(1, (int)(layered * weight / weightSum));
            assigned += sizes[t];
        }
        sizes[0] = Math.Max(1, layered - assigned);

        var tiers = new List<DirectoryGroup>[tierCount];
        for (var t = 0; t < tierCount; t++)
        {
            tiers[t] = new List<DirectoryGroup>(sizes[t]);
            var scope = t == 0 ? "Global" : "DomainLocal";
            for (var k = 0; k < sizes[t]; k++)
            {
                var group = createGroup($"NEST-T{t}-{k:D5}", scope, $"Nested access group, tier {t}");
                tiers[t].Add(group);
                groups.Add(group);
            }
        }

        var parentsOf = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var childrenOf = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var seen = new HashSet<(string Group, string Member)>();

        void Join(string parentId, string childId)
        {
            if (parentId == childId || !seen.Add((parentId, childId)))
            {
                return;
            }

            memberships.Add(createMembership(parentId, childId, "Group"));
            if (!parentsOf.TryGetValue(childId, out var list)) { parentsOf[childId] = list = new List<string>(); }
            list.Add(parentId);
            if (!childrenOf.TryGetValue(parentId, out var kids)) { childrenOf[parentId] = kids = new List<string>(); }
            kids.Add(childId);
        }

        // Every group reachable from start by following the given adjacency (start included).
        HashSet<string> Reach(string start, Dictionary<string, List<string>> adjacency)
        {
            var visited = new HashSet<string>(StringComparer.Ordinal) { start };
            var stack = new Stack<string>();
            stack.Push(start);
            while (stack.Count > 0)
            {
                if (!adjacency.TryGetValue(stack.Pop(), out var next)) { continue; }
                foreach (var n in next) { if (visited.Add(n)) { stack.Push(n); } }
            }

            return visited;
        }

        // Low ranks are hubs: the smaller of two hashed picks, so a few groups gather most children.
        int HubPick(int count, string purpose, params string?[] parts)
            => Math.Min(StableHash.GetIndex(Domain, count, [purpose, "a", .. parts]), StableHash.GetIndex(Domain, count, [purpose, "b", .. parts]));

        for (var t = 0; t + 1 < tierCount; t++)
        {
            foreach (var group in tiers[t])
            {
                var parentCount = 1;
                var coin = 0;
                // Extra parents: each additional one is taken with probability mean / (1 + mean), capped.
                while (coin < 8 && profile.ExtraParentsMean > 0
                    && StableHash.GetIndex(Domain, 1_000_000, [company.Id, "extra", group.Id, coin.ToString()]) < 1_000_000 * profile.ExtraParentsMean / (1 + profile.ExtraParentsMean))
                {
                    parentCount++;
                    coin++;
                }

                for (var p = 0; p < parentCount; p++)
                {
                    var up = Math.Min(tierCount - 1, t + 1 + (StableHash.GetIndex(Domain, 10, [company.Id, "skip", group.Id, p.ToString()]) < 3 ? 1 : 0));
                    Join(tiers[up][HubPick(tiers[up].Count, "parent", company.Id, group.Id, p.ToString())].Id, group.Id);
                }
            }
        }

        // Diamonds: one group in three groups that all sit in a single group above them.
        for (var d = 0; d < profile.DiamondCount && tierCount >= 3; d++)
        {
            for (var attempt = 0; attempt < 24; attempt++)
            {
                var low = StableHash.GetIndex(Domain, tierCount - 2, [company.Id, "dtier", d.ToString(), attempt.ToString()]);
                if (tiers[low + 1].Count < 3)
                {
                    continue;
                }

                var leaf = tiers[low][StableHash.GetIndex(Domain, tiers[low].Count, [company.Id, "dleaf", d.ToString(), attempt.ToString()])];
                var top = tiers[low + 2][StableHash.GetIndex(Domain, tiers[low + 2].Count, [company.Id, "dtop", d.ToString(), attempt.ToString()])];
                var mids = new List<DirectoryGroup>();
                for (var m = 0; m < 40 && mids.Count < 3; m++)
                {
                    var mid = tiers[low + 1][StableHash.GetIndex(Domain, tiers[low + 1].Count, [company.Id, "dmid", d.ToString(), attempt.ToString(), m.ToString()])];
                    if (mids.All(x => x.Id != mid.Id)) { mids.Add(mid); }
                }

                if (mids.Count < 3)
                {
                    continue;
                }

                foreach (var mid in mids) { Join(mid.Id, leaf.Id); Join(top.Id, mid.Id); }
                break;
            }
        }

        // Cycles: a in b in c, then c in a. Each cycle must be its own strongly connected set: closing it makes every group
        // that lies on any upward path from a to c part of the loop, so a candidate whose loop would take in a group of an
        // earlier cycle is skipped. Without that, hub parents let cycles merge into a few large sets and the count of
        // distinct cycles falls far below CycleCount.
        var inCycle = new HashSet<string>(StringComparer.Ordinal);
        var made = 0;
        for (var attempt = 0; attempt < profile.CycleCount * 80 && made < profile.CycleCount && tierCount >= 3; attempt++)
        {
            var low = StableHash.GetIndex(Domain, tierCount - 2, [company.Id, "ctier", attempt.ToString()]);
            var a = tiers[low][StableHash.GetIndex(Domain, tiers[low].Count, [company.Id, "ca", attempt.ToString()])];
            if (inCycle.Contains(a.Id) || !parentsOf.TryGetValue(a.Id, out var aParents))
            {
                continue;
            }

            var b = aParents[StableHash.GetIndex(Domain, aParents.Count, [company.Id, "cb", attempt.ToString()])];
            if (inCycle.Contains(b) || !parentsOf.TryGetValue(b, out var bParents))
            {
                continue;
            }

            var c = bParents[StableHash.GetIndex(Domain, bParents.Count, [company.Id, "cc", attempt.ToString()])];
            if (inCycle.Contains(c) || c == a.Id)
            {
                continue;
            }

            // The loop that c-in-a closes: everything above a (reachable through parents) that is also below c.
            var loop = Reach(a.Id, parentsOf);
            loop.IntersectWith(Reach(c, childrenOf));
            if (loop.Overlaps(inCycle))
            {
                continue;
            }

            inCycle.UnionWith(loop);
            Join(a.Id, c);
            made++;
        }

        // One planted chain: a user account, then ChainHops groups, each a member of the next.
        if (profile.ChainHops > 0 && userAccounts.Count > 0)
        {
            var chain = new List<DirectoryGroup>();
            for (var i = 0; i < profile.ChainHops; i++)
            {
                var group = createGroup($"NEST-CHAIN-{i:D2}", "DomainLocal", $"Planted membership chain, hop {i + 1}");
                chain.Add(group);
                groups.Add(group);
            }

            for (var i = 0; i + 1 < chain.Count; i++) { Join(chain[i + 1].Id, chain[i].Id); }
            var foot = userAccounts[StableHash.GetIndex(Domain, userAccounts.Count, [company.Id, "chainfoot"])];
            memberships.Add(createMembership(chain[0].Id, foot.Id, "Account"));
        }

        // Direct memberships of user accounts in tier 0, hub-biased so a few groups become very large.
        if (profile.AccountMembershipsMean > 0)
        {
            var mean = profile.AccountMembershipsMean;
            foreach (var account in userAccounts)
            {
                var count = 0;
                var extraMean = Math.Max(0.0, mean - 1);
                var extra = 0;
                while (extra < 64 && extraMean > 0
                    && StableHash.GetIndex(Domain, 1_000_000, [company.Id, "am", account.Id, extra.ToString()]) < 1_000_000 * extraMean / (1 + extraMean))
                {
                    extra++;
                }

                count = mean >= 1
                    ? 1 + extra
                    : (StableHash.GetIndex(Domain, 1_000_000, [company.Id, "am0", account.Id]) < 1_000_000 * mean ? 1 : 0);
                var picked = new HashSet<int>();
                for (var i = 0; i < count; i++)
                {
                    var idx = HubPick(tiers[0].Count, "acct", company.Id, account.Id, i.ToString());
                    if (picked.Add(idx)) { memberships.Add(createMembership(tiers[0][idx].Id, account.Id, "Account")); }
                }
            }
        }

        return new Plan(groups, memberships);
    }
}
