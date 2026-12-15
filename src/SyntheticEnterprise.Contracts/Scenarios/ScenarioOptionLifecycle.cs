namespace SyntheticEnterprise.Contracts.Scenarios;

/// <summary>
/// Declares the DataGen version that introduced a scenario option, so the option can later be
/// retired through <see cref="ScenarioOptionRetirement"/> as a data change rather than new code.
/// </summary>
/// <param name="Path">The option's <c>$.</c>-style JSON path within a scenario document.</param>
/// <param name="IntroducedInVersion">The DataGen version that first read the option.</param>
/// <param name="Summary">What the option controls, in one line.</param>
public sealed record ScenarioOptionIntroduction(
    string Path,
    string IntroducedInVersion,
    string Summary);

/// <summary>
/// Declares a scenario option that DataGen no longer reads. A scenario document that still sets
/// the option would otherwise deserialize cleanly and lose the setting without any report.
/// </summary>
/// <param name="Path">The option's <c>$.</c>-style JSON path within a scenario document.</param>
/// <param name="RetiredInVersion">The DataGen version that stopped reading the option.</param>
/// <param name="Replacement">
/// What an author should use instead, or <see langword="null"/> when nothing replaces the option.
/// </param>
public sealed record ScenarioOptionRetirement(
    string Path,
    string RetiredInVersion,
    string? Replacement)
{
    /// <summary>
    /// Builds the author-facing text, which always names the option, the version that retired it,
    /// and the replacement, so the text is identical wherever the retirement is reported.
    /// </summary>
    public string Describe()
    {
        var replacement = Replacement is null
            ? "Nothing replaces it."
            : $"It is replaced by {Replacement}.";

        return $"Scenario option '{Path}' was retired in DataGen {RetiredInVersion} and is no longer read. "
            + $"{replacement} Remove the retired option from the scenario.";
    }
}

/// <summary>
/// The registry of scenario option versions. Introducing or retiring an option is a change to the
/// tables below and to nothing else.
/// </summary>
public sealed class ScenarioOptionLifecycleRegistry
{
    private static readonly ScenarioOptionIntroduction[] DefaultIntroductions =
    {
        new(
            "$.infrastructure.effectiveSecurityConfigurationEndpointCount",
            "0.13.0",
            "Number of Windows endpoints that receive an effective local security policy object."),
        new(
            "$.identity.accountOwnershipConditionCount",
            "0.13.0",
            "Number of times each documented directory account ownership condition is emitted per company."),
        new(
            "$.identity.groupNesting",
            "0.15.0",
            "Opt-in layered, convergent and cyclic security group nesting with one planted membership chain, for scale and traversal testing."),
        new(
            "$.repositories.extraFileShareAceMean",
            "0.15.0",
            "Opt-in mean number of additional explicit access control entries on each file share, for scale testing of file-share access shape."),
        new(
            "$.observedData.collectionCoverage",
            "0.15.0",
            "Opt-in incomplete collection: keeps only a stated fraction of installation, membership and administration rows, to model a sparser collected graph."),
        new(
            "$.repositories.broadGroupShareGrantFraction",
            "0.16.0",
            "Opt-in explicit read grant from a very large group on a stated fraction of file shares, for supernode access shape."),
        new(
            "$.identity.organizationalUnitDepth",
            "0.16.0",
            "Opt-in deeper organizational unit tree: one chain of nested units under the workstation tree down to a stated depth."),
        new(
            "$.identity.interForestTrustCount",
            "0.16.0",
            "Opt-in forest trusts between the companies' primary directory domains."),
        new(
            "$.identity.foreignSecurityPrincipalCount",
            "0.16.0",
            "Opt-in foreign security principals: cross-forest group membership stored the way a directory stores it, over the generated trusts."),
        new(
            "$.identity.sidHistory",
            "0.16.0",
            "Opt-in sIDHistory on a stated number of accounts and groups, with SIDs of a retired source domain.")
    };

    private static readonly ScenarioOptionRetirement[] DefaultRetirements =
    {
        new(
            "$.identity.legacyDirectoryIdentifierVariantCount",
            "0.13.0",
            "the explicit versioned directory account cases added to the identity profile in 0.13.0, "
                + "which describe real directory conditions instead of copying one person's employee "
                + "identifier onto another person's account")
    };

    private readonly Dictionary<string, ScenarioOptionIntroduction> _introductionsByPath;
    private readonly Dictionary<string, ScenarioOptionRetirement> _retirementsByPath;

    public ScenarioOptionLifecycleRegistry(
        IEnumerable<ScenarioOptionIntroduction> introductions,
        IEnumerable<ScenarioOptionRetirement> retirements)
    {
        Introductions = introductions.ToList();
        Retirements = retirements.ToList();

        // Scenario deserialization is case-insensitive, so option matching must be as well.
        _introductionsByPath = Introductions.ToDictionary(
            introduction => introduction.Path,
            StringComparer.OrdinalIgnoreCase);
        _retirementsByPath = Retirements.ToDictionary(
            retirement => retirement.Path,
            StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The registry DataGen itself uses.</summary>
    public static ScenarioOptionLifecycleRegistry Default { get; } =
        new(DefaultIntroductions, DefaultRetirements);

    /// <summary>Options that declare the version which introduced them.</summary>
    public IReadOnlyList<ScenarioOptionIntroduction> Introductions { get; }

    /// <summary>Options DataGen no longer reads.</summary>
    public IReadOnlyList<ScenarioOptionRetirement> Retirements { get; }

    public bool TryGetIntroduction(string path, out ScenarioOptionIntroduction introduction)
        => _introductionsByPath.TryGetValue(path, out introduction!);

    public bool TryGetRetirement(string path, out ScenarioOptionRetirement retirement)
        => _retirementsByPath.TryGetValue(path, out retirement!);
}
