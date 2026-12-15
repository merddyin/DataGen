using System;
using System.Collections.Generic;

namespace SyntheticEnterprise.Exporting.Contracts;

public sealed class EntityTableDescriptor<TRecord>
{
    public required string LogicalName { get; init; }
    public required string RelativePathStem { get; init; }
    public required IReadOnlyList<string> Columns { get; init; }
    public required Func<object, IEnumerable<TRecord>> RecordAccessor { get; init; }
    public required Func<TRecord, IReadOnlyDictionary<string, object?>> RowProjector { get; init; }
    public required Func<TRecord, string> SortKeySelector { get; init; }

    /// <summary>
    /// When true, a table with no rows is not written and has no manifest entry. Used by tables that belong to an opt-in option, so a world
    /// generated without the option exports exactly the files an earlier version did.
    /// </summary>
    public bool OmitWhenEmpty { get; init; }

    /// <summary>
    /// Columns that are left out of the table, its rows and its manifest entry when no row has a value for them. Used by columns that belong
    /// to an opt-in option, so a world generated without the option exports exactly the bytes an earlier version did.
    /// </summary>
    public IReadOnlyList<string> OmitColumnsWhenAllEmpty { get; init; } = Array.Empty<string>();
}
