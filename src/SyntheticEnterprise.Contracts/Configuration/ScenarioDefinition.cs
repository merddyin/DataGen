namespace SyntheticEnterprise.Contracts.Configuration;

using SyntheticEnterprise.Contracts.Plugins;
using SyntheticEnterprise.Contracts.Scenarios;

public record ScenarioDefinition
{
    public string Name { get; init; } = "Default";
    public string Description { get; init; } = "Synthetic enterprise scenario";
    public ScenarioArchetypeKind? Archetype { get; init; }
    public List<ScenarioPersonaKind> Personas { get; init; } = new();
    public int CompanyCount { get; init; } = 1;
    public string IndustryProfile { get; init; } = "General";
    public string GeographyProfile { get; init; } = "Regional";
    public string DeviationProfile { get; init; } = ScenarioDeviationProfiles.Realistic;
    public SizeBand EmployeeSize { get; init; } = new();
    public IdentityProfile Identity { get; init; } = new();
    public ApplicationProfile Applications { get; init; } = new();
    public InfrastructureProfile Infrastructure { get; init; } = new();
    public RepositoryProfile Repositories { get; init; } = new();
    public CmdbProfile Cmdb { get; init; } = new();
    public ObservedDataProfile ObservedData { get; init; } = new();
    public TimelineProfile Timeline { get; init; } = new();
    public ScenarioPackProfile Packs { get; init; } = new();
    public ExternalPluginScenarioProfile ExternalPlugins { get; init; } = new();
    public List<ScenarioCompanyDefinition> Companies { get; init; } = new();
    public List<AnomalyProfile> Anomalies { get; init; } = new();
}

public static class ScenarioDeviationProfiles
{
    public const string Clean = "Clean";
    public const string Realistic = "Realistic";
    public const string Aggressive = "Aggressive";

    public static IReadOnlyList<string> All { get; } = new[]
    {
        Clean,
        Realistic,
        Aggressive
    };
}

public record SizeBand
{
    public int Minimum { get; init; } = 100;
    public int Maximum { get; init; } = 500;
}

public record ScenarioCompanyDefinition
{
    public string Name { get; init; } = "Contoso Dynamics";
    public string Industry { get; init; } = "Technology";
    public int EmployeeCount { get; init; } = 250;
    public int BusinessUnitCount { get; init; } = 3;
    public int DepartmentCountPerBusinessUnit { get; init; } = 3;
    public int TeamCountPerDepartment { get; init; } = 2;
    public int OfficeCount { get; init; } = 3;
    public string AddressMode { get; init; } = "Hybrid";
    public bool IncludeGeocodes { get; init; } = false;
    public int SharedMailboxCount { get; init; } = 5;
    public int ServiceAccountCount { get; init; } = 8;
    public bool IncludePrivilegedAccounts { get; init; } = true;
    public double WorkstationCoverageRatio { get; init; } = 0.92;
    public int ServerCount { get; init; } = 24;
    public int NetworkAssetCountPerOffice { get; init; } = 6;
    public int TelephonyAssetCountPerOffice { get; init; } = 20;
    public int DatabaseCount { get; init; } = 18;
    public int FileShareCount { get; init; } = 12;
    public int CollaborationSiteCount { get; init; } = 20;
    public int AcquiredCompanyCount { get; init; }
    public List<string> Countries { get; init; } = new();
}

public record IdentityProfile
{
    public bool IncludeHybridDirectory { get; init; } = true;
    public bool IncludeM365StyleGroups { get; init; } = true;
    public bool IncludeAdministrativeTiers { get; init; } = true;
    public bool IncludeEnvironmentDefaults { get; init; } = true;
    public bool IncludeExternalWorkforce { get; init; } = true;
    public bool IncludeB2BGuests { get; init; } = true;
    public double ContractorRatio { get; init; } = 0.06;
    public double ManagedServiceProviderRatio { get; init; } = 0.01;
    public double GuestUserRatio { get; init; } = 0.025;
    public double StaleAccountRate { get; init; } = 0.03;

