using SyntheticEnterprise.Contracts.Configuration;
using SyntheticEnterprise.Contracts.Models;

namespace SyntheticEnterprise.Core.Generation;

/// <summary>
/// Opt-in incomplete collection (<see cref="CollectionCoverageProfile"/>, 0.15.0): drops a stable, id-hashed share of relationship rows after
/// the world is complete and audited. Rows are removed, never edited, so every kept row is exactly what the complete world held. A scenario
/// without the profile is untouched.
/// </summary>
internal static class CollectionCoverageApplier
{
    public static void Apply(SyntheticEnterpriseWorld world, CollectionCoverageProfile? profile)
    {
        if (profile is null)
        {
            return;
        }

        Thin(world.DeviceSoftwareInstallations, "device-install", profile.SoftwareInstallationKeep, x => x.Id);
        Thin(world.ServerSoftwareInstallations, "server-install", profile.SoftwareInstallationKeep, x => x.Id);
        Thin(world.EndpointAdministrativeAssignments, "endpoint-admin", profile.EndpointAdministrativeAssignmentKeep, x => x.Id);
        Thin(world.EndpointLocalGroupMembers, "endpoint-local-member", profile.EndpointLocalGroupMemberKeep, x => x.Id);

        if (profile.GroupMembershipKeep < 1.0)
        {
            var sizes = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var membership in world.GroupMemberships) sizes[membership.GroupId] = sizes.GetValueOrDefault(membership.GroupId) + 1;
            int protectAt = Math.Max(1, profile.ProtectGroupsWithAtLeastMembers);
            world.GroupMemberships.RemoveAll(m =>
                !string.Equals(m.MemberObjectType, "Group", StringComparison.OrdinalIgnoreCase)
                && sizes.GetValueOrDefault(m.GroupId) < protectAt
                && !Keep("group-membership", m.Id, profile.GroupMembershipKeep));
        }
    }

    private static void Thin<T>(List<T> rows, string domain, double keep, Func<T, string> id)
    {
        if (keep >= 1.0)
        {
            return;
        }

        rows.RemoveAll(row => !Keep(domain, id(row), keep));
    }

    private static bool Keep(string domain, string id, double keep)
        => keep > 0 && StableHash.GetIndex("collection-coverage." + domain, 10_000, id) < keep * 10_000;
}
