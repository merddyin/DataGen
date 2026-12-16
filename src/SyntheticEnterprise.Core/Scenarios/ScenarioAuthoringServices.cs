namespace SyntheticEnterprise.Core.Scenarios;

using SyntheticEnterprise.Contracts.Abstractions;
using System.Text.Json;
using SyntheticEnterprise.Contracts.Configuration;
using SyntheticEnterprise.Contracts.Plugins;
using SyntheticEnterprise.Contracts.Scenarios;
using SyntheticEnterprise.Core.Abstractions;
using SyntheticEnterprise.Core.Catalogs;
using SyntheticEnterprise.Core.Generation.Organization;
using SyntheticEnterprise.Core.Plugins;

public interface IScenarioTemplateRegistry
{
    IReadOnlyCollection<ScenarioTemplateDescriptor> GetTemplates();
    ScenarioEnvelope CreateTemplate(ScenarioTemplateKind kind);
}

public interface IScenarioArchetypeRegistry
{
    IReadOnlyCollection<ScenarioArchetypeDescriptor> GetArchetypes();
    ScenarioEnvelope CreateArchetype(ScenarioArchetypeKind kind);
}

public interface IScenarioPersonaRegistry
{
    IReadOnlyCollection<ScenarioPersonaDescriptor> GetPersonas();
    ScenarioEnvelope CreatePersonaPreset(ScenarioPersonaKind kind);
}

public interface IScenarioOverlayService
{
    ScenarioMergeResult ApplyOverlays(object baseScenario, IReadOnlyCollection<ScenarioOverlayKind> overlays);
}

public interface IScenarioPersonaPresetService
{
    ScenarioMergeResult ApplyPersonas(object baseScenario, IReadOnlyCollection<ScenarioPersonaKind> personas);
}

public interface IScenarioDefaultsResolver
{
    ScenarioDefinition Resolve(object authoredScenario);
}

public interface IScenarioValidator
{
    ScenarioValidationResult Validate(object scenario);
}

public interface IScenarioPluginContributionResolver
{
    ScenarioPluginContributionResolution Resolve(ScenarioDefinition scenario);
}

public interface IScenarioPluginProfileHydrator
{
    ScenarioPluginHydrationResult Hydrate(ScenarioDefinition scenario);
}

public sealed class ScenarioPluginContributionResolution
{
    public List<GenerationPluginCapabilityContribution> Contributions { get; init; } = new();
    public List<ScenarioPluginAuthoringHint> AuthoringHints { get; init; } = new();
    public List<ScenarioValidationMessage> Messages { get; init; } = new();
}

public sealed class ScenarioPluginHydrationResult
{
    public required ScenarioDefinition Scenario { get; init; }
    public List<ScenarioValidationMessage> Messages { get; init; } = new();
}

public sealed class ScenarioTemplateRegistry : IScenarioTemplateRegistry, IScenarioArchetypeRegistry, IScenarioPersonaRegistry
{
    public IReadOnlyCollection<ScenarioTemplateDescriptor> GetTemplates() => new[]
    {
        new ScenarioTemplateDescriptor
        {
            Kind = ScenarioTemplateKind.RegionalManufacturer,
            Name = "Regional Manufacturer",
            Description = "A balanced regional operating company with hybrid identity, on-prem infrastructure, and shared repositories.",
            RecommendedOverlays = new List<ScenarioOverlayKind> { ScenarioOverlayKind.LegacyInfrastructure, ScenarioOverlayKind.Modernization },
            RecommendedPacks = BuildRecommendedPacks(ScenarioArchetypeKind.RegionalManufacturer)
        },
        new ScenarioTemplateDescriptor
        {
            Kind = ScenarioTemplateKind.GlobalSaaS,
            Name = "Global SaaS",
            Description = "A collaboration-heavy, identity-forward software company with global offices and cloud bias.",
            RecommendedOverlays = new List<ScenarioOverlayKind> { ScenarioOverlayKind.FastGrowth, ScenarioOverlayKind.RemoteWorkforce, ScenarioOverlayKind.MultiRegionExpansion },
            RecommendedPacks = BuildRecommendedPacks(ScenarioArchetypeKind.GlobalSaaS)
        },
        new ScenarioTemplateDescriptor
        {
            Kind = ScenarioTemplateKind.HealthcareNetwork,
            Name = "Healthcare Network",
            Description = "A regulated enterprise with distributed sites, mixed device populations, and sensitive repositories.",
            RecommendedOverlays = new List<ScenarioOverlayKind> { ScenarioOverlayKind.ComplianceHeavy, ScenarioOverlayKind.LegacyInfrastructure },
            RecommendedPacks = BuildRecommendedPacks(ScenarioArchetypeKind.HealthcareNetwork)
        }
    };

    public IReadOnlyCollection<ScenarioArchetypeDescriptor> GetArchetypes() => new[]
    {
        new ScenarioArchetypeDescriptor
        {
            Kind = ScenarioArchetypeKind.RegionalManufacturer,
            Name = "Regional Manufacturer",
            Description = "A balanced regional operating company with hybrid identity, on-prem infrastructure, and shared repositories.",
            IndustryProfile = "Manufacturing",
            GeographyProfile = "Regional-US",
            RecommendedOverlays = new List<ScenarioOverlayKind> { ScenarioOverlayKind.LegacyInfrastructure, ScenarioOverlayKind.Modernization },
            RecommendedPacks = BuildRecommendedPacks(ScenarioArchetypeKind.RegionalManufacturer)
        },
        new ScenarioArchetypeDescriptor
        {
            Kind = ScenarioArchetypeKind.GlobalSaaS,
            Name = "Global SaaS",
            Description = "A collaboration-heavy, identity-forward software company with global offices and cloud bias.",
            IndustryProfile = "Software",
            GeographyProfile = "Global",
            RecommendedOverlays = new List<ScenarioOverlayKind> { ScenarioOverlayKind.FastGrowth, ScenarioOverlayKind.RemoteWorkforce, ScenarioOverlayKind.MultiRegionExpansion },
            RecommendedPacks = BuildRecommendedPacks(ScenarioArchetypeKind.GlobalSaaS)
        },
        new ScenarioArchetypeDescriptor
        {
            Kind = ScenarioArchetypeKind.HealthcareNetwork,
            Name = "Healthcare Network",
            Description = "A regulated enterprise with distributed sites, mixed device populations, and sensitive repositories.",
            IndustryProfile = "Healthcare",
            GeographyProfile = "Regional-US",
            RecommendedOverlays = new List<ScenarioOverlayKind> { ScenarioOverlayKind.ComplianceHeavy, ScenarioOverlayKind.LegacyInfrastructure },
            RecommendedPacks = BuildRecommendedPacks(ScenarioArchetypeKind.HealthcareNetwork)
        },
        new ScenarioArchetypeDescriptor
        {
            Kind = ScenarioArchetypeKind.PublicSectorAgency,
            Name = "Public Sector Agency",
            Description = "A policy-heavy public service organization with regulated workflows, broad device coverage, and audit-sensitive operations.",
            IndustryProfile = "Public Sector",
            GeographyProfile = "Regional-US",
            RecommendedOverlays = new List<ScenarioOverlayKind> { ScenarioOverlayKind.ComplianceHeavy, ScenarioOverlayKind.UnderGoverned },
            RecommendedPacks = BuildRecommendedPacks(ScenarioArchetypeKind.PublicSectorAgency)
        },
        new ScenarioArchetypeDescriptor
        {
            Kind = ScenarioArchetypeKind.RetailDistribution,
            Name = "Retail and Distribution",
            Description = "A distributed retail and distribution operator with branch locations, frontline devices, and supply-chain application dependencies.",
            IndustryProfile = "Retail",
            GeographyProfile = "North-America",
            RecommendedOverlays = new List<ScenarioOverlayKind> { ScenarioOverlayKind.FastGrowth, ScenarioOverlayKind.PostMerger },
            RecommendedPacks = BuildRecommendedPacks(ScenarioArchetypeKind.RetailDistribution)
        }
    };

    public IReadOnlyCollection<ScenarioPersonaDescriptor> GetPersonas() => new[]
    {
        new ScenarioPersonaDescriptor
        {
            Kind = ScenarioPersonaKind.SecurityLab,
            Name = "Security Lab",
            Description = "A security-focused operating view with modern controls, detections, and purposeful enterprise drift.",
            DefaultArchetype = ScenarioArchetypeKind.GlobalSaaS,
            RecommendedOverlays = new List<ScenarioOverlayKind> { ScenarioOverlayKind.UnderGoverned, ScenarioOverlayKind.Modernization },
            RecommendedPacks = new List<ScenarioPackSelection>
            {
                CreatePack("FirstParty.SecOps", ("AlertCount", "16")),
                CreatePack("FirstParty.ITSM", ("TicketCount", "10"))
            }
        },
        new ScenarioPersonaDescriptor
        {
            Kind = ScenarioPersonaKind.ItOperations,
            Name = "IT Operations",
            Description = "An operations-centric view with service management, infrastructure coverage, and day-two support workflows.",
            DefaultArchetype = ScenarioArchetypeKind.RegionalManufacturer,
            RecommendedOverlays = new List<ScenarioOverlayKind> { ScenarioOverlayKind.LegacyInfrastructure, ScenarioOverlayKind.Modernization },
            RecommendedPacks = new List<ScenarioPackSelection>
            {
                CreatePack("FirstParty.ITSM", ("TicketCount", "18")),
                CreatePack("FirstParty.BusinessOps", ("RequestCount", "8"))
            }
        },
        new ScenarioPersonaDescriptor
        {
            Kind = ScenarioPersonaKind.ComplianceAudit,
            Name = "Compliance and Audit",
            Description = "A regulated audit-ready environment with richer CMDB coverage, observed views, and business-process traceability.",
            DefaultArchetype = ScenarioArchetypeKind.PublicSectorAgency,
            RecommendedOverlays = new List<ScenarioOverlayKind> { ScenarioOverlayKind.ComplianceHeavy },
            RecommendedPacks = new List<ScenarioPackSelection>
            {
                CreatePack("FirstParty.ITSM", ("TicketCount", "12")),
                CreatePack("FirstParty.BusinessOps", ("RequestCount", "10"))
            }
        },
        new ScenarioPersonaDescriptor
        {
            Kind = ScenarioPersonaKind.EngineeringCollaboration,
            Name = "Engineering Collaboration",
            Description = "A collaboration-heavy engineering environment with active SaaS usage, shared repositories, and rapid team growth.",
            DefaultArchetype = ScenarioArchetypeKind.GlobalSaaS,
            RecommendedOverlays = new List<ScenarioOverlayKind> { ScenarioOverlayKind.FastGrowth, ScenarioOverlayKind.Modernization },
            RecommendedPacks = new List<ScenarioPackSelection>
            {
                CreatePack("FirstParty.ITSM", ("TicketCount", "14")),
                CreatePack("FirstParty.SecOps", ("AlertCount", "8"))
            }
        }
    };