    /// <summary>
    /// Upper bound on <see cref="AccountOwnershipConditionCount"/>. Each unit adds a fixed
    /// group of directory objects to every company, so the option is bounded rather than
    /// open-ended.
    /// </summary>
    public const int MaximumAccountOwnershipConditionCount = 25;

    /// <summary>
    /// Number of times each documented account ownership condition is emitted per company: a
    /// second account a person genuinely holds, an account whose name attributes were never
    /// corrected when its holder changed, a duplicate object for one holder, a disabled object
    /// retained after it was superseded, a hand-made object that was never linked to an employee
    /// record, an account no owner is recorded for, a shared mailbox several named people hold
    /// access to, and an account whose only ownership record is prose. Zero, the default, emits
    /// none. A company that cannot supply the people or the shared mailbox a condition needs
    /// emits that condition fewer times; people and mailboxes are never invented to reach the
    /// count.
    /// </summary>
    public int AccountOwnershipConditionCount { get; init; }

    /// <summary>
    /// Deep, convergent group nesting for scale and traversal testing. <see langword="null"/>, the
    /// default, adds nothing: a world generated without it is byte-identical to one generated before
    /// the option existed. Introduced in 0.15.0.
    /// </summary>
    public GroupNestingProfile? GroupNesting { get; init; }

    /// <summary>
    /// Maximum nesting of the directory organizational unit tree, counted in organizational units from the top. The baseline tree is
    /// four deep; a larger value adds one chain of nested units under the workstation tree until the longest path has this many units.
    /// Zero, the default, adds nothing: a world generated without it is byte-identical to one generated before the option existed.
    /// At most <see cref="MaximumOrganizationalUnitDepth"/>. Introduced in 0.16.0.
    /// </summary>
    public int OrganizationalUnitDepth { get; init; }

    public const int MaximumOrganizationalUnitDepth = 24;

    /// <summary>
    /// Number of forest trusts between the companies' primary directory domains (each company's primary domain stands for one forest),
    /// taken from the companies in order, pairs (1,2), (1,3), (2,3) and so on. At most one trust per pair; a world with fewer pairs gets
    /// fewer trusts, and none are invented. Zero, the default, adds none. Introduced in 0.16.0.
    /// </summary>
    public int InterForestTrustCount { get; init; }

    /// <summary>
    /// Foreign security principals: that many objects in resource forests, each standing for an account of another forest and each a member of one
    /// domain local group of the resource forest (the way a cross-forest membership is stored). Needs at least two companies and
    /// <see cref="InterForestTrustCount"/> above zero; a principal is created only across a trust that exists. Zero, the default, adds none.
    /// Also gives every account and group a SID. Introduced in 0.16.0.
    /// </summary>
    public int ForeignSecurityPrincipalCount { get; init; }

    /// <summary>
    /// sIDHistory on accounts and groups, for scale and token-size testing. <see langword="null"/>, the default, adds nothing. Also gives every
    /// account and group a SID. Introduced in 0.16.0.
    /// </summary>
    public SidHistoryProfile? SidHistory { get; init; }
}

/// <summary>
/// How many accounts and groups carry sIDHistory, and how many entries each carries. The entries are SIDs of a domain that no longer exists in
/// the world (they stand for objects migrated from a retired source domain), so nothing resolves them.
/// </summary>
public record SidHistoryProfile
{
    public const int MaximumEntriesPerObject = 5;

    /// <summary>Accounts that carry sIDHistory (user accounts, chosen by a stable hash).</summary>
    public int AccountCount { get; init; }

    /// <summary>Security groups that carry sIDHistory.</summary>
    public int GroupCount { get; init; }

    /// <summary>Most entries one object carries; each object carries between one and this many (default 2).</summary>
    public int MaxEntriesPerObject { get; init; } = 2;
}

