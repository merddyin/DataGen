using SyntheticEnterprise.Contracts.Configuration;
using SyntheticEnterprise.Contracts.Models;

namespace SyntheticEnterprise.Core.Generation.Identity;

/// <summary>
/// The opt-in security identifier stage (0.16.0), run after every generator has added its accounts and groups, so each account and group is
/// covered: SIDs, sIDHistory and foreign security principals. Not run, and no SID emitted, unless one of the options is on.
/// </summary>
internal static class SecurityIdentifierStage
{
    /// <summary>
    /// Opt-in (0.16.0): gives every account and group a SID (S-1-5-21-domain-RID, one domain SID per company, RIDs from 1104), puts sIDHistory on
    /// the requested number of accounts and groups, and creates foreign security principals across the generated trusts. Nothing here runs, and
    /// no SID is emitted, unless one of the two options is on.
    /// </summary>
    internal static void Apply(SyntheticEnterpriseWorld world, IdentityProfile identity)
    {
        var history = identity.SidHistory;
        var wantHistory = history is not null && (history.AccountCount > 0 || history.GroupCount > 0);
        if (!wantHistory && identity.ForeignSecurityPrincipalCount <= 0) { return; }

        const string Domain = "SecurityIdentifier";
        static string Part(string seed, int k) => (1_000_000_000L + StableHash.GetIndex(Domain, 2_000_000_000, [seed, k.ToString(System.Globalization.CultureInfo.InvariantCulture)])).ToString(System.Globalization.CultureInfo.InvariantCulture);
        static string DomainSid(string seed) => $"S-1-5-21-{Part(seed, 1)}-{Part(seed, 2)}-{Part(seed, 3)}";

        var accountHistory = new HashSet<string>(StringComparer.Ordinal);
        var groupHistory = new HashSet<string>(StringComparer.Ordinal);
        if (wantHistory)
        {
            accountHistory = world.Accounts.Where(a => a.AccountType == "User").OrderBy(a => StableHash.GetIndex(Domain, int.MaxValue, [a.Id, "history"])).ThenBy(a => a.Id, StringComparer.Ordinal)
                .Take(history!.AccountCount).Select(a => a.Id).ToHashSet(StringComparer.Ordinal);
            groupHistory = world.Groups.Where(g => string.Equals(g.GroupType, "Security", StringComparison.OrdinalIgnoreCase)).OrderBy(g => StableHash.GetIndex(Domain, int.MaxValue, [g.Id, "history"])).ThenBy(g => g.Id, StringComparer.Ordinal)
                .Take(history.GroupCount).Select(g => g.Id).ToHashSet(StringComparer.Ordinal);
        }

        // Entries are SIDs of retired source domains: three per company, none of which is a domain in this world, so nothing resolves them.
        List<string> HistoryFor(string id, string companyId)
        {
            var count = 1 + StableHash.GetIndex(Domain, history!.MaxEntriesPerObject, [id, "count"]);
            var entries = new List<string>(count);
            for (var j = 0; j < count; j++)
            {
                var retired = DomainSid($"retired:{companyId}:{StableHash.GetIndex(Domain, 3, [id, "domain", j.ToString(System.Globalization.CultureInfo.InvariantCulture)])}");
                var rid = 1100 + StableHash.GetIndex(Domain, 100_000, [id, "rid", j.ToString(System.Globalization.CultureInfo.InvariantCulture)]);
                var sid = $"{retired}-{rid.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
                if (!entries.Contains(sid)) { entries.Add(sid); }
            }

            return entries;
        }

        var domainSids = world.Companies.ToDictionary(c => c.Id, c => DomainSid(c.Id), StringComparer.Ordinal);
        var nextRid = world.Companies.ToDictionary(c => c.Id, _ => 1104, StringComparer.Ordinal);
        string NextSid(string companyId)
        {
            if (!domainSids.TryGetValue(companyId, out var domainSid)) { domainSids[companyId] = domainSid = DomainSid(companyId); nextRid[companyId] = 1104; }
            return $"{domainSid}-{(nextRid[companyId]++).ToString(System.Globalization.CultureInfo.InvariantCulture)}";
        }

        for (var i = 0; i < world.Accounts.Count; i++)
        {
            var account = world.Accounts[i];
            world.Accounts[i] = account with { ObjectSid = NextSid(account.CompanyId), SidHistory = accountHistory.Contains(account.Id) ? HistoryFor(account.Id, account.CompanyId) : null };
        }

        for (var i = 0; i < world.Groups.Count; i++)
        {
            var group = world.Groups[i];
            world.Groups[i] = group with { Sid = NextSid(group.CompanyId), SidHistory = groupHistory.Contains(group.Id) ? HistoryFor(group.Id, group.CompanyId) : null };
        }

        CreateForeignSecurityPrincipals(world, identity.ForeignSecurityPrincipalCount);
    }

