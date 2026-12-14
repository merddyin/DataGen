namespace SyntheticEnterprise.Core.Generation.Infrastructure;

using System.Security.Cryptography;
using System.Text;
using SyntheticEnterprise.Contracts.Abstractions;
using SyntheticEnterprise.Contracts.Configuration;
using SyntheticEnterprise.Contracts.Models;
using SyntheticEnterprise.Core.Abstractions;
using SyntheticEnterprise.Core.Generation.Policy;

public sealed class BasicInfrastructureGenerator : IInfrastructureGenerator
{
    private readonly AppendOnlyKeyIndex<DeviceSoftwareInstallation> _deviceInstallIndex = new(i => InstallKey(i.DeviceId, i.SoftwareId));
    private readonly AppendOnlyKeyIndex<ServerSoftwareInstallation> _serverInstallIndex = new(i => InstallKey(i.ServerId, i.SoftwareId));

    private readonly AppendOnlyKeyIndex<DirectoryGroupMembership> _membershipIndex = new(m => MembershipKey(m.GroupId, m.MemberObjectId, m.MemberObjectType));
    private readonly AppendOnlyKeyIndex<ManagedDevice> _deviceById = new(d => (d.Id ?? string.Empty).ToUpperInvariant());
    private readonly AppendOnlyKeyIndex<ServerAsset> _serverById = new(d => (d.Id ?? string.Empty).ToUpperInvariant());
    private readonly AccountNameIndex _accountNames = new();

    private static string MembershipKey(string? group, string? member, string? type)
        => (group ?? string.Empty).ToUpperInvariant() + "\u001f" + (member ?? string.Empty).ToUpperInvariant() + "\u001f" + (type ?? string.Empty).ToUpperInvariant();

    private static string InstallKey(string? owner, string? software)
        => (owner ?? string.Empty).ToUpperInvariant() + "\u001f" + (software ?? string.Empty).ToUpperInvariant();

    private readonly IIdFactory _idFactory;
    private readonly IRandomSource _randomSource;
    private readonly IClock _clock;

    public BasicInfrastructureGenerator(IIdFactory idFactory, IRandomSource randomSource, IClock clock)
    {
        _idFactory = idFactory;
        _randomSource = randomSource;
        _clock = clock;
    }

    public void GenerateInfrastructure(SyntheticEnterpriseWorld world, GenerationContext context, CatalogSet catalogs)
    {
        EnsureSoftwareCatalog(world, catalogs);

        foreach (var company in world.Companies)
        {
            var definition = context.Scenario.Companies.FirstOrDefault(c =>
                string.Equals(c.Name, company.Name, StringComparison.OrdinalIgnoreCase));

            if (definition is null)
            {
                continue;
            }

            var people = world.People.Where(p => p.CompanyId == company.Id).ToList();
            var offices = world.Offices.Where(o => o.CompanyId == company.Id).ToList();
            var teams = world.Teams.Where(t => t.CompanyId == company.Id).ToList();
            var privilegedAccounts = world.Accounts.Where(a => a.CompanyId == company.Id && a.AccountType == "Privileged").ToList();
            var ous = world.OrganizationalUnits.Where(o => o.CompanyId == company.Id).ToList();

            var userAccounts = world.Accounts.Where(a => a.CompanyId == company.Id && a.AccountType == "User").ToList();
            CreateWorkstations(world, company, definition, people, userAccounts, privilegedAccounts, offices, ous);
            CreateServers(world, company, definition, offices, teams, ous);
            CreateNetworkAssets(world, company, definition, offices);
            CreateTelephonyAssets(world, company, definition, people, offices);
            CreateDirectorySitesAndSubnets(world, company, offices);
            CreateSoftwareInstallations(world, company);
            CreateAdministrativeEndpointControls(world, company, privilegedAccounts);
            CreateEndpointPolicyAndLocalGroupState(world, company);
            if (context.Scenario.Infrastructure?.IncludeRepresentativeManagementObservations == true)
            {
                RepresentativeManagementObservationGenerator.Apply(
                    world,
                    company,
                    context,
                    _idFactory,
                    context.Scenario.Infrastructure);
            }

            if (context.Scenario.Infrastructure is { EffectiveSecurityConfigurationEndpointCount: > 0 } infrastructure)
            {
                EffectiveSecurityConfigurationGenerator.Apply(
                    world,
                    company,
                    _idFactory,
                    infrastructure);
            }
        }
    }

    private void EnsureSoftwareCatalog(SyntheticEnterpriseWorld world, CatalogSet catalogs)
    {
        if (world.SoftwarePackages.Count > 0)
        {
            return;
        }

        var added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (catalogs.CsvCatalogs.TryGetValue("software_catalog", out var rows))
        {
            foreach (var row in rows)
            {
                var name = Read(row, "Name");
                if (string.IsNullOrWhiteSpace(name) || !added.Add(name))
                {
                    continue;
                }

                world.SoftwarePackages.Add(new SoftwarePackage
                {
                    Id = _idFactory.Next("SW"),
                    Name = name,
                    Category = Read(row, "Category"),
                    Vendor = Read(row, "Vendor"),
                    Version = Read(row, "Version")
                });
            }
        }

        if (world.SoftwarePackages.Count == 0)
        {
            var fallback = new[]
            {
                ("Microsoft 365 Apps", "Productivity", "Microsoft", "2408"),
                ("Microsoft Teams", "Collaboration", "Microsoft", "2.1"),
                ("Google Chrome", "Browser", "Google", "135"),
                ("Microsoft Edge", "Browser", "Microsoft", "135"),
                ("CrowdStrike Falcon", "Security", "CrowdStrike", "7.2"),
                ("Cisco AnyConnect", "VPN", "Cisco", "5.1"),
                ("Visual Studio Code", "Developer", "Microsoft", "1.99"),
                ("7-Zip", "Utility", "7-Zip", "24.09"),
                ("SQL Server", "Database", "Microsoft", "2022"),
                ("IIS", "Web", "Microsoft", "10.0"),
                ("Windows Server Backup", "Backup", "Microsoft", "10.0"),
                ("VMware Tools", "Virtualization", "VMware", "12.5")
            };

            foreach (var item in fallback)
            {
                world.SoftwarePackages.Add(new SoftwarePackage
                {
                    Id = _idFactory.Next("SW"),
                    Name = item.Item1,
                    Category = item.Item2,
                    Vendor = item.Item3,
                    Version = item.Item4
                });
            }
        }
    }

