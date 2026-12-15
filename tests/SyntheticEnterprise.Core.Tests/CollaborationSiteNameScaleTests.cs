using Microsoft.Extensions.DependencyInjection;
using SyntheticEnterprise.Contracts.Abstractions;
using SyntheticEnterprise.Contracts.Configuration;
using SyntheticEnterprise.Contracts.Models;
using SyntheticEnterprise.Core.Abstractions;
using SyntheticEnterprise.Core.DependencyInjection;

namespace SyntheticEnterprise.Core.Tests;

/// <summary>
/// At 100,000 employees (bead DTEnvDiscovery-dtj58.2) site name generation never returned: the fallback names were a closed set of 54 per
/// department and workspace type, and once they were used up the search for an unused name looped forever. Names must stay unique and
/// generation must finish however many sites a department holds.
/// </summary>
public sealed class CollaborationSiteNameScaleTests
{
    [Fact]
    public async Task Many_Sites_In_One_Department_Finish_With_Unique_Names()
    {
        var worker = Task.Run(() => Generate(siteCount: 600));

        if (await Task.WhenAny(worker, Task.Delay(TimeSpan.FromSeconds(60))) != worker)
        {
            // Generation cannot be cancelled; observe a late fault so it never surfaces as an unobserved task exception.
            _ = worker.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted);
            Assert.Fail("site generation did not finish within 60 s (name search looping)");
        }

        var world = await worker;
        Assert.Equal(600, world.CollaborationSites.Count);
        Assert.Equal(world.CollaborationSites.Count, world.CollaborationSites.Select(s => s.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void A_Few_Sites_Keep_The_Names_They_Always_Had()
    {
        var first = Generate(siteCount: 20);
        var second = Generate(siteCount: 20);

        Assert.Equal(first.CollaborationSites.Select(s => s.Name), second.CollaborationSites.Select(s => s.Name));
        Assert.DoesNotContain(first.CollaborationSites, s => s.Name.EndsWith(" 2", StringComparison.Ordinal));
    }

    private static SyntheticEnterpriseWorld Generate(int siteCount)
    {
        var generator = new ServiceCollection().AddSyntheticEnterpriseCore().BuildServiceProvider().GetRequiredService<IWorldGenerator>();
        var context = new GenerationContext
        {
            Seed = 4127,
            GeneratedAt = new DateTimeOffset(2026, 4, 17, 9, 30, 0, TimeSpan.Zero),
            Scenario = new ScenarioDefinition
            {
                Name = "Site Name Scale",
                Identity = new IdentityProfile { IncludeExternalWorkforce = false, IncludeB2BGuests = false },
                Companies = new()
                {
                    new ScenarioCompanyDefinition
                    {
                        Name = "Site Co", Industry = "Manufacturing", EmployeeCount = 300, BusinessUnitCount = 1, DepartmentCountPerBusinessUnit = 1,
                        TeamCountPerDepartment = 2, OfficeCount = 1, CollaborationSiteCount = siteCount, Countries = new() { "United States" },
                    },
                },
            },
        };
        return generator.Generate(context, new CatalogSet()).World;
    }
}