    /// <summary>
    /// Foreign security principals, the way a directory stores a cross-forest membership: an object in the resource forest whose common name is
    /// the member's SID, listed as a member of a (preferably domain local) group of the resource forest. Only across a trust that exists: which
    /// forest is the resource forest follows the trust's direction (outbound: the source trusts the target, so the source holds the principals;
    /// inbound: the reverse; bidirectional: either, by hash). A member already represented in a forest gets one more group, not a second object.
    /// </summary>
    private static void CreateForeignSecurityPrincipals(SyntheticEnterpriseWorld world, int count)
    {
        if (count <= 0 || world.DirectoryTrusts.Count == 0) { return; }
        const string Domain = "ForeignSecurityPrincipal";
        var stores = world.IdentityStores.ToDictionary(s => s.Id, StringComparer.Ordinal);
        var usersByCompany = world.Accounts.Where(a => a.AccountType == "User" && a.ObjectSid is not null).GroupBy(a => a.CompanyId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.OrderBy(a => a.Id, StringComparer.Ordinal).ToList(), StringComparer.Ordinal);
        var groupsByCompany = world.Groups.Where(g => string.Equals(g.GroupType, "Security", StringComparison.OrdinalIgnoreCase)).GroupBy(g => g.CompanyId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => (g.Where(x => string.Equals(x.Scope, "DomainLocal", StringComparison.OrdinalIgnoreCase)).OrderBy(x => x.Id, StringComparer.Ordinal).ToList() is { Count: > 0 } local ? local : g.OrderBy(x => x.Id, StringComparer.Ordinal).ToList()), StringComparer.Ordinal);
        var principals = new Dictionary<(string Company, string Account), ForeignSecurityPrincipal>();
        var memberships = new HashSet<(string Group, string Principal)>();
        var created = 0;
        var membershipNumber = 0;
        for (var attempt = 0; created < count && attempt < count * 40; attempt++)
        {
            var a = attempt.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var trust = world.DirectoryTrusts[StableHash.GetIndex(Domain, world.DirectoryTrusts.Count, [a, "trust"])];
            if (!stores.TryGetValue(trust.SourceIdentityStoreId, out var source) || !stores.TryGetValue(trust.TargetIdentityStoreId, out var target)) { continue; }
            var sourceIsResource = trust.Direction switch
            {
                "Outbound" => true,
                "Inbound" => false,
                _ => StableHash.GetIndex(Domain, 2, [a, "side"]) == 0,
            };
            var resource = sourceIsResource ? source : target;
            var accountForest = sourceIsResource ? target : source;
            if (!usersByCompany.TryGetValue(accountForest.CompanyId, out var users) || !groupsByCompany.TryGetValue(resource.CompanyId, out var groups)) { continue; }
            var member = users[StableHash.GetIndex(Domain, users.Count, [a, "member"])];
            var group = groups[StableHash.GetIndex(Domain, groups.Count, [a, "group"])];
            if (!principals.TryGetValue((resource.CompanyId, member.Id), out var principal))
            {
                principal = new ForeignSecurityPrincipal { Id = $"FSP-{(created + 1).ToString("D6", System.Globalization.CultureInfo.InvariantCulture)}", CompanyId = resource.CompanyId, IdentityStoreId = resource.Id, Sid = member.ObjectSid! };
                principals[(resource.CompanyId, member.Id)] = principal;
                world.ForeignSecurityPrincipals.Add(principal);
                created++;
            }

            if (memberships.Add((group.Id, principal.Id))) { world.GroupMemberships.Add(new DirectoryGroupMembership { Id = $"MEMF-{(++membershipNumber).ToString("D6", System.Globalization.CultureInfo.InvariantCulture)}", GroupId = group.Id, MemberObjectId = principal.Id, MemberObjectType = "ForeignSecurityPrincipal" }); }
        }
    }
}
