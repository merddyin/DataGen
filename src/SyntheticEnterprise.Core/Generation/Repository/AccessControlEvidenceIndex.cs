using System.Runtime.CompilerServices;
using SyntheticEnterprise.Contracts.Models;

namespace SyntheticEnterprise.Core.Generation.Repository;

/// <summary>
/// Constant-time duplicate test for access control evidence. The generator used to scan the whole evidence list
/// for every entry it added, which is quadratic and stops being usable at 100,000 seats. The index answers exactly
/// the question the scan answered (same company, principal, target type, target, right and access type, compared
/// case-insensitively) and catches up on evidence appended by anyone else before each answer, so the result is
/// identical to the scan.
/// </summary>
internal sealed class AccessControlEvidenceIndex
{
    private sealed class State
    {
        public readonly HashSet<string> Keys = new(StringComparer.Ordinal);
        public int Synced;
    }

    private readonly ConditionalWeakTable<SyntheticEnterpriseWorld, State> _states = new();

    public bool Contains(SyntheticEnterpriseWorld world, string companyId, string? principal, string? targetType, string? targetId, string? right, string? accessType)
        => Sync(world).Keys.Contains(Key(companyId, principal, targetType, targetId, right, accessType));

    public void Add(SyntheticEnterpriseWorld world, AccessControlEvidenceRecord record)
    {
        var state = Sync(world);
        state.Keys.Add(Key(record.CompanyId, record.PrincipalObjectId, record.TargetType, record.TargetId, record.RightName, record.AccessType));
        state.Synced = world.AccessControlEvidence.Count;
    }

    private State Sync(SyntheticEnterpriseWorld world)
    {
        var state = _states.GetOrCreateValue(world);
        var evidence = world.AccessControlEvidence;
        if (evidence.Count < state.Synced)
        {
            state.Keys.Clear();
            state.Synced = 0;
        }

        for (var i = state.Synced; i < evidence.Count; i++)
        {
            var e = evidence[i];
            state.Keys.Add(Key(e.CompanyId, e.PrincipalObjectId, e.TargetType, e.TargetId, e.RightName, e.AccessType));
        }

        state.Synced = evidence.Count;
        return state;
    }

    private static string Key(string? company, string? principal, string? targetType, string? targetId, string? right, string? accessType)
        => string.Join('\u001f', company, principal?.ToUpperInvariant(), targetType?.ToUpperInvariant(), targetId?.ToUpperInvariant(), right?.ToUpperInvariant(), accessType?.ToUpperInvariant());
}