/// <summary>
/// Adds a layered population of nested security groups on top of the baseline groups. The counts
/// (<see cref="TierCount"/>, <see cref="CycleCount"/>, <see cref="DiamondCount"/>, <see cref="ChainHops"/> and the
/// number of groups that <see cref="GroupsPerThousandPeople"/> asks for) are exact targets. The two mean values
/// (<see cref="ExtraParentsMean"/>, <see cref="AccountMembershipsMean"/>) are averages: each group or account draws
/// its own number from a stable hash of its generated id. The same seed therefore always gives the same world,
/// while another seed gives a different arrangement of the same size. All values default to zero, which is off.
/// </summary>
public record GroupNestingProfile
{
    public const int MaximumTierCount = 32;
    public const int MaximumChainHops = 64;

    /// <summary>Number of nesting tiers (0 = off). Tier 0 holds accounts; each group nests into tiers above it.</summary>
    public int TierCount { get; init; }

    /// <summary>Additional nested groups, per thousand people in the company.</summary>
    public double GroupsPerThousandPeople { get; init; }

    /// <summary>Mean number of parents beyond the first that each nested group joins (at most eight extra per group).</summary>
    public double ExtraParentsMean { get; init; }

    /// <summary>Mean direct memberships each user account holds in tier 0 groups.</summary>
    public double AccountMembershipsMean { get; init; }

    /// <summary>Disjoint three-group membership loops (a in b in c in a) added per company.</summary>
    public int CycleCount { get; init; }

    /// <summary>Convergent diamonds (one group in three groups that all sit in one group) added per company.</summary>
    public int DiamondCount { get; init; }

    /// <summary>
    /// Length of one planted chain of groups, each a member of the next, with a user account at the foot.
    /// The chain is exactly this many membership hops from the account to its top group.
    /// </summary>
    public int ChainHops { get; init; }
}

public record ApplicationProfile
{
    public bool IncludeApplications { get; init; } = true;
    public int BaseApplicationCount { get; init; } = 6;
    public bool IncludeLineOfBusinessApplications { get; init; } = true;
    public bool IncludeSaaSApplications { get; init; } = true;
}

public record InfrastructureProfile
{
    public bool IncludeServers { get; init; } = true;
    public bool IncludeWorkstations { get; init; } = true;
    public bool IncludeNetworkAssets { get; init; } = true;
    public bool IncludeTelephony { get; init; } = true;
    public bool IncludeRepresentativeManagementObservations { get; init; }
    /// <summary>
    /// Enables management-observation generation when greater than zero and limits the
    /// default representative sample per company. Explicit population coverage replaces
    /// this limit while retaining it as the enablement switch.
    /// </summary>
    public int RepresentativeManagementObservationCount { get; init; } = 15;
    /// <summary>
    /// Percentage of each endpoint cohort that receives a current management observation.
    /// Set to a value from 1 through 100 to opt into deterministic population coverage.
    /// Zero preserves the bounded representative-sample behavior.
    /// </summary>
    public int ManagementObservationPopulationCoveragePercentage { get; init; }
    /// <summary>
    /// Maximum historical management observations emitted per company in addition to
    /// <see cref="RepresentativeManagementObservationCount"/>. Zero disables history.
    /// </summary>
    public int RepresentativeManagementHistoryObservationCount { get; init; } = 1;
    public int HostedComputeObservationPercentage { get; init; } = 20;

    /// <summary>
    /// Upper bound on <see cref="EffectiveSecurityConfigurationEndpointCount"/>. The
    /// families emitted per endpoint are large, so the option is bounded rather than
    /// open-ended.
    /// </summary>
    public const int MaximumEffectiveSecurityConfigurationEndpointCount = 250;

    /// <summary>
    /// Number of Windows endpoints per company that report their effective local security
    /// configuration — privilege rights, advanced audit subcategories and object security
    /// descriptors in the vocabulary <c>secedit</c> and <c>auditpol</c> produce. Zero, the
    /// default, emits none. A company holding fewer Windows endpoints than requested
    /// reports on every endpoint it has; endpoints are never invented to reach the count.
    /// </summary>
    public int EffectiveSecurityConfigurationEndpointCount { get; init; }
}

