namespace SyntheticEnterprise.Core.Generation;

using SyntheticEnterprise.Contracts.Abstractions;
using SyntheticEnterprise.Contracts.Models;
using SyntheticEnterprise.Core.Abstractions;
using SyntheticEnterprise.Core.Plugins;
using SyntheticEnterprise.Core.Services;

public sealed class DefaultWorldGenerator : IWorldGenerator
{
    private readonly IReadOnlyDictionary<string, IWorldGenerationPlugin> _plugins;
    private readonly IGenerationPluginExecutionPlanner _planner;
    private readonly IExternalPluginOrchestrator _externalPluginOrchestrator;
    private readonly ILayerOwnershipRegistry _layerOwnershipRegistry;
    private readonly IWorldOwnershipReconciliationService _worldOwnershipReconciliationService;
    private readonly IWorldReferenceRepairService _worldReferenceRepairService;
    private readonly IWorldInvariantValidator _worldInvariantValidator;
    private readonly IWorldQualityAuditService _worldQualityAuditService;
    private readonly ITemporalSimulationService _temporalSimulationService;
    private readonly IRandomSource _randomSource;
    private readonly IGenerationClock _clock;

    public DefaultWorldGenerator(
        IEnumerable<IWorldGenerationPlugin> plugins,
        IGenerationPluginExecutionPlanner planner,
        IExternalPluginOrchestrator externalPluginOrchestrator,
        ILayerOwnershipRegistry layerOwnershipRegistry,
        IWorldOwnershipReconciliationService worldOwnershipReconciliationService,
        IWorldReferenceRepairService worldReferenceRepairService,
        IWorldInvariantValidator worldInvariantValidator,
        IWorldQualityAuditService worldQualityAuditService,
        ITemporalSimulationService temporalSimulationService,
        IRandomSource randomSource,
        IGenerationClock clock)
    {
        _plugins = plugins.ToDictionary(plugin => plugin.Manifest.Capability, StringComparer.OrdinalIgnoreCase);
        _planner = planner;
        _externalPluginOrchestrator = externalPluginOrchestrator;
        _layerOwnershipRegistry = layerOwnershipRegistry;
        _worldOwnershipReconciliationService = worldOwnershipReconciliationService;
        _worldReferenceRepairService = worldReferenceRepairService;
        _worldInvariantValidator = worldInvariantValidator;
        _worldQualityAuditService = worldQualityAuditService;
        _temporalSimulationService = temporalSimulationService;
        _randomSource = randomSource;
        _clock = clock;
    }

    public GenerationResult Generate(GenerationContext context, CatalogSet catalogs)
    {
        using var clockScope = _clock.Use(context.GeneratedAt);
        _randomSource.Reseed(context.Seed);
        var world = new SyntheticEnterpriseWorld();
        var plan = _planner.BuildPlan(context.Scenario, _plugins.Values);
        var appliedPlugins = new List<string>();

        foreach (var manifest in plan.ActivePlugins)
        {
            if (_plugins.TryGetValue(manifest.Capability, out var plugin))
            {
                plugin.Execute(world, context, catalogs);
                appliedPlugins.Add(manifest.Capability);
            }
        }

        var warnings = new List<string>();
        PolicySettingTimestampNormalizer.Apply(world, context);
        var externalPluginResult = _externalPluginOrchestrator.Apply(world, context, catalogs);
        appliedPlugins.AddRange(externalPluginResult.AppliedCapabilities);
        warnings.AddRange(externalPluginResult.Warnings);
        Identity.SecurityIdentifierStage.Apply(world, context.Scenario.Identity);
        var ownershipResult = _worldOwnershipReconciliationService.Reconcile(world);
        warnings.AddRange(ownershipResult.Warnings);
        var repairResult = _worldReferenceRepairService.Repair(world);
        warnings.AddRange(repairResult.Warnings);
        var invariantValidationResult = _worldInvariantValidator.Validate(world);
        if (invariantValidationResult.Errors.Count > 0)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, invariantValidationResult.Errors));
        }

        var qualityAuditResult = _worldQualityAuditService.Audit(world);
        warnings.AddRange(qualityAuditResult.Warnings);
        CollectionCoverageApplier.Apply(world, context.Scenario.ObservedData.CollectionCoverage);
        var temporalResult = _temporalSimulationService.Generate(context, world);

        var statistics = new GenerationStatistics
        {
            CompanyCount = world.Companies.Count,
            OfficeCount = world.Offices.Count,
            PersonCount = world.People.Count,
            AccountCount = world.Accounts.Count,
            GroupCount = world.Groups.Count,
            ApplicationCount = world.Applications.Count,
            DeviceCount = world.Devices.Count + world.Servers.Count,
            ActiveDirectorySiteCount = world.ActiveDirectorySites.Count,
            SiteLinkCount = world.ActiveDirectorySiteLinks.Count,
            NetworkSubnetCount = world.NetworkSubnets.Count,
            RepositoryCount = world.Databases.Count
                + world.FileShares.Count
                + world.CollaborationSites.Count
                + world.CollaborationChannels.Count
                + world.CollaborationChannelTabs.Count
                + world.DocumentLibraries.Count
                + world.SitePages.Count
                + world.DocumentFolders.Count,
            ContainerCount = world.Containers.Count,
            OrganizationalUnitCount = world.OrganizationalUnits.Count,
            PolicyCount = world.Policies.Count,
            PolicySettingCount = world.PolicySettings.Count,
            PolicyTargetLinkCount = world.PolicyTargetLinks.Count
        };

        var worldMetadata = new WorldMetadata
        {
            Scenario = context.Scenario,
            Seed = context.Seed,
            GeneratedAt = context.GeneratedAt,
            CatalogRootPath = context.Metadata.TryGetValue("CatalogRootPath", out var catalogRootPath) ? catalogRootPath : null,
            CatalogKeys = new HashSet<string>(
                catalogs.CsvCatalogs.Keys.Concat(catalogs.JsonCatalogs.Keys),
                StringComparer.OrdinalIgnoreCase),
            AppliedLayers = new HashSet<string>(appliedPlugins, StringComparer.OrdinalIgnoreCase),
            OwnedArtifacts = _layerOwnershipRegistry.GetOwnedArtifacts().ToList()
        };
        var quality = WorldQualityReportBuilder.Build(
            qualityAuditResult,
            statistics,
            worldMetadata,
            temporalResult);
        warnings.AddRange(quality.Warnings.Where(warning => !warnings.Contains(warning, StringComparer.OrdinalIgnoreCase)));

        return new GenerationResult
        {
            World = world,
            Statistics = statistics,
            Quality = quality,
            Temporal = temporalResult,
            Catalogs = catalogs,
            WorldMetadata = worldMetadata,
            Warnings = warnings
        };
    }
}