    public ScenarioEnvelope CreateTemplate(ScenarioTemplateKind kind)
    {
        var archetype = kind switch
        {
            ScenarioTemplateKind.GlobalSaaS => CreateArchetype(ScenarioArchetypeKind.GlobalSaaS),
            ScenarioTemplateKind.HealthcareNetwork => CreateArchetype(ScenarioArchetypeKind.HealthcareNetwork),
            _ => CreateArchetype(ScenarioArchetypeKind.RegionalManufacturer)
        };

        return new ScenarioEnvelope
        {
            Name = archetype.Name,
            Description = archetype.Description,
            Archetype = archetype.Archetype,
            Template = kind,
            Overlays = archetype.Overlays.ToList(),
            CompanyCount = archetype.CompanyCount,
            IndustryProfile = archetype.IndustryProfile,
            GeographyProfile = archetype.GeographyProfile,
            DeviationProfile = archetype.DeviationProfile,
            EmployeeSize = archetype.EmployeeSize,
            Identity = archetype.Identity,
            Applications = archetype.Applications,
            Infrastructure = archetype.Infrastructure,
            Repositories = archetype.Repositories,
            Cmdb = archetype.Cmdb,
            ObservedData = archetype.ObservedData,
            Timeline = archetype.Timeline,
            Packs = archetype.Packs,
            ExternalPlugins = archetype.ExternalPlugins,
            Anomalies = archetype.Anomalies.ToList(),
            Companies = archetype.Companies.ToList(),
            OfficeCount = archetype.OfficeCount
        };
    }

    public ScenarioEnvelope CreateArchetype(ScenarioArchetypeKind kind) => kind switch
    {
        ScenarioArchetypeKind.GlobalSaaS => new ScenarioEnvelope
        {
            Name = "Global SaaS",
            Description = "A multi-region SaaS operator.",
            Archetype = kind,
            DeviationProfile = ScenarioDeviationProfiles.Realistic,
            CompanyCount = 2,
            IndustryProfile = "Software",
            GeographyProfile = "Global",
            EmployeeSize = new SizeBand { Minimum = 800, Maximum = 1800 },
            OfficeCount = 6,
            Identity = new IdentityProfile { IncludeHybridDirectory = true, IncludeM365StyleGroups = true, StaleAccountRate = 0.02 },
            Applications = new ApplicationProfile { IncludeApplications = true, BaseApplicationCount = 8, IncludeLineOfBusinessApplications = true, IncludeSaaSApplications = true },
            Infrastructure = new InfrastructureProfile { IncludeServers = true, IncludeWorkstations = true, IncludeNetworkAssets = true, IncludeTelephony = false },
            Repositories = new RepositoryProfile { IncludeDatabases = true, IncludeFileShares = true, IncludeCollaborationSites = true },
            Cmdb = new CmdbProfile(),
            ObservedData = new ObservedDataProfile(),
            Timeline = new TimelineProfile(),
            Packs = new ScenarioPackProfile(),
            ExternalPlugins = new ExternalPluginScenarioProfile()
        },
        ScenarioArchetypeKind.HealthcareNetwork => new ScenarioEnvelope
        {
            Name = "Healthcare Network",
            Description = "A distributed healthcare organization.",
            Archetype = kind,
            DeviationProfile = ScenarioDeviationProfiles.Realistic,
            CompanyCount = 1,
            IndustryProfile = "Healthcare",
            GeographyProfile = "Regional-US",
            EmployeeSize = new SizeBand { Minimum = 2200, Maximum = 4200 },
            OfficeCount = 8,
            Identity = new IdentityProfile { IncludeHybridDirectory = true, IncludeM365StyleGroups = true, StaleAccountRate = 0.05 },
            Applications = new ApplicationProfile { IncludeApplications = true, BaseApplicationCount = 7, IncludeLineOfBusinessApplications = true, IncludeSaaSApplications = true },
            Infrastructure = new InfrastructureProfile { IncludeServers = true, IncludeWorkstations = true, IncludeNetworkAssets = true, IncludeTelephony = true },
            Repositories = new RepositoryProfile { IncludeDatabases = true, IncludeFileShares = true, IncludeCollaborationSites = true },
            Cmdb = new CmdbProfile(),
            ObservedData = new ObservedDataProfile(),
            Timeline = new TimelineProfile(),
            Packs = new ScenarioPackProfile(),
            ExternalPlugins = new ExternalPluginScenarioProfile()
        },
        ScenarioArchetypeKind.PublicSectorAgency => new ScenarioEnvelope
        {
            Name = "Public Sector Agency",
            Description = "A policy-heavy public sector organization.",
            Archetype = kind,
            DeviationProfile = ScenarioDeviationProfiles.Realistic,
            CompanyCount = 1,
            IndustryProfile = "Public Sector",
            GeographyProfile = "Regional-US",
            EmployeeSize = new SizeBand { Minimum = 1400, Maximum = 2600 },
            OfficeCount = 5,
            Identity = new IdentityProfile { IncludeHybridDirectory = true, IncludeM365StyleGroups = true, StaleAccountRate = 0.03, IncludeB2BGuests = false },
            Applications = new ApplicationProfile { IncludeApplications = true, BaseApplicationCount = 7, IncludeLineOfBusinessApplications = true, IncludeSaaSApplications = true },
            Infrastructure = new InfrastructureProfile { IncludeServers = true, IncludeWorkstations = true, IncludeNetworkAssets = true, IncludeTelephony = true },
            Repositories = new RepositoryProfile { IncludeDatabases = true, IncludeFileShares = true, IncludeCollaborationSites = true },
            Cmdb = new CmdbProfile { IncludeConfigurationManagement = true, IncludeBusinessServices = true, IncludeCloudServices = true },
            ObservedData = new ObservedDataProfile(),
            Timeline = new TimelineProfile(),
            Packs = new ScenarioPackProfile(),
            ExternalPlugins = new ExternalPluginScenarioProfile()
        },
        ScenarioArchetypeKind.RetailDistribution => new ScenarioEnvelope
        {
            Name = "Retail and Distribution",
            Description = "A distributed retail and distribution operator.",
            Archetype = kind,
            DeviationProfile = ScenarioDeviationProfiles.Realistic,
            CompanyCount = 1,
            IndustryProfile = "Retail",
            GeographyProfile = "North-America",
            EmployeeSize = new SizeBand { Minimum = 2200, Maximum = 5200 },
            OfficeCount = 10,
            Identity = new IdentityProfile { IncludeHybridDirectory = true, IncludeM365StyleGroups = true, IncludeExternalWorkforce = true, StaleAccountRate = 0.04 },
            Applications = new ApplicationProfile { IncludeApplications = true, BaseApplicationCount = 9, IncludeLineOfBusinessApplications = true, IncludeSaaSApplications = true },
            Infrastructure = new InfrastructureProfile { IncludeServers = true, IncludeWorkstations = true, IncludeNetworkAssets = true, IncludeTelephony = true },
            Repositories = new RepositoryProfile { IncludeDatabases = true, IncludeFileShares = true, IncludeCollaborationSites = true },
            Cmdb = new CmdbProfile(),
            ObservedData = new ObservedDataProfile(),
            Timeline = new TimelineProfile(),
            Packs = new ScenarioPackProfile(),
            ExternalPlugins = new ExternalPluginScenarioProfile()
        },
        _ => new ScenarioEnvelope
        {
            Name = "Regional Manufacturer",
            Description = "A regionally focused manufacturer with conventional enterprise layers.",
            Archetype = kind,
            DeviationProfile = ScenarioDeviationProfiles.Realistic,
            CompanyCount = 1,
            IndustryProfile = "Manufacturing",
            GeographyProfile = "Regional-US",
            EmployeeSize = new SizeBand { Minimum = 1800, Maximum = 2600 },
            OfficeCount = 4,
            Identity = new IdentityProfile { IncludeHybridDirectory = true, IncludeM365StyleGroups = true, StaleAccountRate = 0.04 },
            Applications = new ApplicationProfile { IncludeApplications = true, BaseApplicationCount = 6, IncludeLineOfBusinessApplications = true, IncludeSaaSApplications = true },
            Infrastructure = new InfrastructureProfile { IncludeServers = true, IncludeWorkstations = true, IncludeNetworkAssets = true, IncludeTelephony = true },
            Repositories = new RepositoryProfile { IncludeDatabases = true, IncludeFileShares = true, IncludeCollaborationSites = true },
            Cmdb = new CmdbProfile(),
            ObservedData = new ObservedDataProfile(),
            Timeline = new TimelineProfile(),
            Packs = new ScenarioPackProfile(),
            ExternalPlugins = new ExternalPluginScenarioProfile()
        }
    };