public record RepositoryProfile
{
    public bool IncludeDatabases { get; init; } = true;
    public bool IncludeFileShares { get; init; } = true;
    public bool IncludeCollaborationSites { get; init; } = true;

    /// <summary>
    /// Mean number of additional explicit access control entries on each file share, beyond the baseline department and
    /// administrator entries (0, the default, adds none and leaves the world unchanged). Each entry is a repository access
    /// grant with its share and NTFS evidence. Introduced in 0.15.0.
    /// </summary>
    public double ExtraFileShareAceMean { get; init; }

    /// <summary>
    /// Fraction of file shares given one explicit read grant to a broad group, so that a few very large groups appear on many shares.
    /// A broad group is a security group with at least <see cref="BroadGroupShareGrantMinimumMembers"/> direct members; the group is picked
    /// from the broad groups by a stable hash of the share, so each broad group is used. Zero, the default, adds nothing. Introduced in 0.16.0.
    /// </summary>
    public double BroadGroupShareGrantFraction { get; init; }

    /// <summary>Direct members a security group needs to count as broad for <see cref="BroadGroupShareGrantFraction"/> (default 1000).</summary>
    public int BroadGroupShareGrantMinimumMembers { get; init; } = 1000;

    /// <summary>Fraction of the extra entries granted to a user account instead of a group (default 0.07).</summary>
    public double ExtraFileShareAceAccountShare { get; init; } = 0.07;

    /// <summary>Fraction of file shares given a heavy tail of extra entries, ten times the mean (default 0.03).</summary>
    public double ExtraFileShareAceHeavyShareFraction { get; init; } = 0.03;
}

public record CmdbProfile
{
    public bool IncludeConfigurationManagement { get; init; } = false;
    public bool IncludeBusinessServices { get; init; } = true;
    public bool IncludeCloudServices { get; init; } = true;
    public bool IncludeAutoDiscoveryRecords { get; init; } = true;
    public bool IncludeServiceCatalogRecords { get; init; } = true;
    public bool IncludeSpreadsheetImportRecords { get; init; } = true;
    public string? DeviationProfile { get; init; }
}

public record ObservedDataProfile
{
    public bool IncludeObservedViews { get; init; } = true;
    public double CoverageRatio { get; init; } = 0.7;

    /// <summary>
    /// Opt-in incomplete collection: keeps only a fraction of the relationship rows a complete collection would hold, the way a real
    /// estate's collected graph is sparser than the estate. <see langword="null"/>, the default, keeps everything. Introduced in 0.15.0.
    /// </summary>
    public CollectionCoverageProfile? CollectionCoverage { get; init; }
}

/// <summary>
/// Fractions of relationship rows kept (1 keeps all, 0 drops all). A row is kept or dropped by a stable hash of its id, so the same
/// scenario and seed always keep the same rows. Group-in-group memberships are never dropped, and memberships of a group with at least
/// <see cref="ProtectGroupsWithAtLeastMembers"/> members are never dropped, so nesting and very large groups survive sparsification.
/// </summary>
public record CollectionCoverageProfile
{
    public double SoftwareInstallationKeep { get; init; } = 1.0;
    public double GroupMembershipKeep { get; init; } = 1.0;
    public double EndpointAdministrativeAssignmentKeep { get; init; } = 1.0;
    public double EndpointLocalGroupMemberKeep { get; init; } = 1.0;
    public int ProtectGroupsWithAtLeastMembers { get; init; } = 1000;
}

public record TimelineProfile
{
    public bool Enabled { get; init; }
    public string StartAtUtc { get; init; } = "2026-01-01T00:00:00Z";
    public int DurationDays { get; init; } = 30;
    public List<int> SnapshotDays { get; init; } = new() { 0, 15, 30 };
    public string DefaultSnapshotMode { get; init; } = "AsOfDate";
}

public record AnomalyProfile
{
    public string Name { get; init; } = "None";
    public string Category { get; init; } = "General";
    public double Intensity { get; init; } = 1.0;
    public double Weight { get; init; } = 1.0;
}
