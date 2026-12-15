using System.Runtime.CompilerServices;

namespace SyntheticEnterprise.Core.Generation;

/// <summary>
/// Constant-time "is there already one like this" and "first one with this key" for an append-only world list. Generators
/// used to answer those with <c>list.Any(...)</c> / <c>list.FirstOrDefault(...)</c> per insert, which is quadratic and
/// dominates generation at 15,000 employees and beyond. The index answers the same question (first element wins, exactly
/// what <c>FirstOrDefault</c> returns) and, before each answer, catches up on anything appended to the list by other code.
/// If the list ever shrinks it is rebuilt.
/// </summary>
internal sealed class AppendOnlyKeyIndex<T> where T : class
{
    private sealed class State
    {
        public readonly Dictionary<string, T> First = new(StringComparer.Ordinal);
        public int Synced;
    }

    private readonly ConditionalWeakTable<List<T>, State> _states = new();
    private readonly Func<T, string> _key;

    public AppendOnlyKeyIndex(Func<T, string> key) { _key = key; }

    public bool Contains(List<T> list, string key) => Sync(list).First.ContainsKey(key);

    public bool TryGetFirst(List<T> list, string key, out T? item)
    {
        bool found = Sync(list).First.TryGetValue(key, out var value);
        item = value;
        return found;
    }

    public void Add(List<T> list, T item)
    {
        var state = Sync(list);
        list.Add(item);
        state.First.TryAdd(_key(item), item);
        state.Synced = list.Count;
    }

    private State Sync(List<T> list)
    {
        var state = _states.GetOrCreateValue(list);
        if (list.Count < state.Synced) { state.First.Clear(); state.Synced = 0; }
        for (var i = state.Synced; i < list.Count; i++) state.First.TryAdd(_key(list[i]), list[i]);
        state.Synced = list.Count;
        return state;
    }
}

/// <summary>Case-insensitive SAM account name and UPN sets over an append-only account list, kept current instead of rebuilt per call.</summary>
internal sealed class AccountNameIndex
{
    private sealed class State
    {
        public readonly HashSet<string> Sam = new(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> Upn = new(StringComparer.OrdinalIgnoreCase);
        public int Synced;
    }

    private readonly ConditionalWeakTable<List<SyntheticEnterprise.Contracts.Models.DirectoryAccount>, State> _states = new();

    public (HashSet<string> Sam, HashSet<string> Upn) Current(List<SyntheticEnterprise.Contracts.Models.DirectoryAccount> accounts)
    {
        var state = _states.GetOrCreateValue(accounts);
        if (accounts.Count < state.Synced) { state.Sam.Clear(); state.Upn.Clear(); state.Synced = 0; }
        for (var i = state.Synced; i < accounts.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(accounts[i].SamAccountName)) state.Sam.Add(accounts[i].SamAccountName);
            if (!string.IsNullOrWhiteSpace(accounts[i].UserPrincipalName)) state.Upn.Add(accounts[i].UserPrincipalName);
        }

        state.Synced = accounts.Count;
        return (state.Sam, state.Upn);
    }
}