    public ScenarioEnvelope CreatePersonaPreset(ScenarioPersonaKind kind)
    {
        var descriptor = GetPersonas().First(persona => persona.Kind == kind);
        var archetype = CreateArchetype(descriptor.DefaultArchetype);

        return new ScenarioEnvelope
        {
            Name = descriptor.Name,
            Description = descriptor.Description,
            Archetype = descriptor.DefaultArchetype,
            Personas = new List<ScenarioPersonaKind> { kind },
            Overlays = descriptor.RecommendedOverlays.ToList(),
            CompanyCount = archetype.CompanyCount,
            IndustryProfile = archetype.IndustryProfile,
            GeographyProfile = archetype.GeographyProfile,
            DeviationProfile = archetype.DeviationProfile,
            EmployeeSize = archetype.EmployeeSize,
            Identity = archetype.Identity,
            Applications = archetype.Applications,
            Infrastructure = archetype.Infrastructure,
            Repositories = archetype.Repositories,
            Cmdb = archetype.Cmdb,
            ObservedData = archetype.ObservedData,
            Timeline = archetype.Timeline,
            Packs = new ScenarioPackProfile
            {
                DiscoveryMode = archetype.Packs?.DiscoveryMode ?? "Bundled",
                IncludeBundledPacks = archetype.Packs?.IncludeBundledPacks ?? true,
                PackRootPaths = archetype.Packs?.PackRootPaths.ToList() ?? new List<string>(),
                EnabledPacks = descriptor.RecommendedPacks
                    .Select(ClonePack)
                    .ToList()
            },
            ExternalPlugins = archetype.ExternalPlugins,
            Anomalies = archetype.Anomalies.ToList(),
            Companies = archetype.Companies.ToList(),
            OfficeCount = archetype.OfficeCount
        };
    }

    private static List<ScenarioPackSelection> BuildRecommendedPacks(ScenarioArchetypeKind kind) => kind switch
    {
        ScenarioArchetypeKind.GlobalSaaS => new()
        {
            CreatePack("FirstParty.ITSM", ("TicketCount", "18")),
            CreatePack("FirstParty.SecOps", ("AlertCount", "12"))
        },
        ScenarioArchetypeKind.HealthcareNetwork => new()
        {
            CreatePack("FirstParty.ITSM", ("TicketCount", "20")),
            CreatePack("FirstParty.SecOps", ("AlertCount", "14"))
        },
        ScenarioArchetypeKind.PublicSectorAgency => new()
        {
            CreatePack("FirstParty.ITSM", ("TicketCount", "14")),
            CreatePack("FirstParty.BusinessOps", ("RequestCount", "8"))
        },
        ScenarioArchetypeKind.RetailDistribution => new()
        {
            CreatePack("FirstParty.ITSM", ("TicketCount", "16")),
            CreatePack("FirstParty.BusinessOps", ("RequestCount", "12"))
        },
        _ => new()
        {
            CreatePack("FirstParty.ITSM", ("TicketCount", "12")),
            CreatePack("FirstParty.BusinessOps", ("RequestCount", "6"))
        }
    };

    private static ScenarioPackSelection CreatePack(string packId, params (string Key, string Value)[] settings)
    {
        var selection = new ScenarioPackSelection
        {
            PackId = packId
        };

        foreach (var (key, value) in settings)
        {
            selection.Settings[key] = value;
        }

        return selection;
    }

    private static ScenarioPackSelection ClonePack(ScenarioPackSelection selection)
        => new()
        {
            PackId = selection.PackId,
            Enabled = selection.Enabled,
            Settings = new Dictionary<string, string?>(selection.Settings, StringComparer.OrdinalIgnoreCase)
        };
}

public sealed class ScenarioOverlayService : IScenarioOverlayService
{
    public ScenarioMergeResult ApplyOverlays(object baseScenario, IReadOnlyCollection<ScenarioOverlayKind> overlays)
    {
        var envelope = ScenarioSerializationHelper.ToEnvelope(baseScenario);
        var applied = new List<string>();
        var current = envelope;

        foreach (var overlay in overlays)
        {
            current = NormalizeOverlay(overlay) switch
            {
                ScenarioOverlayKind.FastGrowth => current.WithOverlay(
                    geographyProfile: "Global",
                    officeCount: Math.Max(current.OfficeCount ?? 3, 8),
                    companyCount: Math.Max(current.CompanyCount ?? 1, 2),
                    employeeSize: IncreaseEmployeeSize(current.EmployeeSize, 1.6),
                    anomalies: InflateAnomalies(current.Anomalies, 1.2)),
                ScenarioOverlayKind.PostMerger => current.WithOverlay(
                    companyCount: Math.Max(current.CompanyCount ?? 1, 2),
                    geographyProfile: "North-America",
                    identity: (current.Identity ?? new IdentityProfile()) with
                    {
                        IncludeExternalWorkforce = true,
                        IncludeB2BGuests = true,
                        StaleAccountRate = Math.Max((current.Identity ?? new IdentityProfile()).StaleAccountRate, 0.06)
                    },
                    anomalies: AddAnomalies(current.Anomalies,
                    [
                        new AnomalyProfile { Name = "DuplicateIdentities", Category = "Identity", Intensity = 1.5, Weight = 1.5 },
                        new AnomalyProfile { Name = "UnownedApplications", Category = "Application", Intensity = 1.2, Weight = 1.2 }
                    ])),
                ScenarioOverlayKind.ComplianceHeavy => current.WithOverlay(
                    cmdb: (current.Cmdb ?? new CmdbProfile()) with
                    {
                        IncludeConfigurationManagement = true,
                        IncludeBusinessServices = true
                    },
                    observedData: (current.ObservedData ?? new ObservedDataProfile()) with
                    {
                        IncludeObservedViews = true,
                        CoverageRatio = Math.Max((current.ObservedData ?? new ObservedDataProfile()).CoverageRatio, 0.9)
                    },
                    deviationProfile: ScenarioDeviationProfiles.Clean,
                    anomalies: DeflateAnomalies(current.Anomalies, 0.7)),
                ScenarioOverlayKind.UnderGoverned => current.WithOverlay(
                    identity: (current.Identity ?? new IdentityProfile()) with
                    {
                        IncludeAdministrativeTiers = false,
                        StaleAccountRate = Math.Max((current.Identity ?? new IdentityProfile()).StaleAccountRate, 0.08)
                    },
                    observedData: (current.ObservedData ?? new ObservedDataProfile()) with
                    {
                        IncludeObservedViews = true,
                        CoverageRatio = Math.Min((current.ObservedData ?? new ObservedDataProfile()).CoverageRatio, 0.55)
                    },
                    anomalies: InflateAnomalies(AddAnomalies(current.Anomalies,
                    [
                        new AnomalyProfile { Name = "OrphanedAdmins", Category = "Identity", Intensity = 1.4, Weight = 1.4 },
                        new AnomalyProfile { Name = "PolicyExceptions", Category = "Infrastructure", Intensity = 1.3, Weight = 1.3 }
                    ]), 1.6)),
                ScenarioOverlayKind.Modernization => current.WithOverlay(
                    identity: (current.Identity ?? new IdentityProfile()) with
                    {
                        IncludeHybridDirectory = true,
                        IncludeM365StyleGroups = true,
                        IncludeB2BGuests = true
                    },
                    infrastructure: (current.Infrastructure ?? new InfrastructureProfile()) with
                    {
                        IncludeTelephony = false,
                        IncludeServers = true,
                        IncludeNetworkAssets = true
                    },
                    repositories: (current.Repositories ?? new RepositoryProfile()) with
                    {
                        IncludeCollaborationSites = true,
                        IncludeDatabases = true,
                        IncludeFileShares = true
                    },
                    cmdb: (current.Cmdb ?? new CmdbProfile()) with
                    {
                        IncludeConfigurationManagement = true,
                        IncludeCloudServices = true
                    }),
                ScenarioOverlayKind.IdentityHeavy => current.WithOverlay(identity: current.Identity ?? new IdentityProfile { StaleAccountRate = 0.05 }),
                ScenarioOverlayKind.RemoteWorkforce => current.WithOverlay(infrastructure: (current.Infrastructure ?? new InfrastructureProfile()) with { IncludeTelephony = false }),
                ScenarioOverlayKind.LegacyInfrastructure => current.WithOverlay(infrastructure: (current.Infrastructure ?? new InfrastructureProfile()) with { IncludeTelephony = true, IncludeServers = true }),
                ScenarioOverlayKind.HighAnomalyDensity => current.WithOverlay(anomalies: InflateAnomalies(current.Anomalies, 1.5)),
                ScenarioOverlayKind.MultiRegionExpansion => current.WithOverlay(geographyProfile: "Global", officeCount: Math.Max(current.OfficeCount ?? 3, 8)),
                _ => current
            };

            applied.Add($"Overlay:{overlay}");
        }

        return new ScenarioMergeResult
        {
            Scenario = current,
            AppliedSources = applied
        };
    }

    private static List<AnomalyProfile> InflateAnomalies(IReadOnlyCollection<AnomalyProfile> anomalies, double factor)
    {
        if (anomalies.Count == 0)
        {
            return new List<AnomalyProfile>
            {
                new() { Name = "DefaultMessyHybrid", Category = "Identity", Intensity = factor, Weight = factor }
            };
        }

        return anomalies
            .Select(a => a with { Intensity = a.Intensity * factor, Weight = a.Weight * factor })
            .ToList();
    }