    private void CreateWorkstations(
        SyntheticEnterpriseWorld world,
        Company company,
        ScenarioCompanyDefinition definition,
        IReadOnlyList<Person> people,
        IReadOnlyList<DirectoryAccount> userAccounts,
        IReadOnlyList<DirectoryAccount> privilegedAccounts,
        IReadOnlyList<Office> offices,
        IReadOnlyList<DirectoryOrganizationalUnit> ous)
    {
        var target = Math.Max(1, (int)Math.Round(people.Count * Math.Clamp(definition.WorkstationCoverageRatio, 0.1, 1.5)));
        var models = new[]
        {
            ("Dell", "Latitude 7450", "Windows 11 Enterprise", "23H2"),
            ("Lenovo", "ThinkPad T14", "Windows 11 Enterprise", "23H2"),
            ("HP", "EliteBook 840", "Windows 11 Enterprise", "23H2"),
            ("Apple", "MacBook Pro 14", "macOS", "14.7")
        };
        var workstationOu = ous.FirstOrDefault(ou => ou.Name == "Workstations");
        var officeCityById = offices.ToDictionary(office => office.Id, office => office.City, StringComparer.OrdinalIgnoreCase);
        var workstationLocationOus = ous
            .Where(ou => string.Equals(ou.Purpose, "Location Workstations", StringComparison.OrdinalIgnoreCase))
            .GroupBy(ou => ou.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var privilegedAccessWorkstationOu = ous.FirstOrDefault(ou => ou.Name == "Privileged Access Workstations");

        for (var i = 0; i < target; i++)
        {
            var person = people[i % people.Count];
            var account = userAccounts.FirstOrDefault(a => a.PersonId == person.Id);
            var model = models[i % models.Length];
            var hostname = BuildHostname(company.Name, person.LastName, i + 1, "WS");
            var targetWorkstationOu = !string.IsNullOrWhiteSpace(person.OfficeId)
                                      && officeCityById.TryGetValue(person.OfficeId, out var officeCity)
                                      && workstationLocationOus.TryGetValue(officeCity, out var officeOu)
                ? officeOu
                : workstationOu;
            var joinProfile = ResolveWorkstationJoinProfile(model.Item3, contextSupportsHybridDirectory: world.IdentityStores.Any(store =>
                store.CompanyId == company.Id &&
                string.Equals(store.StoreType, "EntraTenant", StringComparison.OrdinalIgnoreCase)));
            var accountLinks = CreateMachineAccounts(
                world,
                company,
                hostname,
                targetWorkstationOu,
                administrativeTier: null,
                createOnPremAccount: joinProfile.CreateOnPremAccount,
                createCloudAccount: joinProfile.CreateCloudAccount);

            world.Devices.Add(new ManagedDevice
            {
                Id = _idFactory.Next("DEV"),
                CompanyId = company.Id,
                DeviceType = "Workstation",
                Hostname = hostname,
                AssetTag = $"AT-{company.Name[..Math.Min(3, company.Name.Length)].ToUpperInvariant()}-{i + 1000}",
                SerialNumber = $"SN{company.Id[^4..]}{i + 100000}",
                Manufacturer = model.Item1,
                Model = model.Item2,
                OperatingSystem = model.Item3,
                OperatingSystemVersion = model.Item4,
                AssignedPersonId = person.Id,
                AssignedOfficeId = person.OfficeId,
                DirectoryAccountId = account?.Id,
                OnPremDirectoryAccountId = accountLinks.OnPremAccountId,
                CloudDirectoryAccountId = accountLinks.CloudAccountId,
                OuId = null,
                DistinguishedName = null,
                DomainJoined = joinProfile.CreateOnPremAccount,
                ComplianceState = _randomSource.NextDouble() < 0.92 ? "Compliant" : "NonCompliant",
                LastSeen = _clock.UtcNow.AddDays(-_randomSource.Next(0, 45))
            });
        }

        if (privilegedAccessWorkstationOu is null || privilegedAccounts.Count == 0)
        {
            return;
        }

        var privilegedPeople = privilegedAccounts
            .Where(account => !string.IsNullOrWhiteSpace(account.PersonId))
            .Select(account => new
            {
                Account = account,
                Person = people.FirstOrDefault(person => string.Equals(person.Id, account.PersonId, StringComparison.OrdinalIgnoreCase))
            })
            .Where(entry => entry.Person is not null)
            .DistinctBy(entry => entry.Person!.Id)
            .Take(Math.Clamp((int)Math.Ceiling(privilegedAccounts.Count / 8.0), 1, Math.Max(1, privilegedAccounts.Count)))
            .ToList();

        for (var i = 0; i < privilegedPeople.Count; i++)
        {
            var privilegedPerson = privilegedPeople[i].Person!;
            var privilegedAccount = privilegedPeople[i].Account;
            var hostname = BuildHostname(company.Name, privilegedPerson.LastName, i + 1, "PAW");
            var accountLinks = CreateMachineAccounts(
                world,
                company,
                hostname,
                privilegedAccessWorkstationOu,
                administrativeTier: "Tier1",
                createOnPremAccount: true,
                createCloudAccount: true);

            world.Devices.Add(new ManagedDevice
            {
                Id = _idFactory.Next("DEV"),
                CompanyId = company.Id,
                DeviceType = "PrivilegedAccessWorkstation",
                Hostname = hostname,
                AssetTag = $"PAW-{company.Name[..Math.Min(3, company.Name.Length)].ToUpperInvariant()}-{i + 500}",
                SerialNumber = $"PWSN{company.Id[^4..]}{i + 700000}",
                Manufacturer = "Dell",
                Model = "Precision 7680",
                OperatingSystem = "Windows 11 Enterprise",
                OperatingSystemVersion = "23H2",
                AssignedPersonId = privilegedPerson.Id,
                AssignedOfficeId = privilegedPerson.OfficeId,
                DirectoryAccountId = privilegedAccount.Id,
                OnPremDirectoryAccountId = accountLinks.OnPremAccountId,
                CloudDirectoryAccountId = accountLinks.CloudAccountId,
                OuId = null,
                DistinguishedName = null,
                DomainJoined = true,
                ComplianceState = "Compliant",
                LastSeen = _clock.UtcNow.AddDays(-_randomSource.Next(0, 10))
            });
        }
    }

    private void CreateServers(
        SyntheticEnterpriseWorld world,
        Company company,
        ScenarioCompanyDefinition definition,
        IReadOnlyList<Office> offices,
        IReadOnlyList<Team> teams,
        IReadOnlyList<DirectoryOrganizationalUnit> ous)
    {
        var serverEnvironments = ous
            .Where(ou => ou.ParentOuId is not null)
            .GroupBy(ou => ou.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var serversOu = ous.FirstOrDefault(ou => ou.Name == "Servers");
        var domainControllersGroup = world.Groups.FirstOrDefault(group =>
            group.CompanyId == company.Id
            && string.Equals(group.Name, "Domain Controllers", StringComparison.OrdinalIgnoreCase));
        var targetServerCount = Math.Max(1, definition.ServerCount);
        var jumpHostCount = targetServerCount >= 10 ? 1 : 0;
        var primaryServerCount = Math.Max(1, targetServerCount - jumpHostCount);
        var officePlan = BuildServerOfficePlan(offices, primaryServerCount);
        var rolePlan = BuildServerRolePlan(primaryServerCount, offices.Count);

        for (var i = 0; i < primaryServerCount; i++)
        {
            var office = officePlan.Count > 0 ? officePlan[i % officePlan.Count] : null;
            var role = rolePlan[i % rolePlan.Count];
            var team = SelectServerOwnerTeam(teams, role);
            var environment = ResolveServerEnvironment(role, i, primaryServerCount);
            var targetOu = string.Equals(role, "Domain Controller", StringComparison.OrdinalIgnoreCase)
                ? ous.FirstOrDefault(ou => string.Equals(ou.Name, "Domain Controllers", StringComparison.OrdinalIgnoreCase)
                                            && string.Equals(ou.Purpose, "Domain Controllers", StringComparison.OrdinalIgnoreCase))
                  ?? CreateExternalDefaultDomainControllersOu(company.PrimaryDomain)
                : null;
            targetOu ??= serverEnvironments.TryGetValue(environment, out var environmentOu)
                ? environmentOu
                : serversOu;
            var hostname = BuildServerHostname(company.Name, role, i + 1);
            var accountLinks = CreateMachineAccounts(
                world,
                company,
                hostname,
                targetOu,
                administrativeTier: string.Equals(role, "Domain Controller", StringComparison.OrdinalIgnoreCase) ? "Tier0" : "Tier1",
                createOnPremAccount: true,
                createCloudAccount: false);
            if (string.Equals(role, "Domain Controller", StringComparison.OrdinalIgnoreCase)
                && domainControllersGroup is not null
                && !string.IsNullOrWhiteSpace(accountLinks.OnPremAccountId))
            {
                AddComputerMembership(world, domainControllersGroup.Id, accountLinks.OnPremAccountId!, "Account");
            }

            var server = new ServerAsset
            {
                Id = _idFactory.Next("SRV"),
                CompanyId = company.Id,
                Hostname = hostname,
                ServerRole = role,
                Environment = environment,
                OperatingSystem = "Windows Server",
                OperatingSystemVersion = i % 3 == 0 ? "2022" : "2019",
                OfficeId = office?.Id ?? "",
                DirectoryAccountId = accountLinks.PrimaryAccountId,
                OnPremDirectoryAccountId = accountLinks.OnPremAccountId,
                CloudDirectoryAccountId = accountLinks.CloudAccountId,
                OuId = null,
                DistinguishedName = null,
                DomainJoined = true,
                OwnerTeamId = team?.Id ?? "",
                Criticality = i % 5 == 0 ? "High" : "Medium",
                ServicePorts = ResolveServerServicePorts(role),
                InfrastructureAgentNoise = ResolveInfrastructureAgentNoise(role, i)
            };
            world.Servers.Add(server);
            AddInfrastructureAgentObservation(world, company, server, i);
        }

        if (jumpHostCount == 1)
        {
            var office = offices.FirstOrDefault();
            var team = teams.FirstOrDefault();
            var targetOu = serverEnvironments.TryGetValue("Production", out var productionOu)
                ? productionOu
                : serversOu;
            var hostname = BuildServerHostname(company.Name, "Jump Host", targetServerCount);
            var accountLinks = CreateMachineAccounts(
                world,
                company,
                hostname,
                targetOu,
                administrativeTier: "Tier1",
                createOnPremAccount: true,
                createCloudAccount: false);

            var jumpHost = new ServerAsset
            {
                Id = _idFactory.Next("SRV"),
                CompanyId = company.Id,
                Hostname = hostname,
                ServerRole = "Jump Host",
                Environment = "Production",
                OperatingSystem = "Windows Server",
                OperatingSystemVersion = "2022",
                OfficeId = office?.Id ?? "",
                DirectoryAccountId = accountLinks.PrimaryAccountId,
                OnPremDirectoryAccountId = accountLinks.OnPremAccountId,
                CloudDirectoryAccountId = accountLinks.CloudAccountId,
                OuId = null,
                DistinguishedName = null,
                DomainJoined = true,
                OwnerTeamId = team?.Id ?? "",
                Criticality = "High",
                ServicePorts = ResolveServerServicePorts("Jump Host"),
                InfrastructureAgentNoise = ResolveInfrastructureAgentNoise("Jump Host", targetServerCount)
            };
            world.Servers.Add(jumpHost);
            AddInfrastructureAgentObservation(world, company, jumpHost, targetServerCount);
        }
    }

    private void AddInfrastructureAgentObservation(
        SyntheticEnterpriseWorld world,
        Company company,
        ServerAsset server,
        int index)
    {
        var processName = ResolveInfrastructureAgentProcessName(server.InfrastructureAgentNoise);
        if (string.IsNullOrWhiteSpace(processName))
        {
            return;
        }

        world.ConnectionObservations.Add(new ConnectionObservation
        {
            Id = BuildConnectionObservationId("agent", server.Id, server.Id, "443"),
            CompanyId = company.Id,
            SourceServerId = server.Id,
            TargetServerId = server.Id,
            ObservationKind = "InfrastructureAgentNoise",
            RemotePort = 443,
            Protocol = "HTTPS",
            ProcessName = processName,
            Direction = "Outbound",
            ObservationCount = 12 + (index * 11 % 80),
            Confidence = index % 4 == 0 ? "Medium" : "High"
        });
    }

    private static string ResolveInfrastructureAgentProcessName(string infrastructureAgentNoise)
    {
        if (string.IsNullOrWhiteSpace(infrastructureAgentNoise))
        {
            return string.Empty;
        }

        return infrastructureAgentNoise
            .Split(['|', ';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault()
            ?? string.Empty;
    }

    private static string BuildConnectionObservationId(
        string observationKind,
        string sourceId,
        string targetId,
        string discriminator)
        => $"CONN-{SanitizeConnectionObservationIdPart(observationKind)}-{SanitizeConnectionObservationIdPart(sourceId)}-{SanitizeConnectionObservationIdPart(targetId)}-{SanitizeConnectionObservationIdPart(discriminator)}";

    private static string SanitizeConnectionObservationIdPart(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "none";
        }

        var chars = value
            .Where(character => char.IsLetterOrDigit(character))
            .Select(char.ToUpperInvariant)
            .ToArray();
        return chars.Length == 0 ? "none" : new string(chars);
    }

    private static string ResolveServerServicePorts(string role)
        => role switch
        {
            "Domain Controller" => "53;88;135;389;445;636",
            "SQL Server" => "1433;1434",
            "File Server" => "139;445",
            "Web Server" => "80;443",
            "Application Server" => "443;8080",
            "Print Server" => "515;631;9100",
            "Management Server" => "443;5985;5986",
            "Remote Access Server" => "443;500;4500",
            "Jump Host" => "22;3389;5985",
            _ => "443"
        };

    private static string ResolveInfrastructureAgentNoise(string role, int index)
    {
        var agents = new List<string> { "AzureMonitorAgent", "CrowdStrikeFalcon" };
        if (index % 2 == 0)
        {
            agents.Add("DefenderForEndpoint");
        }

        if (role is "SQL Server" or "File Server" or "Management Server")
        {
            agents.Add("BackupAgent");
        }

        return string.Join(';', agents);
    }

    private List<string> BuildServerRolePlan(int serverCount, int officeCount)
    {
        if (serverCount <= 0)
        {
            return new();
        }

        var plan = new List<string>();
        AddServerRoles(plan, "Domain Controller", Math.Max(2, Math.Min(4, 1 + officeCount / 3)));
        AddServerRoles(plan, "Application Server", Math.Max(1, serverCount / 4));
        AddServerRoles(plan, "SQL Server", Math.Max(1, serverCount / 6));
        AddServerRoles(plan, "File Server", Math.Max(1, officeCount / 2));
        AddServerRoles(plan, "Web Server", Math.Max(1, serverCount / 7));
        AddServerRoles(plan, "Print Server", officeCount >= 2 ? 1 : 0);
        AddServerRoles(plan, "Management Server", serverCount >= 8 ? Math.Max(1, serverCount / 12) : 0);
        AddServerRoles(plan, "Remote Access Server", officeCount >= 3 && serverCount >= 12 ? 1 : 0);

        while (plan.Count < serverCount)
        {
            AddServerRoles(plan, "Application Server", 1);
            if (plan.Count < serverCount)
            {
                AddServerRoles(plan, "Web Server", 1);
            }

            if (plan.Count < serverCount)
            {
                AddServerRoles(plan, "SQL Server", 1);
            }
        }

        return InterleaveServerRoles(plan.Take(serverCount).ToList());
    }

    private static void AddServerRoles(List<string> plan, string role, int count)
    {
        for (var i = 0; i < count; i++)
        {
            plan.Add(role);
        }
    }

    private static List<string> InterleaveServerRoles(IReadOnlyList<string> plan)
    {
        var counts = plan
            .GroupBy(role => role, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);
        var order = plan
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var interleaved = new List<string>(plan.Count);

        while (interleaved.Count < plan.Count)
        {
            foreach (var role in order)
            {
                if (!counts.TryGetValue(role, out var remaining) || remaining <= 0)
                {
                    continue;
                }

                interleaved.Add(role);
                counts[role] = remaining - 1;
            }
        }

        return interleaved;
    }

    private static Team? SelectServerOwnerTeam(IReadOnlyList<Team> teams, string role)
    {
        if (teams.Count == 0)
        {
            return null;
        }

        static bool Matches(Team team, params string[] tokens)
            => tokens.Any(token => team.Name.Contains(token, StringComparison.OrdinalIgnoreCase));

        return role switch
        {
            "Domain Controller" => teams.FirstOrDefault(team => Matches(team, "Identity", "Directory"))
                                  ?? teams.FirstOrDefault(team => Matches(team, "Platform", "Infrastructure")),
            "SQL Server" => teams.FirstOrDefault(team => Matches(team, "Data", "Database", "Analytics"))
                            ?? teams.FirstOrDefault(team => Matches(team, "Platform")),
            "Web Server" => teams.FirstOrDefault(team => Matches(team, "Platform", "Engineering", "Digital"))
                            ?? teams.FirstOrDefault(team => Matches(team, "Application")),
            "Application Server" => teams.FirstOrDefault(team => Matches(team, "Application", "Platform", "Engineering"))
                                    ?? teams.FirstOrDefault(team => Matches(team, "Automation")),
            "Management Server" => teams.FirstOrDefault(team => Matches(team, "Infrastructure", "Platform", "Operations"))
                                   ?? teams.FirstOrDefault(team => Matches(team, "Service Desk")),
            "Remote Access Server" => teams.FirstOrDefault(team => Matches(team, "Infrastructure", "Security", "Platform")),
            "File Server" or "Print Server" => teams.FirstOrDefault(team => Matches(team, "Infrastructure", "Service Desk", "Operations")),
            _ => teams.FirstOrDefault()
        };
    }

    private static string ResolveServerEnvironment(string role, int index, int totalCount)
    {
        if (string.Equals(role, "Domain Controller", StringComparison.OrdinalIgnoreCase))
        {
            return "Production";
        }

        if (index >= Math.Max(4, totalCount - 2))
        {
            return "Development";
        }

        if (index >= Math.Max(3, totalCount - 5))
        {
            return "Staging";
        }

        return "Production";
    }

    private List<Office> BuildServerOfficePlan(IReadOnlyList<Office> offices, int serverCount)
    {
        if (offices.Count == 0 || serverCount <= 0)
        {
            return new();
        }

        var weights = offices
            .Select(office => new
            {
                Office = office,
                Weight = office.IsHeadquarters
                    ? 7.0
                    : string.Equals(office.Country, offices[0].Country, StringComparison.OrdinalIgnoreCase)
                        ? 2.5
                        : 1.0
            })
            .ToList();

        var totalWeight = weights.Sum(item => item.Weight);
        var allocations = offices.ToDictionary(office => office.Id, _ => 0, StringComparer.OrdinalIgnoreCase);
        foreach (var item in weights)
        {
            allocations[item.Office.Id] = Math.Max(
                item.Office.IsHeadquarters ? 1 : 0,
                (int)Math.Floor((item.Weight / totalWeight) * serverCount));
        }

        var allocated = allocations.Values.Sum();
        var index = 0;
        while (allocated < serverCount)
        {
            var office = weights[index % weights.Count].Office;
            allocations[office.Id] = allocations[office.Id] + 1;
            allocated++;
            index++;
        }

        while (allocated > serverCount)
        {
            var office = weights
                .OrderBy(item => item.Office.IsHeadquarters ? 1 : 0)
                .ThenByDescending(item => allocations[item.Office.Id])
                .FirstOrDefault(item => allocations[item.Office.Id] > (item.Office.IsHeadquarters ? 1 : 0))
                ?.Office;
            if (office is null)
            {
                break;
            }

            allocations[office.Id] = allocations[office.Id] - 1;
            allocated--;
        }

        return weights
            .OrderByDescending(item => item.Office.IsHeadquarters)
            .ThenByDescending(item => item.Weight)
            .SelectMany(item => Enumerable.Repeat(item.Office, allocations[item.Office.Id]))
            .ToList();
    }

    private static DirectoryOrganizationalUnit CreateExternalDefaultDomainControllersOu(string domain)
        => new()
        {
            Name = "Domain Controllers",
            DistinguishedName = $"OU=Domain Controllers,{BuildNamingContext(domain)}",
            Purpose = "Domain Controllers"
        };

    private static string BuildNamingContext(string domain)
        => string.Join(",", domain
            .Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => $"DC={part}"));

    private void CreateNetworkAssets(
        SyntheticEnterpriseWorld world,
        Company company,
        ScenarioCompanyDefinition definition,
        IReadOnlyList<Office> offices)
    {
        var networkProfiles = new[]
        {
            new NetworkAssetProfile("Switch", "Cisco", "Catalyst 9300", "SW"),
            new NetworkAssetProfile("Router", "Cisco", "ISR 4451", "RTR"),
            new NetworkAssetProfile("Firewall", "Palo Alto", "PA-3410", "FW"),
            new NetworkAssetProfile("Wireless Controller", "Cisco", "Catalyst 9800", "WLC"),
            new NetworkAssetProfile("Access Point", "Aruba", "AP-635", "AP"),
            new NetworkAssetProfile("Load Balancer", "F5", "BIG-IP i2600", "LB")
        };

        foreach (var office in offices)
        {
            for (var i = 0; i < Math.Max(1, definition.NetworkAssetCountPerOffice); i++)
            {
                var profile = networkProfiles[i % networkProfiles.Length];
                world.NetworkAssets.Add(new NetworkAsset
                {
                    Id = _idFactory.Next("NET"),
                    CompanyId = company.Id,
                    AssetType = profile.AssetType,
                    Hostname = BuildNetworkHostname(company.Name, office.City, i + 1, profile.HostPrefix),
                    OfficeId = office.Id,
                    Vendor = profile.Vendor,
                    Model = profile.Model
                });
            }
        }
    }

    private void CreateTelephonyAssets(
        SyntheticEnterpriseWorld world,
        Company company,
        ScenarioCompanyDefinition definition,
        IReadOnlyList<Person> people,
        IReadOnlyList<Office> offices)
    {
        var count = Math.Max(1, definition.TelephonyAssetCountPerOffice * Math.Max(1, offices.Count));
        for (var i = 0; i < count; i++)
        {
            var person = people.Count > 0 ? people[i % people.Count] : null;
            var office = person is not null && !string.IsNullOrWhiteSpace(person.OfficeId)
                ? offices.FirstOrDefault(o => o.Id == person.OfficeId)
                : (offices.Count > 0 ? offices[i % offices.Count] : null);
            var isConferencePhone = i % 5 == 0;
            var officeCity = office?.City ?? "Site";
            var locationCode = BuildLocationCode(officeCity);
            var companyCode = Slug(company.Name);
            var phoneIndex = i + 1;
            var extension = $"{2000 + (phoneIndex % 7000):0000}";
            var conferenceVendors = new[] { "Poly", "Cisco" };
            var deskVendors = new[] { "Cisco", "Poly", "Yealink" };
            var vendor = isConferencePhone
                ? conferenceVendors[_randomSource.Next(0, conferenceVendors.Length)]
                : deskVendors[_randomSource.Next(0, deskVendors.Length)];
            var model = ResolveTelephonyModel(vendor, isConferencePhone);
            var identifierPrefix = isConferencePhone ? "CPH" : "DPH";
            var identifier = $"{identifierPrefix}-{companyCode[..Math.Min(6, companyCode.Length)]}-{locationCode[..Math.Min(6, locationCode.Length)]}-{phoneIndex:000}";
            var displayName = isConferencePhone
                ? $"{officeCity} Conference Phone {phoneIndex:000}"
                : $"{officeCity} Desk Phone {phoneIndex:000}";

            world.TelephonyAssets.Add(new TelephonyAsset
            {
                Id = _idFactory.Next("TEL"),
                CompanyId = company.Id,
                AssetType = isConferencePhone ? "Conference Phone" : "DeskPhone",
                Identifier = identifier.ToUpperInvariant(),
                DisplayName = displayName,
                PhoneNumber = $"+1-555-{_randomSource.Next(200,999)}-{_randomSource.Next(1000,9999)}",
                Extension = extension,
                Vendor = vendor,
                Model = model,
                AssignedPersonId = isConferencePhone ? null : person?.Id,
                AssignedOfficeId = office?.Id
            });
        }
    }

    private void CreateDirectorySitesAndSubnets(
        SyntheticEnterpriseWorld world,
        Company company,
        IReadOnlyList<Office> offices)
    {
        var identityStore = world.IdentityStores.FirstOrDefault(store =>
            string.Equals(store.CompanyId, company.Id, StringComparison.OrdinalIgnoreCase)
            && string.Equals(store.StoreType, "ActiveDirectoryDomain", StringComparison.OrdinalIgnoreCase));
        if (identityStore is null || offices.Count == 0)
        {
            return;
        }

        var companyDevices = world.Devices.Where(device => string.Equals(device.CompanyId, company.Id, StringComparison.OrdinalIgnoreCase)).ToList();
        var companyServers = world.Servers.Where(server => string.Equals(server.CompanyId, company.Id, StringComparison.OrdinalIgnoreCase)).ToList();
        var companyNetworkAssets = world.NetworkAssets.Where(asset => string.Equals(asset.CompanyId, company.Id, StringComparison.OrdinalIgnoreCase)).ToList();
        var companyTelephonyAssets = world.TelephonyAssets.Where(asset => string.Equals(asset.CompanyId, company.Id, StringComparison.OrdinalIgnoreCase)).ToList();
        if (companyDevices.Count == 0 && companyServers.Count == 0 && companyNetworkAssets.Count == 0 && companyTelephonyAssets.Count == 0)
        {
            return;
        }

        var peopleByOffice = world.People
            .Where(person => string.Equals(person.CompanyId, company.Id, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(person.OfficeId))
            .GroupBy(person => person.OfficeId!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);

        var officeSites = CreatePhysicalOfficeSites(world, company, identityStore, offices, peopleByOffice);
        if (officeSites.Count == 0)
        {
            return;
        }

        PromoteCloudServerPlacement(world, company.Id, offices);
        companyServers = world.Servers.Where(server => string.Equals(server.CompanyId, company.Id, StringComparison.OrdinalIgnoreCase)).ToList();

        var regionalHubOffices = BuildRegionalHubOfficeMap(offices, peopleByOffice);
        var cloudSites = CreateCloudSites(world, company, identityStore, companyServers);
        CreateSiteLinks(world, company, identityStore, officeSites.Values.ToList(), cloudSites);

        var onPremAllocator = new SubnetAllocator(CreateOnPremPool(company.Id));
        var cloudAllocator = new SubnetAllocator(CreateCloudPool(company.Id));

        var subnetsById = new Dictionary<string, NetworkSubnet>(StringComparer.OrdinalIgnoreCase);
        var officeSubnetPlans = BuildOfficeSubnetPlans(
            world,
            company,
            identityStore,
            offices,
            officeSites,
            companyDevices,
            companyNetworkAssets,
            companyTelephonyAssets,
            onPremAllocator,
            subnetsById);
        var serverSubnetPlans = BuildServerSubnetPlans(
            world,
            company,
            identityStore,
            companyServers,
            offices,
            officeSites,
            cloudSites,
            regionalHubOffices,
            onPremAllocator,
            cloudAllocator,
            subnetsById);

        AssignDeviceNetworkPlacement(world, company.Id, officeSubnetPlans, officeSites);
        AssignNetworkAssetPlacement(world, company.Id, officeSubnetPlans, officeSites);
        AssignTelephonyPlacement(world, company.Id, officeSubnetPlans, officeSites);
        AssignServerNetworkPlacement(world, company.Id, offices, serverSubnetPlans, regionalHubOffices);
    }

    private Dictionary<string, ActiveDirectorySite> CreatePhysicalOfficeSites(
        SyntheticEnterpriseWorld world,
        Company company,
        IdentityStore identityStore,
        IReadOnlyList<Office> offices,
        IReadOnlyDictionary<string, int> peopleByOffice)
    {
        var sites = new Dictionary<string, ActiveDirectorySite>(StringComparer.OrdinalIgnoreCase);
        foreach (var office in offices)
        {
            var site = new ActiveDirectorySite
            {
                Id = _idFactory.Next("ADS"),
                CompanyId = company.Id,
                IdentityStoreId = identityStore.Id,
                Name = BuildPhysicalSiteName(office),
                SiteType = "PhysicalOffice",
                SiteRole = office.IsHeadquarters || IsRegionalHubOffice(office, offices, peopleByOffice) ? "Hub" : "Spoke",
                OfficeId = office.Id,
                Region = office.Region,
                Country = office.Country,
                City = office.City,
                IsPrimaryHub = office.IsHeadquarters
            };

            world.ActiveDirectorySites.Add(site);
            sites[office.Id] = site;
        }

        return sites;
    }

    private List<ActiveDirectorySite> CreateCloudSites(
        SyntheticEnterpriseWorld world,
        Company company,
        IdentityStore identityStore,
        IReadOnlyList<ServerAsset> servers)
    {
        var cloudSites = new List<ActiveDirectorySite>();
        foreach (var footprint in servers
                     .Where(server => string.Equals(server.HostingLocationType, "Cloud", StringComparison.OrdinalIgnoreCase)
                                      && !string.IsNullOrWhiteSpace(server.CloudProvider)
                                      && !string.IsNullOrWhiteSpace(server.CloudRegion))
                     .GroupBy(server => $"{server.CloudProvider}|{server.CloudRegion}", StringComparer.OrdinalIgnoreCase))
        {
            var sample = footprint.First();
            var office = servers
                .Where(server => string.Equals(server.HostingLocationType, "Cloud", StringComparison.OrdinalIgnoreCase)
                                 && string.Equals(server.CloudProvider, sample.CloudProvider, StringComparison.OrdinalIgnoreCase)
                                 && string.Equals(server.CloudRegion, sample.CloudRegion, StringComparison.OrdinalIgnoreCase))
                .Select(server => server.OfficeId)
                .FirstOrDefault();
            var site = new ActiveDirectorySite
            {
                Id = _idFactory.Next("ADS"),
                CompanyId = company.Id,
                IdentityStoreId = identityStore.Id,
                Name = BuildCloudSiteName(sample.CloudProvider!, sample.CloudRegion!),
                SiteType = "CloudRegion",
                SiteRole = "Hub",
                OfficeId = office,
                Region = sample.CloudRegion!,
                Country = string.Empty,
                City = sample.CloudRegion!,
                CloudProvider = sample.CloudProvider,
                CloudRegion = sample.CloudRegion,
                IsPrimaryHub = false
            };

            world.ActiveDirectorySites.Add(site);
            cloudSites.Add(site);
        }

        return cloudSites;
    }

    private void CreateSiteLinks(
        SyntheticEnterpriseWorld world,
        Company company,
        IdentityStore identityStore,
        IReadOnlyList<ActiveDirectorySite> officeSites,
        IReadOnlyList<ActiveDirectorySite> cloudSites)
    {
        var sites = officeSites.Concat(cloudSites).ToList();
        if (sites.Count <= 1)
        {
            return;
        }

        var topologyStyle = ResolveSiteTopologyStyle(sites.Count);
        if (string.Equals(topologyStyle, "FullMesh", StringComparison.OrdinalIgnoreCase))
        {
            var link = new ActiveDirectorySiteLink
            {
                Id = _idFactory.Next("ADL"),
                CompanyId = company.Id,
                IdentityStoreId = identityStore.Id,
                Name = $"{BuildDirectoryCode(company.PrimaryDomain)}-DEFAULT-IP-LINK",
                TopologyStyle = "FullMesh",
                Transport = "IP",
                Cost = 100,
                ReplicationIntervalMinutes = 180
            };
            world.ActiveDirectorySiteLinks.Add(link);

            for (var i = 0; i < sites.Count; i++)
            {
                world.ActiveDirectorySiteLinkMemberships.Add(new ActiveDirectorySiteLinkMembership
                {
                    Id = _idFactory.Next("SLM"),
                    SiteLinkId = link.Id,
                    SiteId = sites[i].Id,
                    MemberOrder = i + 1
                });
            }

            return;
        }

        var orderedSites = sites
            .OrderByDescending(site => site.IsPrimaryHub)
            .ThenBy(site => site.SiteType, StringComparer.OrdinalIgnoreCase)
            .ThenBy(site => site.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (string.Equals(topologyStyle, "HubAndSpoke", StringComparison.OrdinalIgnoreCase))
        {
            var hub = orderedSites.First();
            foreach (var spoke in orderedSites.Skip(1))
            {
                var link = new ActiveDirectorySiteLink
                {
                    Id = _idFactory.Next("ADL"),
                    CompanyId = company.Id,
                    IdentityStoreId = identityStore.Id,
                    Name = $"{hub.Name}-{spoke.Name}-IPLINK",
                    TopologyStyle = "HubAndSpoke",
                    Transport = "IP",
                    Cost = 100,
                    ReplicationIntervalMinutes = 180
                };
                world.ActiveDirectorySiteLinks.Add(link);
                world.ActiveDirectorySiteLinkMemberships.Add(new ActiveDirectorySiteLinkMembership
                {
                    Id = _idFactory.Next("SLM"),
                    SiteLinkId = link.Id,
                    SiteId = hub.Id,
                    MemberOrder = 1
                });
                world.ActiveDirectorySiteLinkMemberships.Add(new ActiveDirectorySiteLinkMembership
                {
                    Id = _idFactory.Next("SLM"),
                    SiteLinkId = link.Id,
                    SiteId = spoke.Id,
                    MemberOrder = 2
                });
            }

            return;
        }

        for (var i = 0; i < orderedSites.Count - 1; i++)
        {
            var source = orderedSites[i];
            var target = orderedSites[i + 1];
            var link = new ActiveDirectorySiteLink
            {
                Id = _idFactory.Next("ADL"),
                CompanyId = company.Id,
                IdentityStoreId = identityStore.Id,
                Name = $"{source.Name}-{target.Name}-LEGACY",
                TopologyStyle = "LegacyChain",
                Transport = "IP",
                Cost = 150,
                ReplicationIntervalMinutes = 180
            };
            world.ActiveDirectorySiteLinks.Add(link);
            world.ActiveDirectorySiteLinkMemberships.Add(new ActiveDirectorySiteLinkMembership
            {
                Id = _idFactory.Next("SLM"),
                SiteLinkId = link.Id,
                SiteId = source.Id,
                MemberOrder = 1
            });
            world.ActiveDirectorySiteLinkMemberships.Add(new ActiveDirectorySiteLinkMembership
            {
                Id = _idFactory.Next("SLM"),
                SiteLinkId = link.Id,
                SiteId = target.Id,
                MemberOrder = 2
            });
        }
    }

    private Dictionary<string, OfficeSubnetPlan> BuildOfficeSubnetPlans(
        SyntheticEnterpriseWorld world,
        Company company,
        IdentityStore identityStore,
        IReadOnlyList<Office> offices,
        IReadOnlyDictionary<string, ActiveDirectorySite> officeSites,
        IReadOnlyList<ManagedDevice> devices,
        IReadOnlyList<NetworkAsset> networkAssets,
        IReadOnlyList<TelephonyAsset> telephonyAssets,
        SubnetAllocator allocator,
        IDictionary<string, NetworkSubnet> subnetsById)
    {
        var plans = new Dictionary<string, OfficeSubnetPlan>(StringComparer.OrdinalIgnoreCase);
        foreach (var office in offices)
        {
            if (!officeSites.TryGetValue(office.Id, out var site))
            {
                continue;
            }

            var officeDevices = devices.Where(device => string.Equals(device.AssignedOfficeId, office.Id, StringComparison.OrdinalIgnoreCase)).ToList();
            var standardWorkstations = officeDevices.Count(device => string.Equals(device.DeviceType, "Workstation", StringComparison.OrdinalIgnoreCase));
            var paws = officeDevices.Count(device => string.Equals(device.DeviceType, "PrivilegedAccessWorkstation", StringComparison.OrdinalIgnoreCase));
            var networkCount = networkAssets.Count(asset => string.Equals(asset.OfficeId, office.Id, StringComparison.OrdinalIgnoreCase));
            var voiceCount = telephonyAssets.Count(asset => string.Equals(asset.AssignedOfficeId, office.Id, StringComparison.OrdinalIgnoreCase));

            var workstationSubnets = new List<SubnetAllocationPlan>();
            var workstationSegments = Math.Max(1, (int)Math.Ceiling(Math.Max(1, standardWorkstations) / 180.0));
            for (var i = 0; i < workstationSegments; i++)
            {
                var building = (i / 6) + 1;
                var floor = (i % 6) + 1;
                var subnet = CreateSubnet(
                    allocator,
                    company,
                    identityStore,
                    site,
                    office,
                    name: $"{BuildLocationCode(office.City).ToUpperInvariant()}-B{building}-F{floor}-WS",
                    subnetType: "Workstation",
                    locationType: "Office",
                    buildingLabel: $"Building {building}",
                    floorLabel: $"Floor {floor}",
                    segmentLabel: $"B{building}-F{floor}",
                    vlanId: $"{100 + i:000}");
                world.NetworkSubnets.Add(subnet);
                subnetsById[subnet.Id] = subnet;
                workstationSubnets.Add(new SubnetAllocationPlan(subnet));
            }

            var pawSubnet = paws > 0
                ? new SubnetAllocationPlan(CreateAndRegisterSubnet(
                    world,
                    subnetsById,
                    allocator,
                    company,
                    identityStore,
                    site,
                    office,
                    $"{BuildLocationCode(office.City).ToUpperInvariant()}-PAW",
                    "PrivilegedWorkstation",
                    "Office",
                    "Admin Zone",
                    null,
                    "PAW",
                    "190"))
                : null;

            var networkSubnet = new SubnetAllocationPlan(CreateAndRegisterSubnet(
                world,
                subnetsById,
                allocator,
                company,
                identityStore,
                site,
                office,
                $"{BuildLocationCode(office.City).ToUpperInvariant()}-NETMGMT",
                "NetworkManagement",
                "Office",
                null,
                null,
                "NetworkMgmt",
                "210"));

            var voiceSubnets = Enumerable.Range(0, Math.Max(1, (int)Math.Ceiling(Math.Max(1, voiceCount) / 180.0)))
                .Select(index =>
                {
                    var subnet = CreateAndRegisterSubnet(
                        world,
                        subnetsById,
                        allocator,
                        company,
                        identityStore,
                        site,
                        office,
                        index == 0
                            ? $"{BuildLocationCode(office.City).ToUpperInvariant()}-VOICE"
                            : $"{BuildLocationCode(office.City).ToUpperInvariant()}-VOICE-{index + 1:00}",
                        "Voice",
                        "Office",
                        null,
                        null,
                        index == 0 ? "Voice" : $"Voice-{index + 1:00}",
                        $"{220 + index:000}");
                    return new SubnetAllocationPlan(subnet);
                })
                .ToList();

            plans[office.Id] = new OfficeSubnetPlan(
                site,
                workstationSubnets,
                pawSubnet,
                networkSubnet,
                voiceSubnets,
                networkCount,
                voiceCount);
        }

        return plans;
    }

    private Dictionary<string, List<SubnetAllocationPlan>> BuildServerSubnetPlans(
        SyntheticEnterpriseWorld world,
        Company company,
        IdentityStore identityStore,
        IReadOnlyList<ServerAsset> servers,
        IReadOnlyList<Office> offices,
        IReadOnlyDictionary<string, ActiveDirectorySite> officeSites,
        IReadOnlyList<ActiveDirectorySite> cloudSites,
        IReadOnlyDictionary<string, Office> regionalHubOffices,
        SubnetAllocator onPremAllocator,
        SubnetAllocator cloudAllocator,
        IDictionary<string, NetworkSubnet> subnetsById)
    {
        var cloudSitesByKey = cloudSites.ToDictionary(
            site => $"{site.CloudProvider}|{site.CloudRegion}",
            site => site,
            StringComparer.OrdinalIgnoreCase);

        var plans = new Dictionary<string, List<SubnetAllocationPlan>>(StringComparer.OrdinalIgnoreCase);
        foreach (var server in servers)
        {
            var office = offices.FirstOrDefault(candidate => string.Equals(candidate.Id, server.OfficeId, StringComparison.OrdinalIgnoreCase))
                        ?? regionalHubOffices.Values.FirstOrDefault();
            var regionKey = ResolveRegionalKey(office);
            if (!plans.ContainsKey(regionKey))
            {
                plans[regionKey] = new List<SubnetAllocationPlan>();
            }
        }

        foreach (var group in servers.GroupBy(server =>
                 string.Equals(server.HostingLocationType, "Cloud", StringComparison.OrdinalIgnoreCase)
                     ? $"Cloud|{server.CloudProvider}|{server.CloudRegion}|{server.Environment}"
                     : $"OnPrem|{ResolveRegionalKey(offices.FirstOrDefault(candidate => string.Equals(candidate.Id, server.OfficeId, StringComparison.OrdinalIgnoreCase)) ?? regionalHubOffices.Values.First())}|{server.Environment}",
                 StringComparer.OrdinalIgnoreCase))
        {
            var sample = group.First();
            var isCloud = string.Equals(sample.HostingLocationType, "Cloud", StringComparison.OrdinalIgnoreCase);
            var subnetCount = Math.Max(1, (int)Math.Ceiling(group.Count() / 220.0));

            if (isCloud)
            {
                if (!cloudSitesByKey.TryGetValue($"{sample.CloudProvider}|{sample.CloudRegion}", out var site))
                {
                    continue;
                }

                var cloudOffice = offices.FirstOrDefault(candidate => string.Equals(candidate.Id, site.OfficeId, StringComparison.OrdinalIgnoreCase));
                plans[$"{sample.HostingLocationType}|{sample.CloudProvider}|{sample.CloudRegion}|{sample.Environment}"] =
                    Enumerable.Range(0, subnetCount)
                        .Select(index =>
                        {
                            var subnet = CreateAndRegisterSubnet(
                                world,
                                subnetsById,
                                cloudAllocator,
                                company,
                                identityStore,
                                site,
                                cloudOffice,
                                subnetCount == 1
                                    ? $"{BuildCloudSiteName(sample.CloudProvider!, sample.CloudRegion!)}-{sample.Environment.ToUpperInvariant()}"
                                    : $"{BuildCloudSiteName(sample.CloudProvider!, sample.CloudRegion!)}-{sample.Environment.ToUpperInvariant()}-{index + 1:00}",
                                "ServerCloud",
                                "CloudRegion",
                                null,
                                null,
                                subnetCount == 1
                                    ? sample.Environment
                                    : $"{sample.Environment}-{index + 1:00}",
                                $"{230 + ((world.ActiveDirectorySites.Count + index) % 20):000}",
                                sample.CloudProvider,
                                sample.CloudRegion);
                            return new SubnetAllocationPlan(subnet);
                        })
                        .ToList();
            }
            else
            {
                var office = offices.FirstOrDefault(candidate => string.Equals(candidate.Id, sample.OfficeId, StringComparison.OrdinalIgnoreCase))
                            ?? regionalHubOffices.Values.First();
                var site = officeSites[office.Id];
                plans[$"OnPrem|{ResolveRegionalKey(office)}|{sample.Environment}"] =
                    Enumerable.Range(0, subnetCount)
                        .Select(index =>
                        {
                            var subnet = CreateAndRegisterSubnet(
                                world,
                                subnetsById,
                                onPremAllocator,
                                company,
                                identityStore,
                                site,
                                office,
                                subnetCount == 1
                                    ? $"{BuildLocationCode(office.City).ToUpperInvariant()}-SRV-{sample.Environment.ToUpperInvariant()}"
                                    : $"{BuildLocationCode(office.City).ToUpperInvariant()}-SRV-{sample.Environment.ToUpperInvariant()}-{index + 1:00}",
                                "ServerOnPrem",
                                "Office",
                                null,
                                null,
                                subnetCount == 1
                                    ? sample.Environment
                                    : $"{sample.Environment}-{index + 1:00}",
                                $"{300 + ((world.ActiveDirectorySites.Count + index) % 50):000}");
                            return new SubnetAllocationPlan(subnet);
                        })
                        .ToList();
            }
        }

        return plans;
    }

    private void AssignDeviceNetworkPlacement(
        SyntheticEnterpriseWorld world,
        string companyId,
        IReadOnlyDictionary<string, OfficeSubnetPlan> officeSubnetPlans,
        IReadOnlyDictionary<string, ActiveDirectorySite> officeSites)
    {
        for (var i = 0; i < world.Devices.Count; i++)
        {
            var device = world.Devices[i];
            if (!string.Equals(device.CompanyId, companyId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            if (string.IsNullOrWhiteSpace(device.AssignedOfficeId)
                || !officeSubnetPlans.TryGetValue(device.AssignedOfficeId, out var plan)
                || !officeSites.TryGetValue(device.AssignedOfficeId, out var site))
            {
                continue;
            }

            var subnet = string.Equals(device.DeviceType, "PrivilegedAccessWorkstation", StringComparison.OrdinalIgnoreCase) && plan.PrivilegedAccessWorkstationSubnet is not null
                ? plan.PrivilegedAccessWorkstationSubnet
                : plan.WorkstationSubnets[FindLeastAllocatedSubnetIndex(plan.WorkstationSubnets)];
            world.Devices[i] = device with
            {
                ActiveDirectorySiteId = site.Id,
                NetworkSubnetId = subnet.Subnet.Id,
                IpAddress = subnet.NextHostAddress()
            };
        }
    }

    private void AssignNetworkAssetPlacement(
        SyntheticEnterpriseWorld world,
        string companyId,
        IReadOnlyDictionary<string, OfficeSubnetPlan> officeSubnetPlans,
        IReadOnlyDictionary<string, ActiveDirectorySite> officeSites)
    {
        for (var i = 0; i < world.NetworkAssets.Count; i++)
        {
            var asset = world.NetworkAssets[i];
            if (!string.Equals(asset.CompanyId, companyId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            if (string.IsNullOrWhiteSpace(asset.OfficeId)
                || !officeSubnetPlans.TryGetValue(asset.OfficeId, out var plan)
                || !officeSites.TryGetValue(asset.OfficeId, out var site))
            {
                continue;
            }

            world.NetworkAssets[i] = asset with
            {
                ActiveDirectorySiteId = site.Id,
                NetworkSubnetId = plan.NetworkManagementSubnet.Subnet.Id,
                IpAddress = plan.NetworkManagementSubnet.NextHostAddress()
            };
        }
    }

    private void AssignTelephonyPlacement(
        SyntheticEnterpriseWorld world,
        string companyId,
        IReadOnlyDictionary<string, OfficeSubnetPlan> officeSubnetPlans,
        IReadOnlyDictionary<string, ActiveDirectorySite> officeSites)
    {
        for (var i = 0; i < world.TelephonyAssets.Count; i++)
        {
            var asset = world.TelephonyAssets[i];
            if (!string.Equals(asset.CompanyId, companyId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            if (string.IsNullOrWhiteSpace(asset.AssignedOfficeId)
                || !officeSubnetPlans.TryGetValue(asset.AssignedOfficeId, out var plan)
                || !officeSites.TryGetValue(asset.AssignedOfficeId, out var site))
            {
                continue;
            }

            var subnet = plan.VoiceSubnets[FindLeastAllocatedSubnetIndex(plan.VoiceSubnets)];
            world.TelephonyAssets[i] = asset with
            {
                ActiveDirectorySiteId = site.Id,
                NetworkSubnetId = subnet.Subnet.Id,
                IpAddress = subnet.NextHostAddress()
            };
        }
    }

    private void AssignServerNetworkPlacement(
        SyntheticEnterpriseWorld world,
        string companyId,
        IReadOnlyList<Office> offices,
        IReadOnlyDictionary<string, List<SubnetAllocationPlan>> serverSubnetPlans,
        IReadOnlyDictionary<string, Office> regionalHubOffices)
    {
        var officesById = offices.ToDictionary(office => office.Id, StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < world.Servers.Count; i++)
        {
            var server = world.Servers[i];
            if (!string.Equals(server.CompanyId, companyId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            if (string.Equals(server.HostingLocationType, "Cloud", StringComparison.OrdinalIgnoreCase))
            {
                var key = $"{server.HostingLocationType}|{server.CloudProvider}|{server.CloudRegion}|{server.Environment}";
                if (!serverSubnetPlans.TryGetValue(key, out var subnets))
                {
                    continue;
                }

                var subnet = subnets[FindLeastAllocatedSubnetIndex(subnets)];
                world.Servers[i] = server with
                {
                    ActiveDirectorySiteId = subnet.Subnet.ActiveDirectorySiteId,
                    NetworkSubnetId = subnet.Subnet.Id,
                    IpAddress = subnet.NextHostAddress()
                };
            }
            else
            {
                var currentOffice = officesById.TryGetValue(server.OfficeId, out var resolvedOffice)
                    ? resolvedOffice
                    : regionalHubOffices.Values.First();
                var office = regionalHubOffices.TryGetValue(ResolveRegionalKey(currentOffice), out var regionalOffice)
                    ? regionalOffice
                    : currentOffice;
                var key = $"OnPrem|{ResolveRegionalKey(office)}|{server.Environment}";
                if (!serverSubnetPlans.TryGetValue(key, out var subnets))
                {
                    continue;
                }

                var subnet = subnets[FindLeastAllocatedSubnetIndex(subnets)];
                world.Servers[i] = server with
                {
                    OfficeId = office.Id,
                    ActiveDirectorySiteId = subnet.Subnet.ActiveDirectorySiteId,
                    NetworkSubnetId = subnet.Subnet.Id,
                    IpAddress = subnet.NextHostAddress()
                };
            }
        }
    }

    private void PromoteCloudServerPlacement(
        SyntheticEnterpriseWorld world,
        string companyId,
        IReadOnlyList<Office> offices)
    {
        var companyIndexes = world.Servers
            .Select((server, index) => (Server: server, Index: index))
            .Where(entry => string.Equals(entry.Server.CompanyId, companyId, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (companyIndexes.Count < 10)
        {
            return;
        }

        var eligibleIndexes = companyIndexes
            .Where(entry =>
                ((entry.Server.ServerRole is "Application Server" or "Web Server" or "SQL Server" or "Management Server")
                 && !string.Equals(entry.Server.Environment, "Production", StringComparison.OrdinalIgnoreCase))
                || entry.Server.ServerRole is "Application Server" or "Web Server")
            .Select(entry => entry.Index)
            .Distinct()
            .ToList();
        if (eligibleIndexes.Count == 0)
        {
            return;
        }

        var targetCount = Math.Max(1, (int)Math.Round(eligibleIndexes.Count * 0.25, MidpointRounding.AwayFromZero));
        foreach (var index in eligibleIndexes.Take(targetCount))
        {
            var server = world.Servers[index];
            var office = offices.FirstOrDefault(candidate => string.Equals(candidate.Id, server.OfficeId, StringComparison.OrdinalIgnoreCase));
            var provider = "Azure";
            var cloudRegion = ResolveCloudRegion(provider, office);
            world.Servers[index] = server with
            {
                HostingLocationType = "Cloud",
                CloudProvider = provider,
                CloudRegion = cloudRegion
            };
        }
    }

    private static bool IsRegionalHubOffice(
        Office office,
        IReadOnlyList<Office> offices,
        IReadOnlyDictionary<string, int> peopleByOffice)
    {
        var regionalPeers = offices.Where(candidate => string.Equals(candidate.Region, office.Region, StringComparison.OrdinalIgnoreCase)).ToList();
        if (regionalPeers.Count <= 1)
        {
            return true;
        }

        var maxPopulation = regionalPeers.Max(candidate => peopleByOffice.TryGetValue(candidate.Id, out var count) ? count : 0);
        return peopleByOffice.TryGetValue(office.Id, out var officeCount) && officeCount == maxPopulation;
    }

    private static Dictionary<string, Office> BuildRegionalHubOfficeMap(
        IReadOnlyList<Office> offices,
        IReadOnlyDictionary<string, int> peopleByOffice)
    {
        return offices
            .GroupBy(ResolveRegionalKey, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => group
                    .OrderByDescending(office => office.IsHeadquarters)
                    .ThenByDescending(office => peopleByOffice.TryGetValue(office.Id, out var count) ? count : 0)
                    .ThenBy(office => office.Name, StringComparer.OrdinalIgnoreCase)
                    .First(),
                StringComparer.OrdinalIgnoreCase);
    }

    private NetworkSubnet CreateSubnet(
        SubnetAllocator allocator,
        Company company,
        IdentityStore identityStore,
        ActiveDirectorySite site,
        Office? office,
        string name,
        string subnetType,
        string locationType,
        string? buildingLabel,
        string? floorLabel,
        string? segmentLabel,
        string? vlanId,
        string? cloudProvider = null,
        string? cloudRegion = null)
    {
        var cidr = allocator.NextCidr();
        var network = IPv4Cidr.Parse(cidr);
        return new NetworkSubnet
        {
            Id = _idFactory.Next("SUB"),
            CompanyId = company.Id,
            IdentityStoreId = identityStore.Id,
            ActiveDirectorySiteId = site.Id,
            Name = name,
            AddressCidr = cidr,
            GatewayAddress = network.Address(1),
            UsableStartAddress = network.Address(10),
            UsableEndAddress = network.Address(249),
            SubnetType = subnetType,
            LocationType = locationType,
            OfficeId = office?.Id,
            Region = office?.Region ?? site.Region,
            Country = office?.Country ?? site.Country,
            City = office?.City ?? site.City,
            CloudProvider = cloudProvider,
            CloudRegion = cloudRegion,
            BuildingLabel = buildingLabel,
            FloorLabel = floorLabel,
            SegmentLabel = segmentLabel,
            VlanId = vlanId,
            IsDhcpScope = !string.Equals(subnetType, "ServerOnPrem", StringComparison.OrdinalIgnoreCase)
                          && !string.Equals(subnetType, "ServerCloud", StringComparison.OrdinalIgnoreCase)
        };
    }

    private NetworkSubnet CreateAndRegisterSubnet(
        SyntheticEnterpriseWorld world,
        IDictionary<string, NetworkSubnet> subnetsById,
        SubnetAllocator allocator,
        Company company,
        IdentityStore identityStore,
        ActiveDirectorySite site,
        Office? office,
        string name,
        string subnetType,
        string locationType,
        string? buildingLabel,
        string? floorLabel,
        string? segmentLabel,
        string? vlanId,
        string? cloudProvider = null,
        string? cloudRegion = null)
    {
        var subnet = CreateSubnet(
            allocator,
            company,
            identityStore,
            site,
            office,
            name,
            subnetType,
            locationType,
            buildingLabel,
            floorLabel,
            segmentLabel,
            vlanId,
            cloudProvider,
            cloudRegion);
        world.NetworkSubnets.Add(subnet);
        subnetsById[subnet.Id] = subnet;
        return subnet;
    }

    private static int FindLeastAllocatedSubnetIndex(IReadOnlyList<SubnetAllocationPlan> subnets)
    {
        var bestIndex = 0;
        var bestAllocated = int.MaxValue;
        for (var i = 0; i < subnets.Count; i++)
        {
            if (subnets[i].AllocatedHostCount < bestAllocated)
            {
                bestAllocated = subnets[i].AllocatedHostCount;
                bestIndex = i;
            }
        }

        return bestIndex;
    }

    private static string ResolveSiteTopologyStyle(int siteCount)
    {
        if (siteCount <= 3)
        {
            return "FullMesh";
        }

        if (siteCount <= 6)
        {
            return "HubAndSpoke";
        }

        return "LegacyChain";
    }

    private static string ResolveRegionalKey(Office? office)
        => office is null
            ? "Global"
            : !string.IsNullOrWhiteSpace(office.Region)
                ? office.Region
                : office.Country;

    private static string ResolveCloudRegion(string provider, Office? office)
    {
        var country = office?.Country ?? string.Empty;
        if (!string.Equals(provider, "Azure", StringComparison.OrdinalIgnoreCase))
        {
            return country switch
            {
                "Canada" => "ca-central-1",
                "United Kingdom" => "eu-west-2",
                "Germany" => "eu-central-1",
                "France" => "eu-west-3",
                "India" => "ap-south-1",
                "Japan" => "ap-northeast-1",
                "Brazil" => "sa-east-1",
                _ => "us-east-2"
            };
        }

        return country switch
        {
            "Canada" => "canadacentral",
            "Mexico" => "mexicocentral",
            "United Kingdom" => "uksouth",
            "Germany" => "germanywestcentral",
            "France" => "francecentral",
            "India" => "centralindia",
            "Japan" => "japaneast",
            "Brazil" => "brazilsouth",
            _ when office?.StateOrProvince.Contains("California", StringComparison.OrdinalIgnoreCase) == true => "westus2",
            _ when office?.StateOrProvince.Contains("Washington", StringComparison.OrdinalIgnoreCase) == true => "westus2",
            _ when office?.StateOrProvince.Contains("Texas", StringComparison.OrdinalIgnoreCase) == true => "southcentralus",
            _ => "eastus2"
        };
    }

    private static string BuildPhysicalSiteName(Office office)
    {
        var countryCode = ResolveCountryCode(office.Country);
        var locationCode = BuildLocationCode(office.City).ToUpperInvariant();
        return office.IsHeadquarters
            ? $"{countryCode}-{locationCode}-HQ"
            : $"{countryCode}-{locationCode}";
    }

    private static string BuildCloudSiteName(string provider, string cloudRegion)
        => $"{provider[..Math.Min(2, provider.Length)].ToUpperInvariant()}-{cloudRegion.Replace(" ", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal).ToUpperInvariant()}";

    private static string ResolveCountryCode(string country)
        => country switch
        {
            "United States" => "US",
            "Canada" => "CA",
            "Mexico" => "MX",
            "United Kingdom" => "UK",
            "Germany" => "DE",
            "France" => "FR",
            "India" => "IN",
            "Japan" => "JP",
            "Brazil" => "BR",
            _ => new string(country.Where(char.IsLetter).Take(2).ToArray()).ToUpperInvariant()
        };

    private static string BuildDirectoryCode(string primaryDomain)
        => primaryDomain.Split('.', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToUpperInvariant() ?? "CORP";

    private static IPv4Pool CreateOnPremPool(string companyId)
    {
        var secondStart = 10 + StableHash.GetIndex(
            "infrastructure.network.on-prem-ipv4-pool",
            120,
            companyId.ToUpperInvariant());
        return new IPv4Pool(10, secondStart, 255);
    }

    private static IPv4Pool CreateCloudPool(string companyId)
    {
        var secondStart = 16 + StableHash.GetIndex(
            "infrastructure.network.cloud-ipv4-pool",
            8,
            companyId.ToUpperInvariant());
        return new IPv4Pool(172, secondStart, 31);
    }

    private void CreateSoftwareInstallations(SyntheticEnterpriseWorld world, Company company)
    {
        var companySoftware = world.SoftwarePackages.ToList();
        var devices = world.Devices.Where(d => d.CompanyId == company.Id).ToList();
        var servers = world.Servers.Where(s => s.CompanyId == company.Id).ToList();
        var crowdStrikeFalcon = companySoftware.FirstOrDefault(s => string.Equals(s.Name, "CrowdStrike Falcon", StringComparison.OrdinalIgnoreCase));
        var universalDeviceSecuritySoftware = companySoftware
            .Where(IsUniversalEndpointSecuritySoftware)
            .ToList();
        var universalServerSecuritySoftware = companySoftware
            .Where(IsUniversalServerSecuritySoftware)
            .ToList();

        var workstationDefaults = companySoftware
            .Where(s => s.Category is "Productivity" or "Collaboration" or "Browser" or "Security" or "VPN" or "Utility"
                        && !ManagementAgentCatalog.IsKnownDeploymentAgent(s))
            .ToList();

        var serverDefaults = companySoftware
            .Where(s => s.Category is "Database" or "Web" or "Backup" or "Security" or "Virtualization" or "Utility"
                        && !ManagementAgentCatalog.IsKnownDeploymentAgent(s))
            .ToList();

        foreach (var device in devices)
        {
            foreach (var software in universalDeviceSecuritySoftware)
            {
                AddDeviceSoftwareInstallation(world, device.Id, software.Id);
            }

            if (crowdStrikeFalcon is not null)
            {
                AddDeviceSoftwareInstallation(world, device.Id, crowdStrikeFalcon.Id);
            }

            foreach (var software in workstationDefaults.Take(5 + _randomSource.Next(0, 3)))
            {
                AddDeviceSoftwareInstallation(world, device.Id, software.Id);
            }

            if (device.Model.Contains("MacBook", StringComparison.OrdinalIgnoreCase))
            {
                var vscode = companySoftware.FirstOrDefault(s => s.Name == "Visual Studio Code");
                if (vscode is not null)
                {
                    AddDeviceSoftwareInstallation(world, device.Id, vscode.Id);
                }
            }
        }

        foreach (var server in servers)
        {
            foreach (var software in universalServerSecuritySoftware)
            {
                AddServerSoftwareInstallation(world, server.Id, software.Id);
            }

            if (crowdStrikeFalcon is not null)
            {
                AddServerSoftwareInstallation(world, server.Id, crowdStrikeFalcon.Id);
            }

            foreach (var software in serverDefaults.Take(3 + _randomSource.Next(0, 2)))
            {
                AddServerSoftwareInstallation(world, server.Id, software.Id);
            }
        }
    }

    private void AddDeviceSoftwareInstallation(SyntheticEnterpriseWorld world, string deviceId, string softwareId)
    {
        if (_deviceInstallIndex.Contains(world.DeviceSoftwareInstallations, InstallKey(deviceId, softwareId)))
        {
            return;
        }

        _deviceInstallIndex.Add(world.DeviceSoftwareInstallations, new DeviceSoftwareInstallation
        {
            Id = _idFactory.Next("DSW"),
            DeviceId = deviceId,
            SoftwareId = softwareId
        });
    }

    private void AddServerSoftwareInstallation(SyntheticEnterpriseWorld world, string serverId, string softwareId)
    {
        if (_serverInstallIndex.Contains(world.ServerSoftwareInstallations, InstallKey(serverId, softwareId)))
        {
            return;
        }

        _serverInstallIndex.Add(world.ServerSoftwareInstallations, new ServerSoftwareInstallation
        {
            Id = _idFactory.Next("SSW"),
            ServerId = serverId,
            SoftwareId = softwareId
        });
    }

    private static bool IsUniversalEndpointSecuritySoftware(SoftwarePackage software)
    {
        var name = software.Name ?? string.Empty;
        return name.Contains("CrowdStrike", StringComparison.OrdinalIgnoreCase)
               || name.Contains("SentinelOne", StringComparison.OrdinalIgnoreCase)
               || name.Contains("Defender for Endpoint", StringComparison.OrdinalIgnoreCase)
               || name.Contains("Qualys Cloud Agent", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsUniversalServerSecuritySoftware(SoftwarePackage software)
    {
        var name = software.Name ?? string.Empty;
        return IsUniversalEndpointSecuritySoftware(software)
               || name.Contains("Windows Server Backup", StringComparison.OrdinalIgnoreCase)
               || name.Contains("VMware Tools", StringComparison.OrdinalIgnoreCase);
    }

    private void CreateAdministrativeEndpointControls(
        SyntheticEnterpriseWorld world,
        Company company,
        IReadOnlyList<DirectoryAccount> privilegedAccounts)
    {
        var groups = world.Groups.Where(group => group.CompanyId == company.Id).ToList();
        var devices = world.Devices.Where(device => device.CompanyId == company.Id).ToList();
        var servers = world.Servers.Where(server => server.CompanyId == company.Id).ToList();

        var tier1WorkstationAdmins = FindGroup(groups, "GG Tier1 Workstation Admins");
        var tier1ServerAdmins = FindGroup(groups, "GG Tier1 Server Admins");
        var tier2Helpdesk = FindGroup(groups, "GG Tier2 Helpdesk");
        var tier0PawUsers = FindGroup(groups, "GG Tier0 PAW Users");
        var tier1PawUsers = FindGroup(groups, "GG Tier1 PAW Users");
        var tier0PawDevices = FindGroup(groups, "GG Tier0 PAW Devices");
        var tier1PawDevices = FindGroup(groups, "GG Tier1 PAW Devices");
        var tier1ManagedWorkstations = FindGroup(groups, "GG Tier1 Managed Workstations");
        var tier1ManagedServers = FindGroup(groups, "GG Tier1 Managed Servers");
        var mspOperators = FindGroup(groups, "GG MSP Operations");
        var addedHelpdeskAssignment = false;
        var addedManagedServiceAssignment = false;

        foreach (var device in devices)
        {
            if (string.Equals(device.DeviceType, "Workstation", StringComparison.OrdinalIgnoreCase)
                && tier1ManagedWorkstations is not null)
            {
                AddComputerMembership(world, tier1ManagedWorkstations.Id, device.Id, "Device");
            }

            if (string.Equals(device.DeviceType, "PrivilegedAccessWorkstation", StringComparison.OrdinalIgnoreCase))
            {
                var privilegedAccount = privilegedAccounts.FirstOrDefault(account =>
                    !string.IsNullOrWhiteSpace(device.AssignedPersonId)
                    && string.Equals(account.PersonId, device.AssignedPersonId, StringComparison.OrdinalIgnoreCase));
                var deviceTierGroup = string.Equals(privilegedAccount?.AdministrativeTier, "Tier0", StringComparison.OrdinalIgnoreCase)
                    ? tier0PawDevices
                    : tier1PawDevices;
                var adminPrincipalGroup = string.Equals(privilegedAccount?.AdministrativeTier, "Tier0", StringComparison.OrdinalIgnoreCase)
                    ? tier0PawUsers
                    : tier1PawUsers;
                var tier = privilegedAccount?.AdministrativeTier ?? "Tier1";

                if (deviceTierGroup is not null)
                {
                    AddComputerMembership(world, deviceTierGroup.Id, device.Id, "Device");
                }

                if (adminPrincipalGroup is not null)
                {
                    world.EndpointAdministrativeAssignments.Add(new EndpointAdministrativeAssignment
                    {
                        Id = _idFactory.Next("EAA"),
                        CompanyId = company.Id,
                        EndpointType = "Device",
                        EndpointId = device.Id,
                        PrincipalObjectId = adminPrincipalGroup.Id,
                        PrincipalType = "Group",
                        AccessRole = "LocalAdministrator",
                        AdministrativeTier = tier,
                        AssignmentScope = "Dedicated",
                        ManagementPlane = "DirectoryPolicy"
                    });
                }
            }
            else
            {
                if (tier1WorkstationAdmins is not null)
                {
                    world.EndpointAdministrativeAssignments.Add(new EndpointAdministrativeAssignment
                    {
                        Id = _idFactory.Next("EAA"),
                        CompanyId = company.Id,
                        EndpointType = "Device",
                        EndpointId = device.Id,
                        PrincipalObjectId = tier1WorkstationAdmins.Id,
                        PrincipalType = "Group",
                        AccessRole = "LocalAdministrator",
                        AdministrativeTier = "Tier1",
                        AssignmentScope = "Persistent",
                        ManagementPlane = "DirectoryPolicy"
                    });
                }

                if (tier2Helpdesk is not null && (!addedHelpdeskAssignment || _randomSource.NextDouble() < 0.35))
                {
                    world.EndpointAdministrativeAssignments.Add(new EndpointAdministrativeAssignment
                    {
                        Id = _idFactory.Next("EAA"),
                        CompanyId = company.Id,
                        EndpointType = "Device",
                        EndpointId = device.Id,
                        PrincipalObjectId = tier2Helpdesk.Id,
                        PrincipalType = "Group",
                        AccessRole = "SupportAdministrator",
                        AdministrativeTier = "Tier2",
                        AssignmentScope = "JustInTimeEligible",
                        ManagementPlane = "EndpointManagement"
                    });
                    addedHelpdeskAssignment = true;
                }
            }
        }

        foreach (var server in servers)
        {
            if (tier1ManagedServers is not null)
            {
                AddComputerMembership(world, tier1ManagedServers.Id, server.Id, "Server");
            }

            if (tier1ServerAdmins is not null)
            {
                world.EndpointAdministrativeAssignments.Add(new EndpointAdministrativeAssignment
                {
                    Id = _idFactory.Next("EAA"),
                    CompanyId = company.Id,
                    EndpointType = "Server",
                    EndpointId = server.Id,
                    PrincipalObjectId = tier1ServerAdmins.Id,
                    PrincipalType = "Group",
                    AccessRole = "LocalAdministrator",
                    AdministrativeTier = "Tier1",
                    AssignmentScope = "Persistent",
                    ManagementPlane = "DirectoryPolicy"
                });
            }

            if (mspOperators is not null && (!addedManagedServiceAssignment || _randomSource.NextDouble() < 0.25))
            {
                world.EndpointAdministrativeAssignments.Add(new EndpointAdministrativeAssignment
                {
                    Id = _idFactory.Next("EAA"),
                    CompanyId = company.Id,
                    EndpointType = "Server",
                    EndpointId = server.Id,
                    PrincipalObjectId = mspOperators.Id,
                    PrincipalType = "Group",
                    AccessRole = "OperationsAdministrator",
                    AdministrativeTier = "Tier1",
                    AssignmentScope = "ManagedService",
                    ManagementPlane = "PrivilegedAccessManagement"
                });
                addedManagedServiceAssignment = true;
            }
        }
    }

    private void AddComputerMembership(SyntheticEnterpriseWorld world, string groupId, string memberObjectId, string memberObjectType)
    {
        var resolvedMemberType = memberObjectType;
        var resolvedMemberId = memberObjectId;

        if (string.Equals(memberObjectType, "Device", StringComparison.OrdinalIgnoreCase))
        {
            _deviceById.TryGetFirst(world.Devices, memberObjectId.ToUpperInvariant(), out var device);
            if (!string.IsNullOrWhiteSpace(device?.OnPremDirectoryAccountId))
            {
                resolvedMemberType = "Account";
                resolvedMemberId = device.OnPremDirectoryAccountId!;
            }
            else if (!string.IsNullOrWhiteSpace(device?.CloudDirectoryAccountId))
            {
                resolvedMemberType = "Account";
                resolvedMemberId = device.CloudDirectoryAccountId!;
            }
            else if (!string.IsNullOrWhiteSpace(device?.DirectoryAccountId))
            {
                resolvedMemberType = "Account";
                resolvedMemberId = device.DirectoryAccountId!;
            }
            else
            {
                return;
            }
        }
        else if (string.Equals(memberObjectType, "Server", StringComparison.OrdinalIgnoreCase))
        {
            _serverById.TryGetFirst(world.Servers, memberObjectId.ToUpperInvariant(), out var server);
            if (!string.IsNullOrWhiteSpace(server?.OnPremDirectoryAccountId))
            {
                resolvedMemberType = "Account";
                resolvedMemberId = server.OnPremDirectoryAccountId!;
            }
            else if (!string.IsNullOrWhiteSpace(server?.CloudDirectoryAccountId))
            {
                resolvedMemberType = "Account";
                resolvedMemberId = server.CloudDirectoryAccountId!;
            }
            else if (!string.IsNullOrWhiteSpace(server?.DirectoryAccountId))
            {
                resolvedMemberType = "Account";
                resolvedMemberId = server.DirectoryAccountId!;
            }
            else
            {
                return;
            }
        }

        if (_membershipIndex.Contains(world.GroupMemberships, MembershipKey(groupId, resolvedMemberId, resolvedMemberType)))
        {
            return;
        }

        _membershipIndex.Add(world.GroupMemberships, new DirectoryGroupMembership
        {
            Id = _idFactory.Next("MEM"),
            GroupId = groupId,
            MemberObjectId = resolvedMemberId,
            MemberObjectType = resolvedMemberType
        });
    }

    private MachineAccountLinks CreateMachineAccounts(
        SyntheticEnterpriseWorld world,
        Company company,
        string hostname,
        DirectoryOrganizationalUnit? onPremOu,
        string? administrativeTier,
        bool createOnPremAccount,
        bool createCloudAccount)
    {
        string? onPremAccountId = null;
        string? cloudAccountId = null;
        var (existingSamNames, existingUpns) = _accountNames.Current(world.Accounts);

        if (createOnPremAccount)
        {
            var sam = BuildUniqueMachineSamAccountName(hostname, existingSamNames, appendDollarSign: true);
            var upn = BuildUniqueMachineUpn(hostname, company.PrimaryDomain, existingUpns, appendDollarSign: true);
            var passwordLastSet = _clock.UtcNow.AddDays(-_randomSource.Next(1, 30));
            var lifecycle = CreateMachineAccountLifecycle(passwordLastSet);
            var account = new DirectoryAccount
            {
                Id = BuildMachineAccountId(company.Name, hostname, "AD"),
                CompanyId = company.Id,
                AccountType = "Device",
                DisplayName = hostname,
                GivenName = null,
                Surname = null,
                Description = $"Domain-joined computer account for {hostname}.",
                SamAccountName = sam,
                UserPrincipalName = upn,
                Mail = null,
                Domain = company.PrimaryDomain,
                DistinguishedName = onPremOu is null ? $"CN={EscapeDn(hostname)}" : $"CN={EscapeDn(hostname)},{onPremOu.DistinguishedName}",
                OuId = onPremOu?.Id ?? string.Empty,
                Enabled = true,
                Privileged = false,
                MfaEnabled = false,
                GeneratedPassword = CreatePassword(24),
                PasswordProfile = "MachineManaged",
                AdministrativeTier = administrativeTier,
                LastLogon = lifecycle.LastLogon,
                WhenCreated = lifecycle.WhenCreated,
                WhenModified = lifecycle.WhenModified,
                PasswordLastSet = passwordLastSet,
                PasswordExpires = null,
                PasswordNeverExpires = true,
                MustChangePasswordAtNextLogon = false,
                UserType = "Member",
                IdentityProvider = "HybridDirectory",
                ExternalAccessCategory = "Device"
            };

            world.Accounts.Add(account);
            onPremAccountId = account.Id;
        }

        if (createCloudAccount)
        {
            var sam = BuildUniqueMachineSamAccountName(hostname, existingSamNames, appendDollarSign: false);
            var upn = BuildUniqueMachineUpn(hostname, company.PrimaryDomain, existingUpns, appendDollarSign: false);
            var passwordLastSet = _clock.UtcNow.AddDays(-_randomSource.Next(1, 30));
            var lifecycle = CreateMachineAccountLifecycle(passwordLastSet);
            var account = new DirectoryAccount
            {
                Id = BuildMachineAccountId(company.Name, hostname, "ENTRA"),
                CompanyId = company.Id,
                AccountType = "Device",
                DisplayName = hostname,
                GivenName = null,
                Surname = null,
                Description = $"Cloud-joined device account for {hostname}.",
                SamAccountName = sam,
                UserPrincipalName = upn,
                Mail = null,
                Domain = company.PrimaryDomain,

                // A cloud-only device object sits in no directory tree, so it has no distinguished
                // name to state. The field stays empty rather than repeating the hostname, which
                // names no position in a directory and so could never be judged for uniqueness.
                DistinguishedName = string.Empty,
                OuId = string.Empty,
                Enabled = true,
                Privileged = false,
                MfaEnabled = false,
                GeneratedPassword = CreatePassword(24),
                PasswordProfile = "CloudDeviceManaged",
                AdministrativeTier = administrativeTier,
                LastLogon = lifecycle.LastLogon,
                WhenCreated = lifecycle.WhenCreated,
                WhenModified = lifecycle.WhenModified,
                PasswordLastSet = passwordLastSet,
                PasswordExpires = null,
                PasswordNeverExpires = true,
                MustChangePasswordAtNextLogon = false,
                UserType = "Member",
                IdentityProvider = "EntraID",
                ExternalAccessCategory = "Device"
            };

            world.Accounts.Add(account);
            cloudAccountId = account.Id;
        }

        return new MachineAccountLinks(onPremAccountId ?? cloudAccountId, onPremAccountId, cloudAccountId);
    }

    private AccountLifecycle CreateMachineAccountLifecycle(DateTimeOffset passwordLastSet)
    {
        var whenCreated = _clock.UtcNow.AddDays(-RandomInclusive(30, 1460));
        if (whenCreated > passwordLastSet)
        {
            whenCreated = passwordLastSet.AddDays(-RandomInclusive(7, 120));
        }

        var lastLogon = _clock.UtcNow.AddDays(-RandomInclusive(0, 10));
        if (lastLogon < whenCreated)
        {
            var ageWindow = Math.Max(0, (int)Math.Floor((_clock.UtcNow - whenCreated).TotalDays));
            lastLogon = whenCreated.AddDays(RandomInclusive(0, ageWindow));
        }

        var floor = new[] { whenCreated, passwordLastSet, lastLogon }.Max();
        var maxTailDays = Math.Min(30, Math.Max(0, (int)Math.Floor((_clock.UtcNow - floor).TotalDays)));
        var whenModified = floor.AddDays(RandomInclusive(0, maxTailDays));
        return new AccountLifecycle(lastLogon, whenCreated, whenModified);
    }

    private int RandomInclusive(int minInclusive, int maxInclusive)
    {
        if (maxInclusive <= minInclusive)
        {
            return minInclusive;
        }

        return _randomSource.Next(minInclusive, maxInclusive + 1);
    }

    private JoinProfile ResolveWorkstationJoinProfile(string operatingSystem, bool contextSupportsHybridDirectory)
    {
        if (operatingSystem.StartsWith("Windows", StringComparison.OrdinalIgnoreCase))
        {
            return contextSupportsHybridDirectory
                ? new JoinProfile(CreateOnPremAccount: true, CreateCloudAccount: true)
                : new JoinProfile(CreateOnPremAccount: true, CreateCloudAccount: false);
        }

        return contextSupportsHybridDirectory
            ? new JoinProfile(CreateOnPremAccount: false, CreateCloudAccount: true)
            : new JoinProfile(CreateOnPremAccount: false, CreateCloudAccount: false);
    }

    private static string BuildUniqueMachineSamAccountName(string hostname, ISet<string> existingSamNames, bool appendDollarSign)
    {
        var sanitized = hostname.Replace(" ", string.Empty, StringComparison.Ordinal).Trim();
        var stemBudget = appendDollarSign ? 15 : 20;
        var stem = sanitized[..Math.Min(stemBudget, sanitized.Length)];
        var candidate = appendDollarSign ? $"{stem}$" : stem;
        var suffix = 1;

        while (!existingSamNames.Add(candidate))
        {
            var suffixText = suffix.ToString("00");
            var adjustedStemBudget = Math.Max(1, stemBudget - suffixText.Length);
            stem = sanitized[..Math.Min(adjustedStemBudget, sanitized.Length)];
            candidate = appendDollarSign ? $"{stem}{suffixText}$" : $"{stem}{suffixText}";
            suffix++;
        }

        return candidate;
    }

    private static string BuildUniqueMachineUpn(string hostname, string domain, ISet<string> existingUpns, bool appendDollarSign)
    {
        var localPart = appendDollarSign ? $"{hostname}$" : hostname;
        var candidate = $"{localPart.ToLowerInvariant()}@{domain}";
        var suffix = 1;

        while (!existingUpns.Add(candidate))
        {
            candidate = $"{hostname.ToLowerInvariant()}{suffix:00}{(appendDollarSign ? "$" : string.Empty)}@{domain}";
            suffix++;
        }

        return candidate;
    }

    private static string BuildMachineAccountId(string companyName, string hostname, string providerCode)
    {
        var company = Slug(companyName);
        var host = Slug(hostname);
        var payload = $"{companyName.ToUpperInvariant()}|{hostname.ToUpperInvariant()}|{providerCode.ToUpperInvariant()}";
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        var suffix = Convert.ToHexString(digest[..6]);
        return $"ACT-{company[..Math.Min(6, company.Length)]}-{host[..Math.Min(8, host.Length)]}-{providerCode}-{suffix}".ToUpperInvariant();
    }

    private string CreatePassword(int length)
    {
        const string lower = "abcdefghijklmnopqrstuvwxyz";
        const string upper = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        const string digits = "0123456789";
        const string symbols = "!@#$%^&*()_-+=[]{}";
        var all = lower + upper + digits + symbols;
        var buffer = new char[length];
        buffer[0] = lower[_randomSource.Next(lower.Length)];
        buffer[1] = upper[_randomSource.Next(upper.Length)];
        buffer[2] = digits[_randomSource.Next(digits.Length)];
        buffer[3] = symbols[_randomSource.Next(symbols.Length)];

        for (var i = 4; i < buffer.Length; i++)
        {
            buffer[i] = all[_randomSource.Next(all.Length)];
        }

        for (var i = buffer.Length - 1; i > 0; i--)
        {
            var swapIndex = _randomSource.Next(i + 1);
            (buffer[i], buffer[swapIndex]) = (buffer[swapIndex], buffer[i]);
        }

        return new string(buffer);
    }

    private static string EscapeDn(string value)
        => value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace(",", "\\,", StringComparison.Ordinal);

    private static DirectoryGroup? FindGroup(IReadOnlyList<DirectoryGroup> groups, string name)
        => groups.FirstOrDefault(group => string.Equals(group.Name, name, StringComparison.OrdinalIgnoreCase));

    private void CreateEndpointPolicyAndLocalGroupState(SyntheticEnterpriseWorld world, Company company)
    {
        foreach (var device in world.Devices.Where(device => device.CompanyId == company.Id))
        {
            var administrativeTier = ResolveEndpointTier(device.DeviceType);
            AddPolicyBaseline(world, company.Id, "Device", device.Id, "Endpoint Security Baseline", "SecurityBaseline", "Intune", "Applied", "Applied", administrativeTier);
            AddPolicyBaseline(world, company.Id, "Device", device.Id, "BitLocker Disk Encryption", "Encryption", "Intune", "Enabled", "Enabled", administrativeTier);
            AddPolicyBaseline(world, company.Id, "Device", device.Id, "Windows LAPS Rotation", "CredentialManagement", "Intune", "Enabled", "Enabled", administrativeTier);
            AddPolicyBaseline(world, company.Id, "Device", device.Id, "Screen Lock Timeout", "UserExperience", "Intune", "15Minutes", "15Minutes", administrativeTier);

            if (string.Equals(device.DeviceType, "PrivilegedAccessWorkstation", StringComparison.OrdinalIgnoreCase))
            {
                AddPolicyBaseline(world, company.Id, "Device", device.Id, "Credential Guard", "IdentityProtection", "Intune", "Enabled", "Enabled", administrativeTier);
                AddPolicyBaseline(world, company.Id, "Device", device.Id, "Restricted Internet Access", "NetworkIsolation", "Intune", "Enabled", "Enabled", administrativeTier);
            }
        }

        foreach (var server in world.Servers.Where(server => server.CompanyId == company.Id))
        {
            AddPolicyBaseline(world, company.Id, "Server", server.Id, "Server Security Baseline", "SecurityBaseline", "GroupPolicy", "Applied", "Applied", "Tier1");
            AddPolicyBaseline(world, company.Id, "Server", server.Id, "Windows Firewall", "NetworkProtection", "GroupPolicy", "Enabled", "Enabled", "Tier1");
            AddPolicyBaseline(world, company.Id, "Server", server.Id, "Patch Maintenance Window", "Operations", "ConfigurationManager", "Scheduled", "Scheduled", "Tier1");

            if (string.Equals(server.ServerRole, "Domain Controller", StringComparison.OrdinalIgnoreCase))
            {
                AddPolicyBaseline(world, company.Id, "Server", server.Id, "Privileged Access Restrictions", "IdentityProtection", "GroupPolicy", "Hardened", "Hardened", "Tier0");
            }
        }

        foreach (var assignment in world.EndpointAdministrativeAssignments.Where(assignment => assignment.CompanyId == company.Id))
        {
            AddLocalGroupMember(world, assignment, "Administrators");

            if (string.Equals(assignment.EndpointType, "Server", StringComparison.OrdinalIgnoreCase)
                && assignment.AccessRole is "LocalAdministrator" or "OperationsAdministrator")
            {
                AddLocalGroupMember(world, assignment, "Remote Desktop Users");
            }
        }

    }

    private void AddPolicyBaseline(
        SyntheticEnterpriseWorld world,
        string companyId,
        string endpointType,
        string endpointId,
        string policyName,
        string policyCategory,
        string assignedFrom,
        string desiredState,
        string currentState,
        string administrativeTier)
    {
        world.EndpointPolicyBaselines.Add(new EndpointPolicyBaseline
        {
            Id = _idFactory.Next("EPB"),
            CompanyId = companyId,
            EndpointType = endpointType,
            EndpointId = endpointId,
            PolicyName = policyName,
            PolicyCategory = policyCategory,
            AssignedFrom = assignedFrom,
            EnforcementMode = "Enforced",
            DesiredState = desiredState,
            CurrentState = currentState,
            AdministrativeTier = administrativeTier
        });
    }

    private void AddLocalGroupMember(SyntheticEnterpriseWorld world, EndpointAdministrativeAssignment assignment, string localGroupName)
    {
        var principalName = ResolvePrincipalName(world, assignment.PrincipalType, assignment.PrincipalObjectId);
        world.EndpointLocalGroupMembers.Add(new EndpointLocalGroupMember
        {
            Id = _idFactory.Next("ELG"),
            CompanyId = assignment.CompanyId,
            EndpointType = assignment.EndpointType,
            EndpointId = assignment.EndpointId,
            LocalGroupName = localGroupName,
            PrincipalObjectId = assignment.PrincipalObjectId,
            PrincipalType = assignment.PrincipalType,
            PrincipalName = principalName,
            MembershipSource = assignment.ManagementPlane,
            AdministrativeTier = assignment.AdministrativeTier
        });
    }

    private static string ResolvePrincipalName(SyntheticEnterpriseWorld world, string principalType, string principalObjectId)
    {
        if (string.Equals(principalType, "Account", StringComparison.OrdinalIgnoreCase))
        {
            return world.Accounts.FirstOrDefault(account => string.Equals(account.Id, principalObjectId, StringComparison.OrdinalIgnoreCase))?.UserPrincipalName
                   ?? principalObjectId;
        }

        return world.Groups.FirstOrDefault(group => string.Equals(group.Id, principalObjectId, StringComparison.OrdinalIgnoreCase))?.Name
               ?? principalObjectId;
    }

    private static string ResolveEndpointTier(string deviceType)
        => string.Equals(deviceType, "PrivilegedAccessWorkstation", StringComparison.OrdinalIgnoreCase)
            ? "Tier1"
            : "Tier2";

    private static string BuildHostname(string companyName, string seed, int index, string prefix)
    {
        var company = Slug(companyName);
        return $"{prefix}-{company[..Math.Min(6, company.Length)]}-{index:000}".ToUpperInvariant();
    }

    private static string BuildServerHostname(string companyName, string role, int index)
    {
        var company = Slug(companyName);
        var roleCode = role switch
        {
            "Domain Controller" => "DC",
            "File Server" => "FS",
            "SQL Server" => "SQL",
            "Web Server" => "WEB",
            "Application Server" => "APP",
            "Jump Host" => "JMP",
            "Management Server" => "MGT",
            "Remote Access Server" => "RAS",
            "Print Server" => "PRN",
            _ => Slug(role)[..Math.Min(4, Slug(role).Length)].ToUpperInvariant()
        };

        return $"SRV-{company[..Math.Min(6, company.Length)]}-{roleCode}-{index:000}".ToUpperInvariant();
    }

    private static string BuildNetworkHostname(string companyName, string city, int index, string prefix)
    {
        var company = Slug(companyName);
        var location = BuildLocationCode(city);
        return $"{prefix}-{company[..Math.Min(6, company.Length)]}-{location[..Math.Min(6, location.Length)]}-{index:000}".ToUpperInvariant();
    }

    private static string BuildLocationCode(string city)
    {
        var tokens = city
            .Split(new[] { ' ', '-', '/', ',', '.' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(Slug)
            .Where(token =>
                token.Length > 0 &&
                token is not ("de" or "del" or "la" or "las" or "los" or "of" or "the" or "y"))
            .ToArray();

        if (tokens.Length == 0)
        {
            return "site";
        }

        if (tokens.Length == 1)
        {
            return tokens[0];
        }

        var first = tokens[0];
        var last = tokens[^1];
        return $"{first[..Math.Min(3, first.Length)]}{last[..Math.Min(3, last.Length)]}";
    }

    private static string ResolveTelephonyModel(string vendor, bool isConferencePhone)
        => (vendor, isConferencePhone) switch
        {
            ("Cisco", true) => "8832",
            ("Poly", true) => "Trio C60",
            ("Cisco", false) => "8841",
            ("Poly", false) => "VVX 450",
            ("Yealink", false) => "MP54",
            _ when isConferencePhone => "Conference Station",
            _ => "Desk Phone"
        };

    private static string Slug(string value)
        => new string(value.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

    private sealed class OfficeSubnetPlan
    {
        public OfficeSubnetPlan(
            ActiveDirectorySite site,
            IReadOnlyList<SubnetAllocationPlan> workstationSubnets,
            SubnetAllocationPlan? privilegedAccessWorkstationSubnet,
            SubnetAllocationPlan networkManagementSubnet,
            IReadOnlyList<SubnetAllocationPlan> voiceSubnets,
            int networkAssetCount,
            int telephonyAssetCount)
        {
            Site = site;
            WorkstationSubnets = workstationSubnets;
            PrivilegedAccessWorkstationSubnet = privilegedAccessWorkstationSubnet;
            NetworkManagementSubnet = networkManagementSubnet;
            VoiceSubnets = voiceSubnets;
            NetworkAssetCount = networkAssetCount;
            TelephonyAssetCount = telephonyAssetCount;
        }

        public ActiveDirectorySite Site { get; }
        public IReadOnlyList<SubnetAllocationPlan> WorkstationSubnets { get; }
        public SubnetAllocationPlan? PrivilegedAccessWorkstationSubnet { get; }
        public SubnetAllocationPlan NetworkManagementSubnet { get; }
        public IReadOnlyList<SubnetAllocationPlan> VoiceSubnets { get; }
        public int NetworkAssetCount { get; }
        public int TelephonyAssetCount { get; }
    }

    private sealed class SubnetAllocationPlan
    {
        private int _nextHost = 10;

        public SubnetAllocationPlan(NetworkSubnet subnet)
        {
            Subnet = subnet;
        }

        public NetworkSubnet Subnet { get; }

        public int AllocatedHostCount => Math.Max(0, _nextHost - 10);

        public string NextHostAddress()
        {
            if (_nextHost > 249)
            {
                throw new InvalidOperationException($"Subnet {Subnet.AddressCidr} exhausted during host allocation.");
            }

            var address = IPv4Cidr.Parse(Subnet.AddressCidr).Address(_nextHost);
            _nextHost++;
            return address;
        }
    }

    private sealed record IPv4Pool(int FirstOctet, int SecondStart, int SecondMax);

    private sealed class SubnetAllocator
    {
        private readonly IPv4Pool _pool;
        private int _second;
        private int _third;

        public SubnetAllocator(IPv4Pool pool)
        {
            _pool = pool;
            _second = pool.SecondStart;
            _third = 0;
        }

        public string NextCidr()
        {
            if (_second > _pool.SecondMax)
            {
                throw new InvalidOperationException("Subnet allocator exhausted the available private address pool.");
            }

            var cidr = $"{_pool.FirstOctet}.{_second}.{_third}.0/24";
            _third++;
            if (_third > 255)
            {
                _third = 0;
                _second++;
            }

            return cidr;
        }
    }

    private sealed class IPv4Cidr
    {
        private readonly int _first;
        private readonly int _second;
        private readonly int _third;

        private IPv4Cidr(int first, int second, int third)
        {
            _first = first;
            _second = second;
            _third = third;
        }

        public static IPv4Cidr Parse(string cidr)
        {
            var address = cidr.Split('/')[0];
            var octets = address.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (octets.Length != 4)
            {
                throw new InvalidOperationException($"Invalid IPv4 CIDR '{cidr}'.");
            }

            return new IPv4Cidr(
                int.Parse(octets[0]),
                int.Parse(octets[1]),
                int.Parse(octets[2]));
        }

        public string Address(int hostOctet) => $"{_first}.{_second}.{_third}.{hostOctet}";
    }

    private sealed record NetworkAssetProfile(string AssetType, string Vendor, string Model, string HostPrefix);
    private sealed record JoinProfile(bool CreateOnPremAccount, bool CreateCloudAccount);
    private sealed record AccountLifecycle(DateTimeOffset LastLogon, DateTimeOffset WhenCreated, DateTimeOffset WhenModified);
    private sealed record MachineAccountLinks(string? PrimaryAccountId, string? OnPremAccountId, string? CloudAccountId);

    private static string Read(Dictionary<string, string?> row, string key)
        => row.TryGetValue(key, out var value) ? value ?? "" : "";
}