    private static List<AnomalyProfile> DeflateAnomalies(IReadOnlyCollection<AnomalyProfile> anomalies, double factor)
    {
        return anomalies
            .Select(a => a with
            {
                Intensity = Math.Max(0.1, a.Intensity * factor),
                Weight = Math.Max(0.1, a.Weight * factor)
            })
            .ToList();
    }

    private static List<AnomalyProfile> AddAnomalies(IReadOnlyCollection<AnomalyProfile> anomalies, IReadOnlyCollection<AnomalyProfile> additions)
    {
        var results = anomalies.ToList();
        foreach (var addition in additions)
        {
            if (results.Any(existing => existing.Name.Equals(addition.Name, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            results.Add(addition);
        }

        return results;
    }

    private static SizeBand IncreaseEmployeeSize(SizeBand? existing, double factor)
    {
        var size = existing ?? new SizeBand();
        var minimum = Math.Max(1, (int)Math.Round(size.Minimum * factor));
        var maximum = Math.Max(minimum, (int)Math.Round(size.Maximum * factor));
        return new SizeBand
        {
            Minimum = minimum,
            Maximum = maximum
        };
    }

    private static ScenarioOverlayKind NormalizeOverlay(ScenarioOverlayKind overlay)
        => overlay switch
        {
            ScenarioOverlayKind.IdentityHeavy => ScenarioOverlayKind.ComplianceHeavy,
            ScenarioOverlayKind.HighAnomalyDensity => ScenarioOverlayKind.UnderGoverned,
            _ => overlay
        };
}

public sealed class ScenarioPersonaPresetService : IScenarioPersonaPresetService
{
    private readonly IScenarioPersonaRegistry _personaRegistry;

    public ScenarioPersonaPresetService(IScenarioPersonaRegistry personaRegistry)
    {
        _personaRegistry = personaRegistry;
    }

    public ScenarioMergeResult ApplyPersonas(object baseScenario, IReadOnlyCollection<ScenarioPersonaKind> personas)
    {
        var current = ScenarioSerializationHelper.ToEnvelope(baseScenario);
        var applied = new List<string>();

        foreach (var persona in personas)
        {
            var preset = _personaRegistry.CreatePersonaPreset(persona);
            current = MergePersona(current, preset, persona);
            applied.Add($"Persona:{persona}");
        }

        return new ScenarioMergeResult
        {
            Scenario = current,
            AppliedSources = applied
        };
    }

    private static ScenarioEnvelope MergePersona(ScenarioEnvelope current, ScenarioEnvelope preset, ScenarioPersonaKind persona)
    {
        var personas = current.Personas.ToHashSet();
        personas.Add(persona);

        var overlays = current.Overlays.Count > 0
            ? current.Overlays.Union(preset.Overlays).Distinct().ToList()
            : preset.Overlays.ToList();
        var existingPacks = (current.Packs?.EnabledPacks ?? new List<ScenarioPackSelection>())
            .ToDictionary(pack => pack.PackId, ClonePack, StringComparer.OrdinalIgnoreCase);
        foreach (var pack in preset.Packs?.EnabledPacks ?? Enumerable.Empty<ScenarioPackSelection>())
        {
            existingPacks[pack.PackId] = ClonePack(pack);
        }

        return new ScenarioEnvelope
        {
            Name = current.Name != "Default" ? current.Name : preset.Name,
            Description = current.Description != "Synthetic enterprise scenario" ? current.Description : preset.Description,
            Archetype = current.Archetype ?? preset.Archetype,
            Template = current.Template,
            Personas = personas.OrderBy(value => value).ToList(),
            Overlays = overlays,
            CompanyCount = current.CompanyCount ?? preset.CompanyCount,
            IndustryProfile = current.IndustryProfile ?? preset.IndustryProfile,
            GeographyProfile = current.GeographyProfile ?? preset.GeographyProfile,
            DeviationProfile = current.DeviationProfile ?? preset.DeviationProfile,
            EmployeeSize = current.EmployeeSize ?? preset.EmployeeSize,
            Identity = current.Identity ?? preset.Identity,
            Applications = current.Applications ?? preset.Applications,
            Infrastructure = current.Infrastructure ?? preset.Infrastructure,
            Repositories = current.Repositories ?? preset.Repositories,
            Cmdb = current.Cmdb ?? preset.Cmdb,
            ObservedData = current.ObservedData ?? preset.ObservedData,
            Timeline = current.Timeline ?? preset.Timeline,
            Packs = new ScenarioPackProfile
            {
                DiscoveryMode = current.Packs?.DiscoveryMode ?? preset.Packs?.DiscoveryMode ?? "Bundled",
                IncludeBundledPacks = current.Packs?.IncludeBundledPacks ?? preset.Packs?.IncludeBundledPacks ?? true,
                PackRootPaths = current.Packs?.PackRootPaths.ToList() ?? preset.Packs?.PackRootPaths.ToList() ?? new List<string>(),
                EnabledPacks = existingPacks.Values.OrderBy(pack => pack.PackId, StringComparer.OrdinalIgnoreCase).ToList()
            },
            ExternalPlugins = current.ExternalPlugins ?? preset.ExternalPlugins,
            Anomalies = current.Anomalies.Count > 0 ? current.Anomalies.ToList() : preset.Anomalies.ToList(),
            Companies = current.Companies.Count > 0 ? current.Companies.ToList() : preset.Companies.ToList(),
            OfficeCount = current.OfficeCount ?? preset.OfficeCount
        };
    }

    private static ScenarioPackSelection ClonePack(ScenarioPackSelection selection)
        => new()
        {
            PackId = selection.PackId,
            Enabled = selection.Enabled,
            Settings = new Dictionary<string, string?>(selection.Settings, StringComparer.OrdinalIgnoreCase)
        };
}

public sealed class ScenarioDefaultsResolver : IScenarioDefaultsResolver
{
    private readonly IScenarioTemplateRegistry _templateRegistry;
    private readonly IScenarioArchetypeRegistry _archetypeRegistry;
    private readonly IScenarioPersonaPresetService _personaPresetService;
    private readonly IScenarioOverlayService _overlayService;

    public ScenarioDefaultsResolver()
        : this(
            new ScenarioTemplateRegistry(),
            new ScenarioTemplateRegistry(),
            new ScenarioPersonaPresetService(new ScenarioTemplateRegistry()),
            new ScenarioOverlayService())
    {
    }

    public ScenarioDefaultsResolver(
        IScenarioTemplateRegistry templateRegistry,
        IScenarioArchetypeRegistry archetypeRegistry,
        IScenarioPersonaPresetService personaPresetService,
        IScenarioOverlayService overlayService)
    {
        _templateRegistry = templateRegistry;
        _archetypeRegistry = archetypeRegistry;
        _personaPresetService = personaPresetService;
        _overlayService = overlayService;
    }

    public ScenarioDefinition Resolve(object authoredScenario)
    {
        var envelope = ScenarioSerializationHelper.ToEnvelope(authoredScenario);

        if (envelope.Archetype is { } archetype)
        {
            envelope = Merge(_archetypeRegistry.CreateArchetype(archetype), envelope);
        }
        else if (envelope.Template is { } template)
        {
            envelope = Merge(_templateRegistry.CreateTemplate(template), envelope);
        }

        if (envelope.Personas.Count > 0)
        {
            envelope = _personaPresetService.ApplyPersonas(envelope, envelope.Personas).Scenario;
        }

        if (envelope.Overlays.Count > 0)
        {
            envelope = _overlayService.ApplyOverlays(envelope, envelope.Overlays).Scenario;
        }

        var scenario = new ScenarioDefinition
        {
            Name = envelope.Name,
            Description = envelope.Description,
            Archetype = envelope.Archetype ?? ResolveArchetypeFromTemplate(envelope.Template),
            Personas = envelope.Personas.ToList(),
            CompanyCount = Math.Max(1, envelope.CompanyCount ?? envelope.Companies.Count),
            IndustryProfile = envelope.IndustryProfile ?? "General",
            GeographyProfile = envelope.GeographyProfile ?? "Regional-US",
            DeviationProfile = ResolveDeviationProfile(envelope.DeviationProfile),
            EmployeeSize = envelope.EmployeeSize ?? new SizeBand(),
            Identity = envelope.Identity ?? new IdentityProfile(),
            Applications = envelope.Applications ?? new ApplicationProfile(),
            Infrastructure = envelope.Infrastructure ?? new InfrastructureProfile(),
            Repositories = envelope.Repositories ?? new RepositoryProfile(),
            Cmdb = envelope.Cmdb ?? new CmdbProfile(),
            ObservedData = envelope.ObservedData ?? new ObservedDataProfile(),
            Timeline = envelope.Timeline ?? new TimelineProfile(),
            Packs = envelope.Packs ?? new ScenarioPackProfile(),
            ExternalPlugins = envelope.ExternalPlugins ?? new ExternalPluginScenarioProfile(),
            Anomalies = NormalizeAnomalies(envelope.Anomalies),
            Companies = envelope.Companies.Count > 0
                ? envelope.Companies.ToList()
                : MaterializeCompanies(envelope)
        };

        return scenario with { CompanyCount = scenario.Companies.Count };
    }

    private static ScenarioEnvelope Merge(ScenarioEnvelope template, ScenarioEnvelope overlay)
    {
        return new ScenarioEnvelope
        {
            Name = overlay.Name != "Default" ? overlay.Name : template.Name,
            Description = overlay.Description != "Synthetic enterprise scenario" ? overlay.Description : template.Description,
            Archetype = overlay.Archetype ?? template.Archetype,
            Template = overlay.Template ?? template.Template,
            Personas = overlay.Personas.Count > 0 ? overlay.Personas.ToList() : template.Personas.ToList(),
            Overlays = overlay.Overlays.Count > 0 ? overlay.Overlays.ToList() : template.Overlays.ToList(),
            CompanyCount = overlay.CompanyCount ?? template.CompanyCount,
            IndustryProfile = overlay.IndustryProfile ?? template.IndustryProfile,
            GeographyProfile = overlay.GeographyProfile ?? template.GeographyProfile,
            DeviationProfile = overlay.DeviationProfile ?? template.DeviationProfile,
            EmployeeSize = overlay.EmployeeSize ?? template.EmployeeSize,
            Identity = overlay.Identity ?? template.Identity,
            Applications = overlay.Applications ?? template.Applications,
            Infrastructure = overlay.Infrastructure ?? template.Infrastructure,
            Repositories = overlay.Repositories ?? template.Repositories,
            Cmdb = overlay.Cmdb ?? template.Cmdb,
            ObservedData = overlay.ObservedData ?? template.ObservedData,
            Timeline = overlay.Timeline ?? template.Timeline,
            Packs = overlay.Packs ?? template.Packs,
            ExternalPlugins = overlay.ExternalPlugins ?? template.ExternalPlugins,
            Anomalies = overlay.Anomalies.Count > 0 ? overlay.Anomalies.ToList() : template.Anomalies.ToList(),
            Companies = overlay.Companies.Count > 0 ? overlay.Companies.ToList() : template.Companies.ToList(),
            OfficeCount = overlay.OfficeCount ?? template.OfficeCount
        };
    }

    private static List<ScenarioCompanyDefinition> MaterializeCompanies(ScenarioEnvelope envelope)
    {
        var companyCount = Math.Max(1, envelope.CompanyCount ?? 1);
        var employeeCount = ResolveEmployeeCount(envelope.EmployeeSize);
        var countries = ResolveCountries(envelope.GeographyProfile);
        var officeCount = Math.Max(1, envelope.OfficeCount ?? ResolveOfficeCount(companyCount, countries.Count));
        var companyBaseName = string.IsNullOrWhiteSpace(envelope.Name) ? "Synthetic Enterprise" : envelope.Name;

        return Enumerable.Range(1, companyCount)
            .Select(index => new ScenarioCompanyDefinition
            {
                Name = companyCount == 1 ? companyBaseName : $"{companyBaseName} {index}",
                Industry = envelope.IndustryProfile ?? "General",
                EmployeeCount = employeeCount,
                BusinessUnitCount = Math.Clamp(employeeCount / 600, 3, 8),
                DepartmentCountPerBusinessUnit = employeeCount > 2000 ? 4 : 3,
                TeamCountPerDepartment = employeeCount > 1200 ? 3 : 2,
                OfficeCount = officeCount,
                AddressMode = "CatalogBacked",
                IncludeGeocodes = true,
                SharedMailboxCount = Math.Max(3, employeeCount / 450),
                ServiceAccountCount = Math.Max(4, employeeCount / 250),
                IncludePrivilegedAccounts = true,
                WorkstationCoverageRatio = 0.92,
                ServerCount = Math.Max(6, employeeCount / 80),
                NetworkAssetCountPerOffice = 6,
                TelephonyAssetCountPerOffice = envelope.Infrastructure?.IncludeTelephony == false ? 0 : 18,
                DatabaseCount = Math.Max(4, employeeCount / 140),
                FileShareCount = Math.Max(4, employeeCount / 180),
                CollaborationSiteCount = Math.Max(8, employeeCount / 60),
                Countries = countries
            })
            .ToList();
    }

    private static List<AnomalyProfile> NormalizeAnomalies(IReadOnlyCollection<AnomalyProfile> anomalies)
    {
        return anomalies.Select(a => a with
        {
            Intensity = a.Intensity <= 0 ? a.Weight : a.Intensity,
            Weight = a.Weight <= 0 ? a.Intensity : a.Weight
        }).ToList();
    }

    private static string ResolveDeviationProfile(string? deviationProfile)
        => string.IsNullOrWhiteSpace(deviationProfile)
            ? ScenarioDeviationProfiles.Realistic
            : deviationProfile;

    private static ScenarioArchetypeKind? ResolveArchetypeFromTemplate(ScenarioTemplateKind? template)
        => template switch
        {
            ScenarioTemplateKind.GlobalSaaS => ScenarioArchetypeKind.GlobalSaaS,
            ScenarioTemplateKind.HealthcareNetwork => ScenarioArchetypeKind.HealthcareNetwork,
            ScenarioTemplateKind.RegionalManufacturer => ScenarioArchetypeKind.RegionalManufacturer,
            _ => null
        };

    private static int ResolveEmployeeCount(SizeBand? sizeBand)
    {
        if (sizeBand is null)
        {
            return 250;
        }

        if (sizeBand.Minimum <= 0 && sizeBand.Maximum <= 0)
        {
            return 250;
        }

        if (sizeBand.Maximum <= sizeBand.Minimum)
        {
            return Math.Max(1, sizeBand.Minimum);
        }

        return (sizeBand.Minimum + sizeBand.Maximum) / 2;
    }

    private static List<string> ResolveCountries(string? geographyProfile)
    {
        return geographyProfile?.Trim().ToLowerInvariant() switch
        {
            "global" => new List<string> { "United States", "United Kingdom", "Germany", "India", "Japan" },
            "north-america" => new List<string> { "United States", "Canada", "Mexico" },
            "regional-us" => new List<string> { "United States" },
            _ => new List<string> { "United States" }
        };
    }

    private static int ResolveOfficeCount(int companyCount, int countryCount)
        => Math.Max(2, Math.Max(companyCount, countryCount) * 2);
}

public sealed class ScenarioValidator : IScenarioValidator
{
    private readonly IScenarioDefaultsResolver _resolver;
    private readonly IScenarioPluginProfileHydrator _pluginProfileHydrator;
    private readonly IScenarioPluginContributionResolver _pluginContributionResolver;
    private readonly Lazy<CatalogSet> _catalogs;

    public ScenarioValidator()
        : this(
            new ScenarioDefaultsResolver(),
            new ScenarioPluginProfileHydrator(
                new ScenarioPackProfileResolver(new FirstPartyPackPathResolver()),
                new ExternalPluginScenarioBindingService(),
                new ExternalPluginCapabilityResolver(
                    new GenerationPluginRegistry(
                        Array.Empty<IWorldGenerationPlugin>(),
                        new FileSystemExternalGenerationPluginCatalog(
                            new GenerationPluginManifestValidator(new DataOnlyGenerationPluginSecurityPolicy()),
                            new DataOnlyGenerationPluginSecurityPolicy(),
                            new AllowListExternalPluginTrustPolicy())))),
            new ScenarioPluginContributionResolver(
                new ScenarioPackProfileResolver(new FirstPartyPackPathResolver()),
                new ExternalPluginScenarioBindingService(),
                new ExternalPluginCapabilityResolver(
                    new GenerationPluginRegistry(
                        Array.Empty<IWorldGenerationPlugin>(),
                        new FileSystemExternalGenerationPluginCatalog(
                            new GenerationPluginManifestValidator(new DataOnlyGenerationPluginSecurityPolicy()),
                            new DataOnlyGenerationPluginSecurityPolicy(),
                            new AllowListExternalPluginTrustPolicy())))),
            new FileSystemCatalogLoader())
    {
    }

    public ScenarioValidator(
        IScenarioDefaultsResolver resolver,
        IScenarioPluginProfileHydrator pluginProfileHydrator,
        IScenarioPluginContributionResolver pluginContributionResolver,
        ICatalogLoader catalogLoader)
    {
        _resolver = resolver;
        _pluginProfileHydrator = pluginProfileHydrator;
        _pluginContributionResolver = pluginContributionResolver;

        // Primary domains are resolved from the same catalogs generation defaults to, so validation
        // judges the domains a world would actually be given. Loading is deferred because only a
        // multi-company scenario can collide.
        _catalogs = new Lazy<CatalogSet>(catalogLoader.LoadDefault);
    }

    public ScenarioValidationResult Validate(object scenario)
    {
        // Retired options survive only in the raw document: they map to no CLR member, so they are
        // gone once the scenario is deserialized.
        var messages = scenario is string scenarioJson
            ? RetiredScenarioOptionInspector.Inspect(scenarioJson).ToList()
            : new List<ScenarioValidationMessage>();

        var resolved = _resolver.Resolve(scenario);
        var hydration = _pluginProfileHydrator.Hydrate(resolved);
        messages.AddRange(hydration.Messages);
        resolved = hydration.Scenario;
        var contributionResolution = _pluginContributionResolver.Resolve(resolved);

        if (resolved.CompanyCount <= 0)
        {
            messages.Add(new ScenarioValidationMessage("company-count", ScenarioValidationSeverity.Error, "$.companyCount", "Scenario must resolve to at least one company."));
        }

        if (resolved.EmployeeSize.Maximum > 0 && resolved.EmployeeSize.Maximum < resolved.EmployeeSize.Minimum)
        {
            messages.Add(new ScenarioValidationMessage("employee-size-range", ScenarioValidationSeverity.Error, "$.employeeSize", "EmployeeSize maximum must be greater than or equal to minimum."));
        }

        if (resolved.Companies.Count == 0)
        {
            messages.Add(new ScenarioValidationMessage("companies-empty", ScenarioValidationSeverity.Error, "$.companies", "Scenario must resolve at least one company definition."));
        }

        if (!ScenarioDeviationProfiles.All.Contains(resolved.DeviationProfile, StringComparer.OrdinalIgnoreCase))
        {
            messages.Add(new ScenarioValidationMessage(
                "deviation-profile",
                ScenarioValidationSeverity.Error,
                "$.deviationProfile",
                $"DeviationProfile must be one of: {string.Join(", ", ScenarioDeviationProfiles.All)}."));
        }

        if (!string.IsNullOrWhiteSpace(resolved.Cmdb.DeviationProfile)
            && !ScenarioDeviationProfiles.All.Contains(resolved.Cmdb.DeviationProfile, StringComparer.OrdinalIgnoreCase))
        {
            messages.Add(new ScenarioValidationMessage(
                "cmdb-deviation-profile",
                ScenarioValidationSeverity.Error,
                "$.cmdb.deviationProfile",
                $"CMDB deviation profile override must be one of: {string.Join(", ", ScenarioDeviationProfiles.All)}."));
        }

        var effectiveSecurityConfigurationEndpointCount = resolved.Infrastructure.EffectiveSecurityConfigurationEndpointCount;
        if (effectiveSecurityConfigurationEndpointCount < 0
            || effectiveSecurityConfigurationEndpointCount > InfrastructureProfile.MaximumEffectiveSecurityConfigurationEndpointCount)
        {
            messages.Add(new ScenarioValidationMessage(
                "infrastructure-effective-security-configuration-count",
                ScenarioValidationSeverity.Error,
                "$.infrastructure.effectiveSecurityConfigurationEndpointCount",
                $"EffectiveSecurityConfigurationEndpointCount must be between 0 and {InfrastructureProfile.MaximumEffectiveSecurityConfigurationEndpointCount}."));
        }

        // Endpoints are never invented, so the option is only feasible where the scenario
        // actually generates Windows endpoints, and where the largest company is big enough
        // to supply them: workstation population is derived from a company's headcount.
        var largestCompanyPopulation = resolved.Companies
            .Select(company => company.EmployeeCount)
            .DefaultIfEmpty(0)
            .Max();
        if (effectiveSecurityConfigurationEndpointCount > 0
            && ((!resolved.Infrastructure.IncludeWorkstations && !resolved.Infrastructure.IncludeServers)
                || effectiveSecurityConfigurationEndpointCount > largestCompanyPopulation))
        {
            messages.Add(new ScenarioValidationMessage(
                "infrastructure-effective-security-configuration-population",
                ScenarioValidationSeverity.Error,
                "$.infrastructure.effectiveSecurityConfigurationEndpointCount",
                "The scenario must include workstations or servers, and the largest company must contain at least as many employees as the requested effective security configuration endpoints."));
        }

        var accountOwnershipConditionCount = resolved.Identity.AccountOwnershipConditionCount;
        if (accountOwnershipConditionCount < 0
            || accountOwnershipConditionCount > IdentityProfile.MaximumAccountOwnershipConditionCount)
        {
            messages.Add(new ScenarioValidationMessage(
                "identity-account-ownership-condition-count",
                ScenarioValidationSeverity.Error,
                "$.identity.accountOwnershipConditionCount",
                $"AccountOwnershipConditionCount must be between 0 and {IdentityProfile.MaximumAccountOwnershipConditionCount}."));
        }

        var coverage = resolved.ObservedData.CollectionCoverage;
        if (coverage is not null
            && (new[] { coverage.SoftwareInstallationKeep, coverage.GroupMembershipKeep, coverage.EndpointAdministrativeAssignmentKeep, coverage.EndpointLocalGroupMemberKeep }.Any(v => v < 0 || v > 1)
                || coverage.ProtectGroupsWithAtLeastMembers < 1))
        {
            messages.Add(new ScenarioValidationMessage(
                "observed-data-collection-coverage",
                ScenarioValidationSeverity.Error,
                "$.observedData.collectionCoverage",
                "Every keep fraction must be between 0 and 1 and ProtectGroupsWithAtLeastMembers must be at least 1."));
        }

        var repositories = resolved.Repositories;
        if (repositories.ExtraFileShareAceMean < 0
            || repositories.ExtraFileShareAceAccountShare < 0 || repositories.ExtraFileShareAceAccountShare > 1
            || repositories.ExtraFileShareAceHeavyShareFraction < 0 || repositories.ExtraFileShareAceHeavyShareFraction > 1)
        {
            messages.Add(new ScenarioValidationMessage(
                "repositories-file-share-aces",
                ScenarioValidationSeverity.Error,
                "$.repositories.extraFileShareAceMean",
                "ExtraFileShareAceMean cannot be negative; ExtraFileShareAceAccountShare and ExtraFileShareAceHeavyShareFraction must be between 0 and 1."));
        }

        if (repositories.BroadGroupShareGrantFraction < 0 || repositories.BroadGroupShareGrantFraction > 1)
        {
            messages.Add(new ScenarioValidationMessage(
                "repositories-broad-group-grants",
                ScenarioValidationSeverity.Error,
                "$.repositories.broadGroupShareGrantFraction",
                "BroadGroupShareGrantFraction must be between 0 and 1."));
        }

        if (repositories.BroadGroupShareGrantMinimumMembers < 1)
        {
            messages.Add(new ScenarioValidationMessage(
                "repositories-broad-group-minimum-members",
                ScenarioValidationSeverity.Error,
                "$.repositories.broadGroupShareGrantMinimumMembers",
                "BroadGroupShareGrantMinimumMembers must be at least 1."));
        }

        if (resolved.Identity.OrganizationalUnitDepth < 0 || resolved.Identity.OrganizationalUnitDepth > IdentityProfile.MaximumOrganizationalUnitDepth)
        {
            messages.Add(new ScenarioValidationMessage(
                "identity-organizational-unit-depth",
                ScenarioValidationSeverity.Error,
                "$.identity.organizationalUnitDepth",
                $"OrganizationalUnitDepth must be between 0 and {IdentityProfile.MaximumOrganizationalUnitDepth}."));
        }

        if (resolved.Identity.InterForestTrustCount < 0)
        {
            messages.Add(new ScenarioValidationMessage(
                "identity-inter-forest-trusts",
                ScenarioValidationSeverity.Error,
                "$.identity.interForestTrustCount",
                "InterForestTrustCount cannot be negative."));
        }

        var sidHistory = resolved.Identity.SidHistory;
        if (sidHistory is not null && (sidHistory.AccountCount < 0 || sidHistory.GroupCount < 0 || sidHistory.MaxEntriesPerObject < 1 || sidHistory.MaxEntriesPerObject > SidHistoryProfile.MaximumEntriesPerObject))
        {
            messages.Add(new ScenarioValidationMessage(
                "identity-sid-history",
                ScenarioValidationSeverity.Error,
                "$.identity.sidHistory",
                $"AccountCount and GroupCount cannot be negative and MaxEntriesPerObject must be between 1 and {SidHistoryProfile.MaximumEntriesPerObject}."));
        }

        if (resolved.Identity.ForeignSecurityPrincipalCount < 0)
        {
            messages.Add(new ScenarioValidationMessage(
                "identity-foreign-security-principals",
                ScenarioValidationSeverity.Error,
                "$.identity.foreignSecurityPrincipalCount",
                "ForeignSecurityPrincipalCount cannot be negative."));
        }
        else if (resolved.Identity.ForeignSecurityPrincipalCount > 0 && !resolved.Identity.IncludeHybridDirectory)
        {
            messages.Add(new ScenarioValidationMessage(
                "identity-foreign-security-principals",
                ScenarioValidationSeverity.Error,
                "$.identity.foreignSecurityPrincipalCount",
                "ForeignSecurityPrincipalCount needs IncludeHybridDirectory: without a directory identity store there is no trust and no resource forest to hold a principal."));
        }
        else if (resolved.Identity.ForeignSecurityPrincipalCount > 0 && (resolved.Identity.InterForestTrustCount < 1 || resolved.Companies.Count < 2))
        {
            messages.Add(new ScenarioValidationMessage(
                "identity-foreign-security-principals",
                ScenarioValidationSeverity.Error,
                "$.identity.foreignSecurityPrincipalCount",
                "ForeignSecurityPrincipalCount needs at least two companies and InterForestTrustCount of at least 1: a foreign security principal exists only across a trust."));
        }

        var nesting = resolved.Identity.GroupNesting;
        if (nesting is not null)
        {
            var nestingProblem =
                nesting.TierCount < 0 || nesting.TierCount > GroupNestingProfile.MaximumTierCount
                    ? $"TierCount must be between 0 and {GroupNestingProfile.MaximumTierCount}."
                : nesting.ChainHops < 0 || nesting.ChainHops > GroupNestingProfile.MaximumChainHops
                    ? $"ChainHops must be between 0 and {GroupNestingProfile.MaximumChainHops}."
                : nesting.CycleCount < 0 || nesting.DiamondCount < 0
                    ? "CycleCount and DiamondCount cannot be negative."
                : nesting.GroupsPerThousandPeople < 0 || nesting.ExtraParentsMean < 0 || nesting.AccountMembershipsMean < 0
                    ? "GroupsPerThousandPeople, ExtraParentsMean and AccountMembershipsMean cannot be negative."
                : nesting.TierCount == 0
                  && (nesting.ChainHops > 0 || nesting.CycleCount > 0 || nesting.DiamondCount > 0
                      || nesting.GroupsPerThousandPeople > 0 || nesting.ExtraParentsMean > 0 || nesting.AccountMembershipsMean > 0)
                    ? "TierCount must be at least 1 when any other group nesting value is set."
                : (nesting.DiamondCount > 0 && nesting.TierCount < 3)
                    ? "DiamondCount needs at least 3 tiers."
                    : null;
            if (nestingProblem is not null)
            {
                messages.Add(new ScenarioValidationMessage(
                    "identity-group-nesting",
                    ScenarioValidationSeverity.Error,
                    "$.identity.groupNesting",
                    nestingProblem));
            }
        }

        // The conditions are built from people and shared mailboxes the company already has, and
        // several of them consume a person each, so the option is only feasible where the largest
        // company holds enough employees and at least one shared mailbox to attach access to.
        const int PeoplePerAccountOwnershipCondition = 5;
        var largestCompanySharedMailboxCount = resolved.Companies
            .Select(company => company.SharedMailboxCount)
            .DefaultIfEmpty(0)
            .Max();
        if (accountOwnershipConditionCount > 0
            && (accountOwnershipConditionCount * PeoplePerAccountOwnershipCondition > largestCompanyPopulation
                || accountOwnershipConditionCount > largestCompanySharedMailboxCount))
        {
            messages.Add(new ScenarioValidationMessage(
                "identity-account-ownership-condition-population",
                ScenarioValidationSeverity.Error,
                "$.identity.accountOwnershipConditionCount",
                $"The largest company must contain at least {PeoplePerAccountOwnershipCondition} employees and one shared mailbox "
                + "for every requested account ownership condition, because the conditions are built from people and shared "
                + "mailboxes the company already has."));
        }

        foreach (var company in resolved.Companies)
        {
            if (company.EmployeeCount <= 0)
            {
                messages.Add(new ScenarioValidationMessage("employee-count", ScenarioValidationSeverity.Error, "$.companies[].employeeCount", $"Company '{company.Name}' must have a positive employee count."));
            }

            if (company.Countries.Count == 0)
            {
                messages.Add(new ScenarioValidationMessage("countries-empty", ScenarioValidationSeverity.Warning, "$.companies[].countries", $"Company '{company.Name}' resolved with no countries and will fall back to default geography."));
            }
        }

        messages.AddRange(CheckPrimaryDomainsAreDistinct(resolved.Companies));
        messages.AddRange(contributionResolution.Messages);

        return new ScenarioValidationResult
        {
            IsValid = messages.All(m => m.Severity != ScenarioValidationSeverity.Error),
            Messages = messages,
            Contributions = contributionResolution.Contributions,
            AuthoringHints = contributionResolution.AuthoringHints,
            ResolvedScenario = resolved
        };
    }

    /// <summary>
    /// A company's primary domain becomes the root of its directory naming context, so two companies
    /// resolving to one domain would place both directories in the same namespace and mint the same
    /// distinguished names twice. A distinguished name names a real position in a directory and so
    /// cannot be disambiguated away; the only honest resolution is for the author to rename a
    /// company, which is why this is rejected here rather than modelled.
    /// </summary>
    private IEnumerable<ScenarioValidationMessage> CheckPrimaryDomainsAreDistinct(
        IReadOnlyCollection<ScenarioCompanyDefinition> companies)
    {
        if (companies.Count < 2)
        {
            return Array.Empty<ScenarioValidationMessage>();
        }

        var catalogs = _catalogs.Value;

        return companies
            .Select(company => new
            {
                company.Name,
                Domain = CompanyPrimaryDomainResolver.Resolve(
                    company.Name,
                    CompanyPrimaryDomainResolver.ResolvePrimaryCountry(company.Countries),
                    catalogs)
            })
            .GroupBy(entry => entry.Domain, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => new ScenarioValidationMessage(
                "company-primary-domain-collision",
                ScenarioValidationSeverity.Error,
                "$.companies[].name",
                $"Companies {string.Join(", ", group.Select(entry => $"'{entry.Name}'"))} all resolve to primary domain '{group.Key}'. "
                + "Each company must resolve to its own primary domain, because every directory distinguished name is derived from it. "
                + "Rename all but one of these companies so their names no longer reduce to the same domain label."))
            .ToList();
    }
}

public sealed class ScenarioPluginProfileHydrator : IScenarioPluginProfileHydrator
{
    private readonly IScenarioPackProfileResolver _packProfileResolver;
    private readonly IExternalPluginScenarioBindingService _bindingService;
    private readonly IExternalPluginCapabilityResolver _capabilityResolver;

    public ScenarioPluginProfileHydrator(
        IScenarioPackProfileResolver packProfileResolver,
        IExternalPluginScenarioBindingService bindingService,
        IExternalPluginCapabilityResolver capabilityResolver)
    {
        _packProfileResolver = packProfileResolver;
        _bindingService = bindingService;
        _capabilityResolver = capabilityResolver;
    }

    public ScenarioPluginHydrationResult Hydrate(ScenarioDefinition scenario)
    {
        var profile = _packProfileResolver.Resolve(scenario);
        if (profile.PluginRootPaths.Count == 0 || profile.EnabledCapabilities.Count == 0)
        {
            return new ScenarioPluginHydrationResult
            {
                Scenario = scenario
            };
        }

        var executionSettings = _bindingService.Bind(profile);
        if (!executionSettings.Enabled)
        {
            return new ScenarioPluginHydrationResult
            {
                Scenario = scenario
            };
        }

        var plan = _capabilityResolver.Resolve(new GenerationContext
        {
            Scenario = scenario,
            ExternalPlugins = executionSettings
        });

        if (plan.Contributions.Count == 0)
        {
            return new ScenarioPluginHydrationResult
            {
                Scenario = scenario
            };
        }

        var messages = new List<ScenarioValidationMessage>();
        var configurations = profile.CapabilityConfigurations
            .Select(configuration => new ExternalPluginCapabilityConfiguration
            {
                Capability = configuration.Capability,
                Settings = new Dictionary<string, string?>(configuration.Settings, StringComparer.OrdinalIgnoreCase)
            })
            .ToList();

        foreach (var contribution in plan.Contributions)
        {
            var configuration = configurations
                .FirstOrDefault(item => item.Capability.Equals(contribution.Capability, StringComparison.OrdinalIgnoreCase));

            if (configuration is null)
            {
                configuration = new ExternalPluginCapabilityConfiguration
                {
                    Capability = contribution.Capability,
                    Settings = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
                };
                configurations.Add(configuration);
            }

            foreach (var parameter in contribution.Parameters)
            {
                if (!TryConvertDefaultValue(parameter.DefaultValue, out var defaultValue)
                    || string.IsNullOrWhiteSpace(defaultValue))
                {
                    continue;
                }

                if (configuration.Settings.TryGetValue(parameter.Name, out var existingValue)
                    && !string.IsNullOrWhiteSpace(existingValue))
                {
                    continue;
                }

                configuration.Settings[parameter.Name] = defaultValue;
                messages.Add(new ScenarioValidationMessage(
                    "external-plugin-default-applied",
                    ScenarioValidationSeverity.Info,
                    $"$.externalPlugins.capabilityConfigurations[{contribution.Capability}].settings.{parameter.Name}",
                    $"Applied plugin default for '{contribution.Capability}.{parameter.Name}' = '{defaultValue}'."));
            }
        }

        return new ScenarioPluginHydrationResult
        {
            Scenario = scenario with
            {
                ExternalPlugins = new ExternalPluginScenarioProfile
                {
                    PluginRootPaths = profile.PluginRootPaths.ToList(),
                    EnabledCapabilities = profile.EnabledCapabilities.ToList(),
                    CapabilityConfigurations = configurations,
                    AllowAssemblyPlugins = profile.AllowAssemblyPlugins,
                    ExecutionTimeoutSeconds = profile.ExecutionTimeoutSeconds,
                    MaxGeneratedRecords = profile.MaxGeneratedRecords,
                    MaxWarningCount = profile.MaxWarningCount,
                    MaxDiagnosticEntries = profile.MaxDiagnosticEntries,
                    MaxDiagnosticCharacters = profile.MaxDiagnosticCharacters,
                    MaxInputPayloadBytes = profile.MaxInputPayloadBytes,
                    MaxOutputPayloadBytes = profile.MaxOutputPayloadBytes,
                    RequireContentHashAllowList = profile.RequireContentHashAllowList,
                    RequireAssemblyHashApproval = profile.RequireAssemblyHashApproval,
                    AllowedContentHashes = profile.AllowedContentHashes.ToList()
                }
            },
            Messages = messages
        };
    }

    internal static bool TryConvertDefaultValue(object? value, out string? converted)
    {
        switch (value)
        {
            case null:
                converted = null;
                return false;
            case string text:
                converted = text;
                return true;
            case JsonElement jsonElement:
                converted = jsonElement.ValueKind switch
                {
                    JsonValueKind.String => jsonElement.GetString(),
                    JsonValueKind.Number => jsonElement.ToString(),
                    JsonValueKind.True => "true",
                    JsonValueKind.False => "false",
                    JsonValueKind.Null => null,
                    _ => jsonElement.ToString()
                };
                return !string.IsNullOrWhiteSpace(converted);
            default:
                converted = value.ToString();
                return !string.IsNullOrWhiteSpace(converted);
        }
    }
}

public sealed class ScenarioPluginContributionResolver : IScenarioPluginContributionResolver
{
    private readonly IScenarioPackProfileResolver _packProfileResolver;
    private readonly IExternalPluginScenarioBindingService _bindingService;
    private readonly IExternalPluginCapabilityResolver _capabilityResolver;

    public ScenarioPluginContributionResolver(
        IScenarioPackProfileResolver packProfileResolver,
        IExternalPluginScenarioBindingService bindingService,
        IExternalPluginCapabilityResolver capabilityResolver)
    {
        _packProfileResolver = packProfileResolver;
        _bindingService = bindingService;
        _capabilityResolver = capabilityResolver;
    }

    public ScenarioPluginContributionResolution Resolve(ScenarioDefinition scenario)
    {
        var profile = _packProfileResolver.Resolve(scenario);
        if (profile.PluginRootPaths.Count == 0 || profile.EnabledCapabilities.Count == 0)
        {
            return new ScenarioPluginContributionResolution();
        }

        var executionSettings = _bindingService.Bind(profile);
        if (!executionSettings.Enabled)
        {
            return new ScenarioPluginContributionResolution();
        }

        var plan = _capabilityResolver.Resolve(new GenerationContext
        {
            Scenario = scenario,
            ExternalPlugins = executionSettings
        });

        var messages = plan.Warnings
            .Select(warning => new ScenarioValidationMessage(
                "external-plugin-plan",
                ScenarioValidationSeverity.Warning,
                "$.externalPlugins",
                warning))
            .ToList();

        var contributionsByCapability = plan.Contributions
            .ToDictionary(contribution => contribution.Capability, StringComparer.OrdinalIgnoreCase);

        foreach (var duplicateCapability in profile.CapabilityConfigurations
                     .Where(configuration => !string.IsNullOrWhiteSpace(configuration.Capability))
                     .GroupBy(configuration => configuration.Capability, StringComparer.OrdinalIgnoreCase)
                     .Where(group => group.Count() > 1)
                     .Select(group => group.Key))
        {
            messages.Add(new ScenarioValidationMessage(
                "external-plugin-duplicate-configuration",
                ScenarioValidationSeverity.Error,
                "$.externalPlugins.capabilityConfigurations",
                $"Capability '{duplicateCapability}' is configured more than once."));
        }

        foreach (var configuration in profile.CapabilityConfigurations.Where(configuration => !string.IsNullOrWhiteSpace(configuration.Capability)))
        {
            if (!contributionsByCapability.TryGetValue(configuration.Capability, out var contribution))
            {
                messages.Add(new ScenarioValidationMessage(
                    "external-plugin-unknown-capability-configuration",
                    ScenarioValidationSeverity.Warning,
                    "$.externalPlugins.capabilityConfigurations",
                    $"Capability configuration for '{configuration.Capability}' does not match a discovered enabled plugin capability."));
                continue;
            }

            var parametersByName = contribution.Parameters
                .ToDictionary(parameter => parameter.Name, StringComparer.OrdinalIgnoreCase);

            foreach (var setting in configuration.Settings)
            {
                if (parametersByName.ContainsKey(setting.Key))
                {
                    continue;
                }

                messages.Add(new ScenarioValidationMessage(
                    "external-plugin-unknown-setting",
                    ScenarioValidationSeverity.Warning,
                    $"$.externalPlugins.capabilityConfigurations[{configuration.Capability}].settings.{setting.Key}",
                    $"Setting '{setting.Key}' is not declared by plugin capability '{configuration.Capability}'."));
            }

            foreach (var parameter in contribution.Parameters.Where(parameter => parameter.Required && parameter.DefaultValue is null))
            {
                if (configuration.Settings.TryGetValue(parameter.Name, out var value)
                    && !string.IsNullOrWhiteSpace(value))
                {
                    continue;
                }

                messages.Add(new ScenarioValidationMessage(
                    "external-plugin-missing-required-setting",
                    ScenarioValidationSeverity.Error,
                    $"$.externalPlugins.capabilityConfigurations[{configuration.Capability}].settings.{parameter.Name}",
                    $"Plugin capability '{configuration.Capability}' requires setting '{parameter.Name}'."));
            }
        }

        foreach (var contribution in plan.Contributions)
        {
            var configuration = profile.CapabilityConfigurations
                .FirstOrDefault(item => item.Capability.Equals(contribution.Capability, StringComparison.OrdinalIgnoreCase));

            foreach (var parameter in contribution.Parameters.Where(parameter => parameter.Required && parameter.DefaultValue is null))
            {
                if (configuration is not null
                    && configuration.Settings.TryGetValue(parameter.Name, out var value)
                    && !string.IsNullOrWhiteSpace(value))
                {
                    continue;
                }

                messages.Add(new ScenarioValidationMessage(
                    "external-plugin-missing-required-setting",
                    ScenarioValidationSeverity.Error,
                    $"$.externalPlugins.capabilityConfigurations[{contribution.Capability}].settings.{parameter.Name}",
                    $"Plugin capability '{contribution.Capability}' requires setting '{parameter.Name}'."));
            }
        }

        return new ScenarioPluginContributionResolution
        {
            Contributions = plan.Contributions,
            AuthoringHints = BuildAuthoringHints(plan.Contributions, profile),
            Messages = messages
        };
    }

    private static List<ScenarioPluginAuthoringHint> BuildAuthoringHints(
        IReadOnlyCollection<GenerationPluginCapabilityContribution> contributions,
        ExternalPluginScenarioProfile profile)
    {
        return contributions
            .Select(contribution =>
            {
                var existingConfiguration = profile.CapabilityConfigurations
                    .FirstOrDefault(item => item.Capability.Equals(contribution.Capability, StringComparison.OrdinalIgnoreCase));

                var suggestedSettings = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                if (existingConfiguration is not null)
                {
                    foreach (var setting in existingConfiguration.Settings)
                    {
                        suggestedSettings[setting.Key] = setting.Value;
                    }
                }

                foreach (var parameter in contribution.Parameters)
                {
                    if (suggestedSettings.ContainsKey(parameter.Name))
                    {
                        continue;
                    }

                    if (ScenarioPluginProfileHydrator.TryConvertDefaultValue(parameter.DefaultValue, out var defaultValue))
                    {
                        suggestedSettings[parameter.Name] = defaultValue;
                    }
                }

                return new ScenarioPluginAuthoringHint
                {
                    Capability = contribution.Capability,
                    DisplayName = contribution.DisplayName,
                    SuggestedSettings = suggestedSettings,
                    Parameters = contribution.Parameters.ToList(),
                    Metadata = new Dictionary<string, string?>(contribution.Metadata, StringComparer.OrdinalIgnoreCase)
                };
            })
            .ToList();
    }
}

internal static class ScenarioSerializationHelper
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public static ScenarioEnvelope ToEnvelope(object input)
    {
        if (input is ScenarioMergeResult mergeResult)
        {
            return mergeResult.Scenario;
        }

        if (input is ScenarioEnvelope envelope)
        {
            return envelope;
        }

        if (input is ScenarioDefinition definition)
        {
            return new ScenarioEnvelope
            {
                Name = definition.Name,
                Description = definition.Description,
                Archetype = definition.Archetype,
                CompanyCount = definition.CompanyCount > 0 ? definition.CompanyCount : definition.Companies.Count,
                IndustryProfile = definition.IndustryProfile,
                GeographyProfile = definition.GeographyProfile,
                DeviationProfile = definition.DeviationProfile,
                EmployeeSize = definition.EmployeeSize,
                Identity = definition.Identity,
                Applications = definition.Applications,
                Infrastructure = definition.Infrastructure,
                Repositories = definition.Repositories,
                Cmdb = definition.Cmdb,
                ObservedData = definition.ObservedData,
                Timeline = definition.Timeline,
                Packs = definition.Packs,
                ExternalPlugins = definition.ExternalPlugins,
                Anomalies = definition.Anomalies.ToList(),
                Companies = definition.Companies.ToList()
            };
        }

        if (input is string json)
        {
            return JsonSerializer.Deserialize<ScenarioEnvelope>(json, JsonOptions)
                ?? throw new InvalidOperationException("Scenario input could not be parsed.");
        }

        var serialized = JsonSerializer.Serialize(input, JsonOptions);
        return JsonSerializer.Deserialize<ScenarioEnvelope>(serialized, JsonOptions)
            ?? throw new InvalidOperationException("Scenario input could not be converted into a scenario envelope.");
    }
}

file static class ScenarioEnvelopeExtensions
{
    public static ScenarioEnvelope WithOverlay(
        this ScenarioEnvelope envelope,
        int? companyCount = null,
        SizeBand? employeeSize = null,
        IdentityProfile? identity = null,
        ApplicationProfile? applications = null,
        InfrastructureProfile? infrastructure = null,
        RepositoryProfile? repositories = null,
        CmdbProfile? cmdb = null,
        ObservedDataProfile? observedData = null,
        string? geographyProfile = null,
        string? deviationProfile = null,
        int? officeCount = null,
        List<AnomalyProfile>? anomalies = null)
    {
        return new ScenarioEnvelope
        {
            Name = envelope.Name,
            Description = envelope.Description,
            Archetype = envelope.Archetype,
            Template = envelope.Template,
            Personas = envelope.Personas.ToList(),
            Overlays = envelope.Overlays.ToList(),
            CompanyCount = companyCount ?? envelope.CompanyCount,
            IndustryProfile = envelope.IndustryProfile,
            GeographyProfile = geographyProfile ?? envelope.GeographyProfile,
            DeviationProfile = deviationProfile ?? envelope.DeviationProfile,
            EmployeeSize = employeeSize ?? envelope.EmployeeSize,
            Identity = identity ?? envelope.Identity,
            Applications = applications ?? envelope.Applications,
            Infrastructure = infrastructure ?? envelope.Infrastructure,
            Repositories = repositories ?? envelope.Repositories,
            Cmdb = cmdb ?? envelope.Cmdb,
            ObservedData = observedData ?? envelope.ObservedData,
            Timeline = envelope.Timeline,
            Packs = envelope.Packs,
            ExternalPlugins = envelope.ExternalPlugins,
            Anomalies = anomalies ?? envelope.Anomalies.ToList(),
            Companies = envelope.Companies.ToList(),
            OfficeCount = officeCount ?? envelope.OfficeCount
        };
    }
}
