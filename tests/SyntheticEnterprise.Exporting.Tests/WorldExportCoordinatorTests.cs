using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using SyntheticEnterprise.Contracts.Abstractions;
using SyntheticEnterprise.Contracts.Configuration;
using SyntheticEnterprise.Contracts.Models;
using SyntheticEnterprise.Exporting.Profiles;
using SyntheticEnterprise.Exporting.Contracts;
using SyntheticEnterprise.Exporting.Services;
using SyntheticEnterprise.Exporting.Writers;
using Xunit;

namespace SyntheticEnterprise.Exporting.Tests;

public sealed class WorldExportCoordinatorTests
{
    [Fact]
    public void Export_OrdersRowsOrdinallyRegardlessOfCurrentCulture()
    {
        var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(temp);
        var originalCulture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var coordinator = new WorldExportCoordinator(
                new CultureSensitiveEntityTableProvider(),
                new EmptyLinkTableProvider(),
                new JsonArtifactWriter(),
                new ExportManifestBuilder(),
                new ExportSummaryBuilder(),
                new ExportPathResolver());

            var manifest = coordinator.Export(new { }, new ExportRequest
            {
                Format = ExportSerializationFormat.Json,
                OutputPath = temp,
                IncludeManifest = false,
                IncludeSummary = false,
                ExportedAtUtc = DateTimeOffset.Parse("2026-07-22T00:00:00Z")
            });

            using var document = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(manifest.OutputPath, "entities", "culture_rows.json")));
            var values = document.RootElement.EnumerateArray()
                .Select(row => row.GetProperty("value").GetString())
                .ToArray();
            Assert.Equal(new[] { "z", "\u00E4" }, values);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void Export_BuildsManifestOnceAndPersistsItsPortableIdentity()
    {
        var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(temp);

        try
        {
            var manifestBuilder = new StatefulManifestBuilder();
            var coordinator = new WorldExportCoordinator(
                new EmptyEntityTableProvider(),
                new EmptyLinkTableProvider(),
                new JsonArtifactWriter(),
                manifestBuilder,
                new ExportSummaryBuilder(),
                new ExportPathResolver());

            var returned = coordinator.Export(new { }, new ExportRequest
            {
                Format = ExportSerializationFormat.Json,
                OutputPath = temp,
                ArtifactPrefix = "stable-export",
                IncludeManifest = true,
                IncludeSummary = true,
                ExportedAtUtc = DateTimeOffset.Parse("2026-07-22T00:00:00Z")
            });
            var persisted = JsonSerializer.Deserialize<ExportManifestV2>(
                File.ReadAllBytes(Path.Combine(returned.OutputPath, "manifest.json")))!;

            Assert.Equal(1, manifestBuilder.CallCount);
            Assert.Equal("stateful-1", returned.ExportId);
            Assert.Equal(returned.ExportId, persisted.ExportId);
            Assert.Equal(Path.Combine(Path.GetFullPath(temp), "stable-export"), returned.OutputPath);
            Assert.Equal(".", persisted.OutputPath);
            Assert.Equal(returned.Artifacts.Count, persisted.Artifacts.Count);
            Assert.Equal(returned.Artifacts[0].RelativePath, persisted.Artifacts[0].RelativePath);
            Assert.Equal(returned.Artifacts[0].Sha256, persisted.Artifacts[0].Sha256);
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void Export_Writes_Summary_And_Returns_Manifest()
    {
        var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(temp);

        try
        {
            var coordinator = new WorldExportCoordinator(
                new EmptyEntityTableProvider(),
                new EmptyLinkTableProvider(),
                new JsonArtifactWriter(),
                new ExportManifestBuilder(),
                new ExportSummaryBuilder(),
                new ExportPathResolver());

            var manifest = coordinator.Export(new { }, new ExportRequest
            {
                Format = ExportSerializationFormat.Json,
                OutputPath = temp,
                IncludeManifest = true,
                IncludeSummary = true
            });

            Assert.NotNull(manifest);
            Assert.Contains(manifest.Artifacts, a => a.ArtifactKind == ExportArtifactKind.Summary);
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void ResolveRoot_Uses_Normalized_Output_Directory_As_Root_When_Prefix_Is_Omitted()
    {
        var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName(), "normalized");
        Directory.CreateDirectory(temp);

        try
        {
            var resolver = new ExportPathResolver();
            var resolved = resolver.ResolveRoot(temp, artifactPrefix: null, DateTimeOffset.Parse("2026-07-22T00:00:00Z"));

            Assert.Equal(Path.GetFullPath(temp), resolved);
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(temp)!, true);
        }
    }

    [Fact]
    public void ExportRequest_Defaults_To_Json_Format()
    {
        var request = new ExportRequest();

        Assert.Equal(ExportSerializationFormat.Json, request.Format);
    }

    [Fact]
    public void Export_Summary_Uses_GenerationResult_Statistics()
    {
        var builder = new ExportSummaryBuilder();
        var result = new GenerationResult
        {
            World = new SyntheticEnterpriseWorld
            {
                IdentityAnomalies = { new IdentityAnomaly { Id = "IA-001", CompanyId = "CO-001", Category = "StaleAccount", Severity = "Medium", Description = "Stale account" } },
                InfrastructureAnomalies = { new InfrastructureAnomaly { Id = "INA-001", CompanyId = "CO-001", Category = "ServerDrift", Severity = "Low", Description = "Server drift" } },
                RepositoryAnomalies = { new RepositoryAnomaly { Id = "RA-001", CompanyId = "CO-001", Category = "BrokenAcl", Severity = "High", Description = "Broken ACL" } },
            },
            Statistics = new GenerationStatistics
            {
                CompanyCount = 1,
                OfficeCount = 2,
                PersonCount = 2,
                AccountCount = 3,
                GroupCount = 4,
                ApplicationCount = 5,
                DeviceCount = 5,
                RepositoryCount = 6,
                ContainerCount = 7,
                OrganizationalUnitCount = 8,
                PolicyCount = 9,
                PolicySettingCount = 10,
                PolicyTargetLinkCount = 11
            }
        };

        var summary = builder.Build(result, artifactCount: 7);

        Assert.Equal(1, summary.CompanyCount);
        Assert.Equal(2, summary.OfficeCount);
        Assert.Equal(2, summary.PersonCount);
        Assert.Equal(3, summary.AccountCount);
        Assert.Equal(4, summary.GroupCount);
        Assert.Equal(5, summary.ApplicationCount);
        Assert.Equal(5, summary.DeviceCount);
        Assert.Equal(6, summary.RepositoryCount);
        Assert.Equal(7, summary.ContainerCount);
        Assert.Equal(8, summary.OrganizationalUnitCount);
        Assert.Equal(9, summary.PolicyCount);
        Assert.Equal(10, summary.PolicySettingCount);
        Assert.Equal(11, summary.PolicyTargetLinkCount);
        Assert.Equal(0, summary.PluginRecordCount);
        Assert.Equal(3, summary.AnomalyCount);
        Assert.Equal(7, summary.ArtifactCount);
    }

    [Fact]
    public void Export_Writes_Application_Entity_And_Link_Artifacts()
    {
        var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(temp);

        try
        {
            var coordinator = new WorldExportCoordinator(
                new NormalizedEntityTableProvider(),
                new NormalizedLinkTableProvider(),
                new JsonArtifactWriter(),
                new ExportManifestBuilder(),
                new ExportSummaryBuilder(),
                new ExportPathResolver());

            var manifest = coordinator.Export(
                new GenerationResult
                {
                    World = new SyntheticEnterpriseWorld
                    {
                        Containers =
                        {
                            new EnvironmentContainer
                            {
                                Id = "CNT-001",
                                CompanyId = "CO-001",
                                Name = "contoso.com",
                                ContainerType = "DirectoryDomain",
                                Platform = "ActiveDirectory",
                                ContainerPath = "DC=contoso,DC=com",
                                Purpose = "Directory naming context",
                                Environment = "Production",
                                BlocksPolicyInheritance = true,
                                IdentityStoreId = "IDS-001",
                                SourceEntityType = "IdentityStore",
                                SourceEntityId = "IDS-001"
                            }
                        },
                        Policies =
                        {
                            new PolicyRecord
                            {
                                Id = "POL-001",
                                CompanyId = "CO-001",
                                PolicyGuid = "11111111-2222-5333-8444-555555555555",
                                Name = "Default Domain Policy",
                                PolicyType = "GroupPolicyObject",
                                Platform = "ActiveDirectory",
                                Category = "IdentityBaseline",
                                Environment = "Production",
                                Status = "Enabled",
                                Description = "Baseline domain credential settings.",
                                IdentityStoreId = "IDS-001"
                            }
                        },
                        PolicySettings =
                        {
                            new PolicySettingRecord
                            {
                                Id = "PST-001",
                                CompanyId = "CO-001",
                                PolicyId = "POL-001",
                                SettingName = "MinimumPasswordLength",
                                SettingCategory = "PasswordPolicy",
                                PolicyPath = @"Computer Configuration\Windows Settings\Account Policies\Password Policy",
                                RegistryPath = null,
                                ValueType = "Integer",
                                ConfiguredValue = "14",
                                IsLegacy = false,
                                IsConflicting = false
                            }
                        },
                        PolicyTargetLinks =
                        {
                            new PolicyTargetLink
                            {
                                Id = "PTL-001",
                                CompanyId = "CO-001",
                                PolicyId = "POL-001",
                                TargetType = "Container",
                                TargetId = "CNT-001",
                                AssignmentMode = "Linked",
                                LinkEnabled = true,
                                IsEnforced = true,
                                LinkOrder = 1
                            },
                            new PolicyTargetLink
                            {
                                Id = "PTL-002",
                                CompanyId = "CO-001",
                                PolicyId = "POL-001",
                                TargetType = "Container",
                                TargetId = "CNT-001",
                                AssignmentMode = "WmiFilter",
                                LinkEnabled = true,
                                IsEnforced = false,
                                LinkOrder = 2,
                                FilterType = "WmiQuery",
                                FilterValue = "SELECT * FROM Win32_OperatingSystem WHERE ProductType = 1"
                            },
                            new PolicyTargetLink
                            {
                                Id = "PTL-003",
                                CompanyId = "CO-001",
                                PolicyId = "POL-001",
                                TargetType = "Container",
                                TargetId = "CNT-001",
                                AssignmentMode = "Linked",
                                LinkEnabled = false,
                                IsEnforced = false,
                                LinkOrder = 3
                            }
                        },
                        AccessControlEvidence =
                        {
                            new AccessControlEvidenceRecord
                            {
                                Id = "ACE-001",
                                CompanyId = "CO-001",
                                PrincipalObjectId = "GRP-001",
                                PrincipalType = "Group",
                                TargetType = "Policy",
                                TargetId = "POL-001",
                                RightName = "EditSettings",
                                AccessType = "Allow",
                                IsInherited = false,
                                IsDefaultEntry = false,
                                SourceSystem = "ActiveDirectory",
                                Notes = "Non-default delegated administration"
                            },
                            new AccessControlEvidenceRecord
                            {
                                Id = "ACE-002",
                                CompanyId = "CO-001",
                                PrincipalObjectId = "GRP-002",
                                PrincipalType = "Group",
                                TargetType = "DocumentFolder",
                                TargetId = "FOL-001",
                                RightName = "FolderRead",
                                AccessType = "Deny",
                                IsInherited = true,
                                IsDefaultEntry = false,
                                SourceSystem = "SharePoint",
                                InheritanceSourceId = "LIB-001",
                                Notes = "Unique-permission break with inherited deny context"
                            }
                        },
                        Applications =
                        {
                            new ApplicationRecord
                            {
                                Id = "APP-001",
                                CompanyId = "CO-001",
                                Name = "Contoso ERP",
                                Category = "Operations",
                                Vendor = "Contoso",
                                BusinessCapability = "Enterprise Resource Planning",
                                HostingModel = "Hybrid",
                                ApplicationType = "ClientServer",
                                DeploymentType = "Automated",
                                Environment = "Production",
                                Criticality = "High",
                                DataSensitivity = "Confidential",
                                UserScope = "Enterprise",
                                OwnerDepartmentId = "DEP-001",
                                Url = "https://contoso-erp.contoso.apps.test",
                                SsoEnabled = true,
                                MfaRequired = true
                            },
                            new ApplicationRecord
                            {
                                Id = "APP-002",
                                CompanyId = "CO-001",
                                Name = "Contoso Identity Portal",
                                Category = "Security",
                                Vendor = "Contoso",
                                BusinessCapability = "Identity and Access",
                                HostingModel = "Hybrid",
                                ApplicationType = "PaaS",
                                DeploymentType = "Automated",
                                Environment = "Production",
                                Criticality = "High",
                                DataSensitivity = "Restricted",
                                UserScope = "Enterprise",
                                OwnerDepartmentId = "DEP-002",
                                Url = "https://contoso-identity.contoso.apps.test",
                                SsoEnabled = true,
                                MfaRequired = true
                            }
                        },
                        ApplicationServices =
                        {
                            new ApplicationService
                            {
                                Id = "APPSVC-001",
                                CompanyId = "CO-001",
                                ApplicationId = "APP-001",
                                Name = "Contoso ERP API",
                                ServiceType = "API",
                                Runtime = "dotnet",
                                DeploymentModel = "VirtualMachine",
                                Environment = "Production",
                                OwnerTeamId = "TEAM-001",
                                Criticality = "High"
                            },
                            new ApplicationService
                            {
                                Id = "APPSVC-002",
                                CompanyId = "CO-001",
                                ApplicationId = "APP-002",
                                Name = "Contoso Identity API",
                                ServiceType = "API",
                                Runtime = "dotnet",
                                DeploymentModel = "VirtualMachine",
                                Environment = "Production",
                                OwnerTeamId = "TEAM-002",
                                Criticality = "High"
                            }
                        },
                        ApplicationDependencies =
                        {
                            new ApplicationDependency
                            {
                                Id = "APPDEP-001",
                                CompanyId = "CO-001",
                                SourceApplicationId = "APP-001",
                                TargetApplicationId = "APP-002",
                                DependencyType = "Identity",
                                InterfaceType = "SSO",
                                Criticality = "High"
                            }
                        },
                        ApplicationRepositoryLinks =
                        {
                            new ApplicationRepositoryLink
                            {
                                Id = "ARL-001",
                                CompanyId = "CO-001",
                                ApplicationId = "APP-001",
                                RepositoryId = "DB-001",
                                RepositoryType = "Database",
                                RelationshipType = "PrimaryDataStore",
                                Criticality = "High"
                            }
                        },
                        ApplicationServiceDependencies =
                        {
                            new ApplicationServiceDependency
                            {
                                Id = "APPSD-001",
                                CompanyId = "CO-001",
                                SourceServiceId = "APPSVC-001",
                                TargetServiceId = "APPSVC-002",
                                DependencyType = "Identity",
                                InterfaceType = "HTTPS",
                                Criticality = "High"
                            }
                        },
                        ApplicationServiceHostings =
                        {
                            new ApplicationServiceHosting
                            {
                                Id = "APPHST-001",
                                CompanyId = "CO-001",
                                ApplicationServiceId = "APPSVC-001",
                                HostType = "Server",
                                HostId = "SRV-001",
                                HostName = "SRV-CONTOSO-APP-001",
                                HostingRole = "Application Server",
                                DeploymentModel = "VirtualMachine"
                            }
                        },
                        IdentityStores =
                        {
                            new IdentityStore
                            {
                                Id = "IDS-001",
                                CompanyId = "CO-001",
                                Name = "contoso.com",
                                StoreType = "ActiveDirectoryDomain",
                                Provider = "Microsoft",
                                PrimaryDomain = "contoso.com",
                                NamingContext = "DC=contoso,DC=com",
                                DirectoryMode = "HybridDirectory",
                                AuthenticationModel = "Kerberos",
                                Environment = "Production",
                                IsPrimary = true
                            }
                        },
                        CloudTenants =
                        {
                            new CloudTenant
                            {
                                Id = "TEN-001",
                                CompanyId = "CO-001",
                                Provider = "Microsoft",
                                TenantType = "ProductivitySuite",
                                Name = "Contoso Microsoft ProductivitySuite",
                                PrimaryDomain = "contoso.onmicrosoft.com",
                                Region = "North America",
                                AuthenticationModel = "Federated",
                                Environment = "Production",
                                AdminDepartmentId = "DEP-002"
                            }
                        },
                        ApplicationTenantLinks =
                        {
                            new ApplicationTenantLink
                            {
                                Id = "APPTEN-001",
                                CompanyId = "CO-001",
                                ApplicationId = "APP-002",
                                CloudTenantId = "TEN-001",
                                RelationshipType = "IdentityControlPlane",
                                IsPrimary = true
                            }
                        },
                        BusinessProcesses =
                        {
                            new BusinessProcess
                            {
                                Id = "PROC-001",
                                CompanyId = "CO-001",
                                Name = "Order to Cash",
                                Domain = "Revenue",
                                BusinessCapability = "Revenue Operations",
                                OwnerDepartmentId = "DEP-001",
                                OperatingModel = "Regional",
                                ProcessScope = "Enterprise",
                                Criticality = "High",
                                CustomerFacing = true
                            }
                        },
                        ApplicationBusinessProcessLinks =
                        {
                            new ApplicationBusinessProcessLink
                            {
                                Id = "APPPROC-001",
                                CompanyId = "CO-001",
                                ApplicationId = "APP-001",
                                BusinessProcessId = "PROC-001",
                                RelationshipType = "PrimarySystem",
                                IsPrimary = true
                            }
                        },
                        ExternalOrganizations =
                        {
                            new ExternalOrganization
                            {
                                Id = "EXT-001",
                                CompanyId = "CO-001",
                                Name = "Northwind Distribution",
                                LegalName = "Northwind Distribution LLC",
                                Description = "Regional customer operating in industrial distribution.",
                                Tagline = "Deliver measurable outcomes",
                                RelationshipType = "Customer",
                                Industry = "Manufacturing",
                                Country = "United States",
                                PrimaryDomain = "northwinddistribution.com",
                                Website = "https://northwinddistribution.example.test",
                                ContactEmail = "sales@northwinddistribution.com",
                                TaxIdentifier = "12-3456789",
                                Segment = "StrategicAccount",
                                RevenueBand = "Enterprise",
                                OwnerDepartmentId = "DEP-001",
                                Criticality = "High"
                            }
                        },
                        CrossTenantAccessPolicies =
                        {
                            new CrossTenantAccessPolicyRecord
                            {
                                Id = "XTP-001",
                                CompanyId = "CO-001",
                                ExternalOrganizationId = "EXT-001",
                                ResourceTenantDomain = "contoso.test",
                                HomeTenantDomain = "northwinddistribution.example.test",
                                RelationshipType = "Customer",
                                PolicyName = "Northwind Distribution Cross-Tenant Access",
                                AccessDirection = "Inbound",
                                TrustLevel = "StandardTrust",
                                DefaultAccess = "ScopedAllow",
                                ConditionalAccessProfile = "GuestCollaborationControls",
                                AllowedResourceScope = "PartnerCollaborationAndLOBApps",
                                B2BCollaborationEnabled = true,
                                InboundTrustMfa = true,
                                InboundTrustCompliantDevice = false,
                                AllowInvitations = true,
                                EntitlementManagementEnabled = true
                            }
                        },
                        CrossTenantAccessEvents =
                        {
                            new CrossTenantAccessEvent
                            {
                                Id = "XTE-001",
                                CompanyId = "CO-001",
                                AccountId = "ACT-001",
                                ExternalOrganizationId = "EXT-001",
                                EventType = "InvitationSent",
                                EventStatus = "Completed",
                                EventCategory = "Invitation",
                                ActorAccountId = "ACT-001",
                                PolicyId = "XTP-001",
                                ResourceReference = "john.doe@contoso.test",
                                EntitlementPackageName = "Partner Collaboration Access",
                                ReviewDecision = "Approved",
                                SourceSystem = "Entra ID",
                                EventAt = DateTimeOffset.Parse("2026-04-09T12:00:00Z")
                            }
                        },
                        ObservedEntitySnapshots =
                        {
                            new ObservedEntitySnapshot
                            {
                                Id = "OBS-001",
                                CompanyId = "CO-001",
                                SourceSystem = "Entra ID",
                                EntityType = "Account",
                                EntityId = "ACT-001",
                                DisplayName = "john.doe@contoso.test",
                                ObservedState = "Enabled/MfaUnknown",
                                GroundTruthState = "Enabled/MfaEnabled",
                                DriftType = "IdentityStateLag",
                                OwnerReference = "ACT-010",
                                RecordedAt = DateTimeOffset.Parse("2026-04-10T01:00:00Z")
                            }
                        },
                        ApplicationCounterpartyLinks =
                        {
                            new ApplicationCounterpartyLink
                            {
                                Id = "APPEXT-001",
                                CompanyId = "CO-001",
                                ApplicationId = "APP-001",
                                ExternalOrganizationId = "EXT-001",
                                RelationshipType = "CustomerIntegration",
                                IntegrationType = "PortalOrEDI",
                                Criticality = "High"
                            }
                        },
                        BusinessProcessCounterpartyLinks =
                        {
                            new BusinessProcessCounterpartyLink
                            {
                                Id = "PROCEXT-001",
                                CompanyId = "CO-001",
                                BusinessProcessId = "PROC-001",
                                ExternalOrganizationId = "EXT-001",
                                RelationshipType = "Customer",
                                IsPrimary = true
                            }
                        },
                        OrganizationalUnits =
                        {
                            new DirectoryOrganizationalUnit
                            {
                                Id = "OU-001",
                                CompanyId = "CO-001",
                                Name = "Users",
                                DistinguishedName = "OU=Users,OU=Corp,DC=contoso,DC=test",
                                Purpose = "User Accounts"
                            }
                        },
                        Accounts =
                        {
                            new DirectoryAccount
                            {
                                Id = "ACT-001",
                                CompanyId = "CO-001",
                                PersonId = "PER-001",
                                AccountType = "User",
                                SamAccountName = "jdoe001",
                                UserPrincipalName = "john.doe@contoso.test",
                                Mail = "john.doe@contoso.test",
                                DistinguishedName = "CN=John Doe,OU=Users,OU=Corp,DC=contoso,DC=test",
                                OuId = "OU-001",
                                Enabled = true,
                                Privileged = false,
                                MfaEnabled = true,
                                EmployeeId = "EMP-001",
                                GeneratedPassword = "Abc!2345Def$",
                                PasswordProfile = "EmployeeStandard",
                                LastLogon = DateTimeOffset.Parse("2026-04-12T08:30:00Z"),
                                WhenCreated = DateTimeOffset.Parse("2024-06-15T00:00:00Z"),
                                WhenModified = DateTimeOffset.Parse("2026-04-12T09:00:00Z"),
                                PasswordLastSet = DateTimeOffset.Parse("2026-04-01T00:00:00Z"),
                                PasswordExpires = DateTimeOffset.Parse("2026-06-30T00:00:00Z"),
                                PasswordNeverExpires = false,
                                MustChangePasswordAtNextLogon = false
                            }
                        },
                        Groups =
                        {
                            new DirectoryGroup
                            {
                                Id = "GRP-001",
                                CompanyId = "CO-001",
                                Name = "SG-AllEmployees",
                                GroupType = "Security",
                                Scope = "Global",
                                MailEnabled = false,
                                DistinguishedName = "CN=SG-AllEmployees,OU=Groups,OU=Corp,DC=contoso,DC=test",
                                OuId = "OU-002",
                                Purpose = "All employees"
                            }
                        },
                        GroupMemberships =
                        {
                            new DirectoryGroupMembership
                            {
                                Id = "MEM-001",
                                GroupId = "GRP-001",
                                MemberObjectId = "ACT-001",
                                MemberObjectType = "Account"
                            }
                        },
                        Devices =
                        {
                            new ManagedDevice
                            {
                                Id = "DEV-001",
                                CompanyId = "CO-001",
                                DeviceType = "Workstation",
                                Hostname = "WS-CONTOSO-001",
                                AssetTag = "AT-CON-1001",
                                SerialNumber = "SN0001001",
                                Manufacturer = "Dell",
                                Model = "Latitude 7450",
                                OperatingSystem = "Windows 11 Enterprise",
                                OperatingSystemVersion = "23H2",
                                AssignedPersonId = "PER-001",
                                AssignedOfficeId = "OFF-001",
                                DirectoryAccountId = "ACT-001",
                                OuId = "OU-003",
                                DistinguishedName = "CN=WS-CONTOSO-001,OU=Workstations,OU=Computers,OU=Corp,DC=contoso,DC=test",
                                DomainJoined = true,
                                ComplianceState = "Compliant",
                                LastSeen = DateTimeOffset.Parse("2026-04-09T00:00:00Z")
                            }
                        },
                        Servers =
                        {
                            new ServerAsset
                            {
                                Id = "SRV-001",
                                CompanyId = "CO-001",
                                Hostname = "SRV-CONTOSO-APP-001",
                                ServerRole = "Application Server",
                                Environment = "Production",
                                OperatingSystem = "Windows Server",
                                OperatingSystemVersion = "2022",
                                OfficeId = "OFF-001",
                                OuId = "OU-004",
                                DistinguishedName = "CN=SRV-CONTOSO-APP-001,OU=Production,OU=Servers,OU=Computers,OU=Corp,DC=contoso,DC=test",
                                DomainJoined = true,
                                OwnerTeamId = "TEAM-001",
                                Criticality = "High"
                            }
                        },
                        SoftwarePackages =
                        {
                            new SoftwarePackage
                            {
                                Id = "SW-001",
                                Name = "Microsoft Defender for Endpoint",
                                Category = "Security",
                                Vendor = "Microsoft",
                                Version = "2026.4"
                            },
                            new SoftwarePackage
                            {
                                Id = "SW-002",
                                Name = "CrowdStrike Falcon Sensor",
                                Category = "Security",
                                Vendor = "CrowdStrike",
                                Version = "7.10"
                            }
                        },
                        DeviceSoftwareInstallations =
                        {
                            new DeviceSoftwareInstallation
                            {
                                Id = "DSI-001",
                                DeviceId = "DEV-001",
                                SoftwareId = "SW-001"
                            }
                        },
                        ServerSoftwareInstallations =
                        {
                            new ServerSoftwareInstallation
                            {
                                Id = "SSI-001",
                                ServerId = "SRV-001",
                                SoftwareId = "SW-002"
                            }
                        },
                        EndpointAdministrativeAssignments =
                        {
                            new EndpointAdministrativeAssignment
                            {
                                Id = "EAA-001",
                                CompanyId = "CO-001",
                                EndpointType = "Device",
                                EndpointId = "DEV-001",
                                PrincipalObjectId = "GRP-001",
                                PrincipalType = "Group",
                                AccessRole = "LocalAdministrator",
                                AdministrativeTier = "Tier1",
                                AssignmentScope = "Persistent",
                                ManagementPlane = "DirectoryPolicy"
                            }
                        },
                        EndpointPolicyBaselines =
                        {
                            new EndpointPolicyBaseline
                            {
                                Id = "EPB-001",
                                CompanyId = "CO-001",
                                EndpointType = "Device",
                                EndpointId = "DEV-001",
                                PolicyName = "BitLocker Disk Encryption",
                                PolicyCategory = "Encryption",
                                AssignedFrom = "Intune",
                                EnforcementMode = "Enforced",
                                DesiredState = "Enabled",
                                CurrentState = "Enabled",
                                AdministrativeTier = "Tier2"
                            }
                        },
                        EndpointLocalGroupMembers =
                        {
                            new EndpointLocalGroupMember
                            {
                                Id = "ELG-001",
                                CompanyId = "CO-001",
                                EndpointType = "Device",
                                EndpointId = "DEV-001",
                                LocalGroupName = "Administrators",
                                PrincipalObjectId = "GRP-001",
                                PrincipalType = "Group",
                                PrincipalName = "SG-AllEmployees",
                                MembershipSource = "DirectoryPolicy",
                                AdministrativeTier = "Tier1"
                            }
                        },
                        Databases =
                        {
                            new DatabaseRepository
                            {
                                Id = "DB-001",
                                CompanyId = "CO-001",
                                Name = "ERP_FIN_01",
                                Engine = "SQL Server",
                                Environment = "Production",
                                SizeGb = "240",
                                OwnerDepartmentId = "DEP-001",
                                AssociatedApplicationId = "APP-001",
                                HostServerId = "SRV-001",
                                Sensitivity = "Confidential"
                            }
                        },
                        FileShares =
                        {
                            new FileShareRepository
                            {
                                Id = "FS-001",
                                CompanyId = "CO-001",
                                ShareName = "finance-share-01",
                                UncPath = "\\\\files.contoso.test\\finance-share-01",
                                OwnerDepartmentId = "DEP-001",
                                OwnerPersonId = null,
                                HostServerId = "SRV-002",
                                SharePurpose = "Department",
                                FileCount = "1250",
                                FolderCount = "80",
                                TotalSizeGb = "95",
                                AccessModel = "GroupBased",
                                Sensitivity = "Confidential"
                            }
                        },
                        CollaborationSites =
                        {
                            new CollaborationSite
                            {
                                Id = "SITE-001",
                                CompanyId = "CO-001",
                                Platform = "Teams",
                                Name = "Finance Operations",
                                Url = "https://collab.contoso.test/sites/finance-operations",
                                OwnerPersonId = "PER-001",
                                OwnerDepartmentId = "DEP-001",
                                MemberCount = "44",
                                FileCount = "660",
                                TotalSizeGb = "24",
                                PrivacyType = "Private",
                                WorkspaceType = "Team"
                            }
                        },
                        CollaborationChannels =
                        {
                            new CollaborationChannel
                            {
                                Id = "CHAN-001",
                                CompanyId = "CO-001",
                                CollaborationSiteId = "SITE-001",
                                Name = "General",
                                ChannelType = "Standard",
                                MemberCount = "44",
                                MessageCount = "1800",
                                FileCount = "140"
                            }
                        },
                        DocumentLibraries =
                        {
                            new DocumentLibrary
                            {
                                Id = "LIB-001",
                                CompanyId = "CO-001",
                                CollaborationSiteId = "SITE-001",
                                Name = "Documents",
                                TemplateType = "Documents",
                                ItemCount = "420",
                                TotalSizeGb = "12",
                                Sensitivity = "Confidential"
                            }
                        },
                        RepositoryAccessGrants =
                        {
                            new RepositoryAccessGrant
                            {
                                Id = "RAG-001",
                                RepositoryId = "FS-001",
                                RepositoryType = "FileShare",
                                PrincipalObjectId = "GRP-001",
                                PrincipalType = "Group",
                                AccessLevel = "Modify"
                            }
                        }
                    },
                    Statistics = new GenerationStatistics()
                },
                new ExportRequest
                {
                    Format = ExportSerializationFormat.Json,
                    OutputPath = temp,
                    IncludeManifest = true,
                    IncludeSummary = true
                });

            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "companies");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "offices");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "applications");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "organizational_units");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "accounts");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "groups");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "devices");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "servers");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "software_packages");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "endpoint_administrative_assignments");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "endpoint_policy_baselines");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "endpoint_local_group_members");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "application_services");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "containers");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "identity_stores");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "policies");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "policy_settings");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "policy_target_links");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "access_control_evidence");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "cloud_tenants");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "business_processes");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "external_organizations");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "cross_tenant_access_policies");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "cross_tenant_access_events");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "observed_entity_snapshots");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "databases");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "file_shares");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "collaboration_sites");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "collaboration_channels");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "document_libraries");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "application_dependencies");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "application_repository_links");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "application_service_dependencies");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "application_service_hostings");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "device_software_installations");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "server_software_installations");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "application_tenant_links");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "application_business_process_links");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "application_counterparty_links");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "business_process_counterparty_links");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "group_memberships");
            Assert.Contains(manifest.Artifacts, a => a.LogicalName == "repository_access_grants");
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "companies.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "offices.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "applications.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "organizational_units.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "accounts.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "groups.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "containers.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "devices.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "servers.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "software_packages.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "endpoint_administrative_assignments.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "endpoint_policy_baselines.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "endpoint_local_group_members.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "application_services.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "identity_stores.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "policies.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "policy_settings.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "access_control_evidence.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "cloud_tenants.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "business_processes.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "external_organizations.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "cross_tenant_access_policies.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "cross_tenant_access_events.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "observed_entity_snapshots.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "databases.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "file_shares.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "collaboration_sites.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "collaboration_channels.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "document_libraries.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "links", "application_dependencies.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "links", "application_repository_links.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "links", "application_service_dependencies.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "links", "application_service_hostings.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "links", "device_software_installations.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "links", "server_software_installations.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "links", "application_tenant_links.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "links", "application_business_process_links.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "links", "application_counterparty_links.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "links", "business_process_counterparty_links.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "links", "policy_target_links.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "links", "group_memberships.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "links", "repository_access_grants.json")));

            var accountsJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "accounts.json"));
            var containersJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "containers.json"));
            var identityStoresJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "identity_stores.json"));
            var policiesJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "policies.json"));
            var policySettingsJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "policy_settings.json"));
            var accessControlJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "access_control_evidence.json"));
            var crossTenantPoliciesJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "cross_tenant_access_policies.json"));
            var crossTenantEventsJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "cross_tenant_access_events.json"));
            var softwarePackagesJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "software_packages.json"));
            var deviceSoftwareJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "links", "device_software_installations.json"));
            var policyTargetsJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "links", "policy_target_links.json"));

            Assert.Contains("entitlement_package_name", accountsJson);
            Assert.Contains("last_logon", accountsJson);
            Assert.Contains("when_created", accountsJson);
            Assert.Contains("when_modified", accountsJson);
            Assert.Contains("application_type", File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "applications.json")));
            Assert.Contains("deployment_type", File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "applications.json")));
            Assert.Contains("DirectoryDomain", containersJson);
            Assert.Contains("blocks_policy_inheritance", containersJson);
            Assert.Contains("contoso.com", identityStoresJson);
            Assert.Contains("contoso.onmicrosoft.com", File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "cloud_tenants.json")));
            Assert.Contains("Default Domain Policy", policiesJson);
            Assert.Contains("policy_guid", policiesJson);
            Assert.Contains("11111111-2222-5333-8444-555555555555", policiesJson);
            Assert.Contains("MinimumPasswordLength", policySettingsJson);
            Assert.Contains("policy_path", policySettingsJson);
            Assert.Contains("when_created", policySettingsJson);
            Assert.Contains("when_modified", policySettingsJson);
            Assert.Contains("observed_at", policySettingsJson);
            Assert.Contains("retrieved_at", policySettingsJson);
            Assert.Contains(@"Computer Configuration\\Windows Settings\\Account Policies\\Password Policy", policySettingsJson);
            Assert.Contains("Linked", policyTargetsJson);
            Assert.Contains("WmiQuery", policyTargetsJson);
            Assert.Contains("false", policyTargetsJson);
            Assert.Contains("EditSettings", accessControlJson);
            Assert.Contains("Deny", accessControlJson);
            Assert.Contains("inheritance_source_id", accessControlJson);
            Assert.Contains("LIB-001", accessControlJson);
            Assert.Contains("previous_invited_by_account_id", accountsJson);
            Assert.Contains("allowed_resource_scope", crossTenantPoliciesJson);
            Assert.Contains("event_category", crossTenantEventsJson);
            Assert.Contains("Microsoft Defender for Endpoint", softwarePackagesJson);
            Assert.Contains("DEV-001", deviceSoftwareJson);
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void Export_Writes_Cmdb_Artifacts()
    {
        var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(temp);

        try
        {
            var coordinator = new WorldExportCoordinator(
                new NormalizedEntityTableProvider(),
                new NormalizedLinkTableProvider(),
                new JsonArtifactWriter(),
                new ExportManifestBuilder(),
                new ExportSummaryBuilder(),
                new ExportPathResolver());

            var manifest = coordinator.Export(
                new GenerationResult
                {
                    World = new SyntheticEnterpriseWorld
                    {
                        ConfigurationItems =
                        {
                            new ConfigurationItem
                            {
                                Id = "CI-001",
                                CompanyId = "CO-001",
                                CiKey = "application:APP-001",
                                Name = "Contoso ERP",
                                DisplayName = "Contoso ERP",
                                CiType = "Application",
                                CiClass = "HybridApplication",
                                SourceEntityType = "Application",
                                SourceEntityId = "APP-001",
                                Manufacturer = "Contoso",
                                Vendor = "Contoso",
                                Environment = "Production",
                                OperationalStatus = "Active",
                                LifecycleStatus = "InService",
                                BusinessOwnerPersonId = "PER-001",
                                TechnicalOwnerPersonId = "PER-002",
                                SupportTeamId = "TEAM-001",
                                OwningDepartmentId = "DEP-001",
                                OwningLobId = "BU-001",
                                ServiceTier = "Tier1",
                                ServiceClassification = "BusinessApplication",
                                BusinessCriticality = "High",
                                DataSensitivity = "Confidential",
                                MaintenanceWindow = new MaintenanceWindowDefinition
                                {
                                    DayOfWeek = "Saturday",
                                    StartTimeLocal = "20:00",
                                    DurationMinutes = 120,
                                    TimeZone = "America/Chicago",
                                    Frequency = "Weekly"
                                }
                            }
                        },
                        CmdbSourceRecords =
                        {
                            new CmdbSourceRecord
                            {
                                Id = "CMS-001",
                                CompanyId = "CO-001",
                                SourceSystem = "CMDB",
                                SourceRecordId = "CMDB-APP-001",
                                CiType = "Application",
                                CiClass = "HybridApplication",
                                Name = "Contoso ERP",
                                DisplayName = "Contoso ERP",
                                ObservedBusinessOwner = "Jane Owner",
                                ObservedTechnicalOwner = "John Engineer",
                                ObservedServiceTier = "Tier1",
                                ObservedServiceClassification = "BusinessApplication",
                                ObservedBusinessCriticality = "High",
                                ObservedMaintenanceWindow = "Saturday 20:00 (120m America/Chicago)",
                                MatchStatus = "Matched",
                                Confidence = "Medium",
                                LastSeen = DateTimeOffset.Parse("2026-04-12T12:00:00Z"),
                                LastImported = DateTimeOffset.Parse("2026-04-13T12:00:00Z")
                            }
                        },
                        ConfigurationItemRelationships =
                        {
                            new ConfigurationItemRelationship
                            {
                                Id = "CIR-001",
                                CompanyId = "CO-001",
                                SourceConfigurationItemId = "CI-001",
                                TargetConfigurationItemId = "CI-002",
                                RelationshipType = "DependsOn",
                                IsPrimary = false,
                                Confidence = "High",
                                SourceEvidence = "HTTPS",
                                Notes = "Identity"
                            }
                        },
                        CmdbSourceLinks =
                        {
                            new CmdbSourceLink
                            {
                                Id = "CMSL-001",
                                CompanyId = "CO-001",
                                SourceRecordId = "CMS-001",
                                ConfigurationItemId = "CI-001",
                                LinkType = "Matched",
                                MatchMethod = "SyntheticProjection",
                                Confidence = "Medium"
                            }
                        },
                        CmdbSourceRelationships =
                        {
                            new CmdbSourceRelationship
                            {
                                Id = "CMSR-001",
                                CompanyId = "CO-001",
                                SourceSystem = "CMDB",
                                SourceRelationshipId = "CMDB-REL-001",
                                SourceRecordId = "CMS-001",
                                TargetRecordId = "CMS-002",
                                RelationshipType = "DependsOn",
                                IsPrimary = false,
                                Confidence = "Medium",
                                Status = "Active"
                            }
                        }
                    },
                    Statistics = new GenerationStatistics()
                },
                new ExportRequest
                {
                    Format = ExportSerializationFormat.Json,
                    OutputPath = temp
                });

            Assert.Contains(manifest.Artifacts, artifact => artifact.LogicalName == "configuration_items");
            Assert.Contains(manifest.Artifacts, artifact => artifact.LogicalName == "cmdb_source_records");
            Assert.Contains(manifest.Artifacts, artifact => artifact.LogicalName == "configuration_item_relationships");
            Assert.Contains(manifest.Artifacts, artifact => artifact.LogicalName == "cmdb_source_links");
            Assert.Contains(manifest.Artifacts, artifact => artifact.LogicalName == "cmdb_source_relationships");
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "configuration_items.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "cmdb_source_records.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "links", "configuration_item_relationships.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "links", "cmdb_source_links.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "links", "cmdb_source_relationships.json")));

            var configurationItemsJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "configuration_items.json"));
            var sourceRecordsJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "cmdb_source_records.json"));
            var sourceLinksJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "links", "cmdb_source_links.json"));
            var sourceRelationshipsJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "links", "cmdb_source_relationships.json"));

            Assert.Contains("maintenance_window_day", configurationItemsJson);
            Assert.Contains("Tier1", configurationItemsJson);
            Assert.Contains("observed_business_owner", sourceRecordsJson);
            Assert.Contains("SyntheticProjection", sourceLinksJson);
            Assert.Contains("CMDB-REL-001", sourceRelationshipsJson);
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    // dtj58.2 / DataGen PR 19: a table that belongs to an opt-in option is not written when the world has no rows for it, so a world
    // generated without the option exports exactly the files 0.15.0 wrote and its content hashes do not move.
    [Fact]
    public void Export_Omits_The_Directory_Trusts_Table_When_There_Are_No_Trusts_And_Writes_It_When_There_Are()
    {
        foreach (var withTrust in new[] { false, true })
        {
            var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(temp);
            try
            {
                var coordinator = new WorldExportCoordinator(
                    new NormalizedEntityTableProvider(), new NormalizedLinkTableProvider(), new JsonArtifactWriter(),
                    new ExportManifestBuilder(), new ExportSummaryBuilder(), new ExportPathResolver());
                var world = new SyntheticEnterpriseWorld { Companies = { new Company { Id = "CO-001", Name = "Contoso", PrimaryDomain = "contoso.test" } } };
                if (withTrust) { world.DirectoryTrusts.Add(new DirectoryTrust { Id = "TRU-001", SourceIdentityStoreId = "IDS-001", TargetIdentityStoreId = "IDS-002" }); }
                var manifest = coordinator.Export(
                    new GenerationResult { World = world, Statistics = new GenerationStatistics { } },
                    new ExportRequest { Format = ExportSerializationFormat.Json, OutputPath = temp, IncludeManifest = true, IncludeSummary = true });
                var file = Path.Combine(manifest.OutputPath, "entities", "directory_trusts.json");
                Assert.Equal(withTrust, manifest.Artifacts.Any(a => a.LogicalName == "directory_trusts"));
                Assert.Equal(withTrust, File.Exists(file));
                Assert.Contains(manifest.Artifacts, a => a.LogicalName == "companies");   // instrument: the manifest does list tables
                if (withTrust) { Assert.Contains("TRU-001", File.ReadAllText(file)); }
            }
            finally { Directory.Delete(temp, true); }
        }
    }

    // 0.16.0 SID columns belong to opt-in options: left out entirely when no account or group has a value, so an all-off export is byte-identical.
    [Fact]
    public void Export_Leaves_Out_The_Sid_Columns_And_Principal_Table_Unless_A_Sid_Option_Produced_Values()
    {
        foreach (var withSids in new[] { false, true })
        {
            var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            Directory.CreateDirectory(temp);
            try
            {
                var coordinator = new WorldExportCoordinator(
                    new NormalizedEntityTableProvider(), new NormalizedLinkTableProvider(), new JsonArtifactWriter(),
                    new ExportManifestBuilder(), new ExportSummaryBuilder(), new ExportPathResolver());
                var world = new SyntheticEnterpriseWorld { Companies = { new Company { Id = "CO-001", Name = "Contoso", PrimaryDomain = "contoso.test" } } };
                world.Accounts.Add(new DirectoryAccount { Id = "ACT-1", CompanyId = "CO-001", ObjectSid = withSids ? "S-1-5-21-1-2-3-1104" : null, SidHistory = withSids ? new[] { "S-1-5-21-9-9-9-1100", "S-1-5-21-9-9-9-1101" } : null });
                world.Groups.Add(new DirectoryGroup { Id = "GRP-1", CompanyId = "CO-001", Sid = withSids ? "S-1-5-21-1-2-3-1105" : null });
                if (withSids) { world.ForeignSecurityPrincipals.Add(new ForeignSecurityPrincipal { Id = "FSP-000001", CompanyId = "CO-001", IdentityStoreId = "IDS-1", Sid = "S-1-5-21-7-7-7-1104" }); }
                var manifest = coordinator.Export(
                    new GenerationResult { World = world, Statistics = new GenerationStatistics { } },
                    new ExportRequest { Format = ExportSerializationFormat.Json, OutputPath = temp, IncludeManifest = true, IncludeSummary = true });
                var accounts = File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "accounts.json"));
                var groups = File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "groups.json"));
                Assert.Equal(withSids, accounts.Contains("object_sid", StringComparison.Ordinal));
                Assert.Equal(withSids, accounts.Contains("sid_history", StringComparison.Ordinal));
                Assert.Equal(withSids, groups.Contains("\"sid\"", StringComparison.Ordinal));
                Assert.Equal(withSids, manifest.Artifacts.Single(a => a.LogicalName == "accounts").Columns.Contains("object_sid"));
                Assert.Equal(withSids, File.Exists(Path.Combine(manifest.OutputPath, "entities", "foreign_security_principals.json")));
                Assert.Contains("\"id\"", accounts, StringComparison.Ordinal);   // instrument: the other columns are still written
                if (withSids) { Assert.Contains("S-1-5-21-9-9-9-1100;S-1-5-21-9-9-9-1101", accounts, StringComparison.Ordinal); }
            }
            finally { Directory.Delete(temp, true); }
        }
    }

    [Fact]
    public void Export_Writes_Active_Directory_Site_And_Subnet_Artifacts()
    {
        var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(temp);

        try
        {
            var coordinator = new WorldExportCoordinator(
                new NormalizedEntityTableProvider(),
                new NormalizedLinkTableProvider(),
                new JsonArtifactWriter(),
                new ExportManifestBuilder(),
                new ExportSummaryBuilder(),
                new ExportPathResolver());

            var manifest = coordinator.Export(
                new GenerationResult
                {
                    World = new SyntheticEnterpriseWorld
                    {
                        Companies = { new Company { Id = "CO-001", Name = "Contoso", PrimaryDomain = "contoso.test" } },
                        Offices =
                        {
                            new Office
                            {
                                Id = "OFF-001",
                                CompanyId = "CO-001",
                                Name = "New York Headquarters",
                                Region = "North America",
                                Country = "United States",
                                StateOrProvince = "New York",
                                City = "New York",
                                PostalCode = "10001",
                                TimeZone = "America/New_York",
                                BusinessPhone = "+1 212 555 0100",
                                IsHeadquarters = true,
                                Latitude = "40.7128",
                                Longitude = "-74.0060",
                                Geocoded = true
                            }
                        },
                        IdentityStores =
                        {
                            new IdentityStore
                            {
                                Id = "IDS-001",
                                CompanyId = "CO-001",
                                Name = "Contoso Active Directory",
                                StoreType = "ActiveDirectory",
                                PrimaryDomain = "contoso.test"
                            }
                        },
                        ActiveDirectorySites =
                        {
                            new ActiveDirectorySite
                            {
                                Id = "ADS-001",
                                CompanyId = "CO-001",
                                IdentityStoreId = "IDS-001",
                                Name = "US-NEWYOR-HQ",
                                SiteType = "PhysicalOffice",
                                SiteRole = "Hub",
                                OfficeId = "OFF-001",
                                Region = "North America",
                                Country = "United States",
                                City = "New York",
                                IsPrimaryHub = true
                            }
                        },
                        ActiveDirectorySiteLinks =
                        {
                            new ActiveDirectorySiteLink
                            {
                                Id = "ADL-001",
                                CompanyId = "CO-001",
                                IdentityStoreId = "IDS-001",
                                Name = "CONTOSO-DEFAULT-IP-LINK",
                                TopologyStyle = "FullMesh",
                                Transport = "IP",
                                Cost = 100,
                                ReplicationIntervalMinutes = 180
                            }
                        },
                        ActiveDirectorySiteLinkMemberships =
                        {
                            new ActiveDirectorySiteLinkMembership
                            {
                                Id = "SLM-001",
                                SiteLinkId = "ADL-001",
                                SiteId = "ADS-001",
                                MemberOrder = 1
                            }
                        },
                        NetworkSubnets =
                        {
                            new NetworkSubnet
                            {
                                Id = "SUB-001",
                                CompanyId = "CO-001",
                                IdentityStoreId = "IDS-001",
                                ActiveDirectorySiteId = "ADS-001",
                                Name = "NEWYOR-B1-F1-WS",
                                AddressCidr = "10.20.0.0/24",
                                GatewayAddress = "10.20.0.1",
                                UsableStartAddress = "10.20.0.10",
                                UsableEndAddress = "10.20.0.249",
                                SubnetType = "Workstation",
                                LocationType = "Office",
                                OfficeId = "OFF-001",
                                Region = "North America",
                                Country = "United States",
                                City = "New York",
                                BuildingLabel = "Building 1",
                                FloorLabel = "Floor 1",
                                SegmentLabel = "B1-F1",
                                VlanId = "100",
                                IsDhcpScope = true
                            }
                        },
                        Devices =
                        {
                            new ManagedDevice
                            {
                                Id = "DEV-001",
                                CompanyId = "CO-001",
                                DeviceType = "Workstation",
                                Hostname = "WS-CONTOSO-001",
                                AssetTag = "AT-001",
                                SerialNumber = "SN-001",
                                Manufacturer = "Dell",
                                Model = "Latitude 7450",
                                OperatingSystem = "Windows 11 Enterprise",
                                OperatingSystemVersion = "23H2",
                                AssignedOfficeId = "OFF-001",
                                ActiveDirectorySiteId = "ADS-001",
                                NetworkSubnetId = "SUB-001",
                                IpAddress = "10.20.0.10"
                            }
                        },
                        Servers =
                        {
                            new ServerAsset
                            {
                                Id = "SRV-001",
                                CompanyId = "CO-001",
                                Hostname = "SRV-CONTOSO-APP-001",
                                ServerRole = "Application Server",
                                Environment = "Production",
                                OperatingSystem = "Windows Server",
                                OperatingSystemVersion = "2022",
                                OfficeId = "OFF-001",
                                HostingLocationType = "Cloud",
                                CloudProvider = "Azure",
                                CloudRegion = "eastus2",
                                ActiveDirectorySiteId = "ADS-001",
                                NetworkSubnetId = "SUB-001",
                                IpAddress = "10.20.0.20",
                                OwnerTeamId = "TEAM-001"
                            }
                        }
                    },
                    Statistics = new GenerationStatistics
                    {
                        CompanyCount = 1,
                        OfficeCount = 1,
                        DeviceCount = 2,
                        ActiveDirectorySiteCount = 1,
                        SiteLinkCount = 1,
                        NetworkSubnetCount = 1
                    }
                },
                new ExportRequest
                {
                    Format = ExportSerializationFormat.Json,
                    OutputPath = temp,
                    IncludeManifest = true,
                    IncludeSummary = true
                });

            Assert.Contains(manifest.Artifacts, artifact => artifact.LogicalName == "active_directory_sites");
            Assert.Contains(manifest.Artifacts, artifact => artifact.LogicalName == "active_directory_site_links");
            Assert.Contains(manifest.Artifacts, artifact => artifact.LogicalName == "active_directory_site_link_memberships");
            Assert.Contains(manifest.Artifacts, artifact => artifact.LogicalName == "network_subnets");
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "active_directory_sites.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "active_directory_site_links.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "active_directory_site_link_memberships.json")));
            Assert.True(File.Exists(Path.Combine(manifest.OutputPath, "entities", "network_subnets.json")));

            var devicesJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "devices.json"));
            var serversJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "servers.json"));
            var subnetsJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "network_subnets.json"));
            var sitesJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "active_directory_sites.json"));

            Assert.Contains("active_directory_site_id", devicesJson);
            Assert.Contains("network_subnet_id", devicesJson);
            Assert.Contains("ip_address", devicesJson);
            Assert.Contains("hosting_location_type", serversJson);
            Assert.Contains("cloud_provider", serversJson);
            Assert.Contains("cloud_region", serversJson);
            Assert.Contains("10.20.0.0/24", subnetsJson);
            Assert.Contains("US-NEWYOR-HQ", sitesJson);
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void Export_Writes_Office_StreetAddress_Field()
    {
        var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(temp);

        try
        {
            var coordinator = new WorldExportCoordinator(
                new NormalizedEntityTableProvider(),
                new NormalizedLinkTableProvider(),
                new JsonArtifactWriter(),
                new ExportManifestBuilder(),
                new ExportSummaryBuilder(),
                new ExportPathResolver());

            var manifest = coordinator.Export(
                new GenerationResult
                {
                    World = new SyntheticEnterpriseWorld
                    {
                        Offices =
                        {
                            new Office
                            {
                                Id = "OFF-001",
                                CompanyId = "CO-001",
                                Name = "London Headquarters",
                                Region = "Europe",
                                Country = "United Kingdom",
                                StateOrProvince = "England",
                                City = "London",
                                PostalCode = "W1B",
                                TimeZone = "Europe/London",
                                AddressMode = "Hybrid",
                                BuildingNumber = "585",
                                StreetName = "Enterprise Way",
                                FloorOrSuite = "Suite 125",
                                BusinessPhone = "+44 8954 826537",
                                IsHeadquarters = true
                            }
                        }
                    },
                    Statistics = new GenerationStatistics()
                },
                new ExportRequest
                {
                    Format = ExportSerializationFormat.Json,
                    OutputPath = temp
                });

            var officesJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "offices.json"));

            Assert.Contains("street_address", officesJson);
            Assert.Contains("585 Enterprise Way", officesJson);
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void Export_Masks_Generated_Passwords_By_Default_And_Can_Include_Them_Explicitly()
    {
        var tempMasked = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        var tempIncluded = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(tempMasked);
        Directory.CreateDirectory(tempIncluded);

        try
        {
            var coordinator = new WorldExportCoordinator(
                new NormalizedEntityTableProvider(),
                new NormalizedLinkTableProvider(),
                new JsonArtifactWriter(),
                new ExportManifestBuilder(),
                new ExportSummaryBuilder(),
                new ExportPathResolver());

            var result = new GenerationResult
            {
                World = new SyntheticEnterpriseWorld
                {
                    Accounts =
                    {
                        new DirectoryAccount
                        {
                            Id = "ACT-001",
                            CompanyId = "CO-001",
                            AccountType = "User",
                            SamAccountName = "jdoe001",
                            UserPrincipalName = "john.doe@contoso.test",
                            DistinguishedName = "CN=John Doe,OU=Users,OU=Corp,DC=contoso,DC=test",
                            OuId = "OU-001",
                            Enabled = true,
                            MfaEnabled = true,
                            GeneratedPassword = "Abc!2345Def$"
                        }
                    }
                },
                Statistics = new GenerationStatistics()
            };

            var maskedManifest = coordinator.Export(result, new ExportRequest
            {
                Format = ExportSerializationFormat.Json,
                OutputPath = tempMasked,
                CredentialExportMode = CredentialExportMode.Masked
            });

            var includedManifest = coordinator.Export(result, new ExportRequest
            {
                Format = ExportSerializationFormat.Json,
                OutputPath = tempIncluded,
                CredentialExportMode = CredentialExportMode.IncludeGenerated
            });

            var maskedJson = File.ReadAllText(Path.Combine(maskedManifest.OutputPath, "entities", "accounts.json"));
            var includedJson = File.ReadAllText(Path.Combine(includedManifest.OutputPath, "entities", "accounts.json"));

            Assert.Contains("[MASKED:12]", maskedJson);
            Assert.DoesNotContain("Abc!2345Def$", maskedJson);
            Assert.Contains("Abc!2345Def$", includedJson);
        }
        finally
        {
            Directory.Delete(tempMasked, true);
            Directory.Delete(tempIncluded, true);
        }
    }

    [Fact]
    public void Export_Writes_Network_Assets_As_A_First_Class_Entity_Table()
    {
        var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(temp);

        try
        {
            var coordinator = new WorldExportCoordinator(
                new NormalizedEntityTableProvider(),
                new NormalizedLinkTableProvider(),
                new JsonArtifactWriter(),
                new ExportManifestBuilder(),
                new ExportSummaryBuilder(),
                new ExportPathResolver());

            var manifest = coordinator.Export(
                new GenerationResult
                {
                    World = new SyntheticEnterpriseWorld
                    {
                        NetworkAssets =
                        {
                            new NetworkAsset
                            {
                                Id = "NET-001",
                                CompanyId = "CO-001",
                                Hostname = "FW-CONTOS-LONDON-001",
                                AssetType = "Firewall",
                                OfficeId = "OFF-001",
                                Vendor = "Palo Alto",
                                Model = "PA-3410"
                            }
                        }
                    },
                    Statistics = new GenerationStatistics()
                },
                new ExportRequest
                {
                    Format = ExportSerializationFormat.Json,
                    OutputPath = temp
                });

            var jsonPath = Directory.GetFiles(manifest.OutputPath, "network_assets.json", SearchOption.AllDirectories).Single();
            var json = File.ReadAllText(jsonPath);

            Assert.Contains("FW-CONTOS-LONDON-001", json);
            Assert.Contains("\"asset_type\": \"Firewall\"", json);
            Assert.Contains("\"vendor\": \"Palo Alto\"", json);
            Assert.Contains("\"model\": \"PA-3410\"", json);
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void Export_Writes_Connection_Observations_As_Core_Enterprise_Facts()
    {
        var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(temp);

        try
        {
            var coordinator = new WorldExportCoordinator(
                new NormalizedEntityTableProvider(),
                new NormalizedLinkTableProvider(),
                new JsonArtifactWriter(),
                new ExportManifestBuilder(),
                new ExportSummaryBuilder(),
                new ExportPathResolver());

            var manifest = coordinator.Export(
                new GenerationResult
                {
                    World = new SyntheticEnterpriseWorld
                    {
                        ConnectionObservations =
                        {
                            new ConnectionObservation
                            {
                                Id = "CONN-001",
                                CompanyId = "CO-001",
                                SourceServerId = "SRV-APP-001",
                                TargetServerId = "SRV-SQL-001",
                                TargetRepositoryId = "DB-001",
                                ObservationKind = "DatabaseConnection",
                                RemotePort = 1433,
                                Protocol = "TDS",
                                ProcessName = "w3wp.exe",
                                ObservationCount = 12,
                                Confidence = "High"
                            }
                        }
                    },
                    Statistics = new GenerationStatistics()
                },
                new ExportRequest
                {
                    Format = ExportSerializationFormat.Json,
                    OutputPath = temp
                });

            var jsonPath = Directory.GetFiles(manifest.OutputPath, "connection_observations.json", SearchOption.AllDirectories).Single();
            var json = File.ReadAllText(jsonPath);

            Assert.Contains("\"id\": \"CONN-001\"", json);
            Assert.Contains("\"observation_kind\": \"DatabaseConnection\"", json);
            Assert.Contains("\"remote_port\": 1433", json);
            Assert.Contains("\"observation_count\": 12", json);
            Assert.Contains(manifest.Artifacts, artifact => artifact.LogicalName == "connection_observations");
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void Export_Writes_Plugin_Generated_Record_And_Relationship_Artifacts()
    {
        var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(temp);

        try
        {
            var coordinator = new WorldExportCoordinator(
                new NormalizedEntityTableProvider(),
                new NormalizedLinkTableProvider(),
                new JsonArtifactWriter(),
                new ExportManifestBuilder(),
                new ExportSummaryBuilder(),
                new ExportPathResolver());

            var manifest = coordinator.Export(
                new GenerationResult
                {
                    World = new SyntheticEnterpriseWorld
                    {
                        PluginRecords =
                        {
                            new PluginGeneratedRecord
                            {
                                Id = "PLUGIN-001",
                                PluginCapability = "FirstParty.ITSM",
                                RecordType = "ItsmTicket",
                                AssociatedEntityType = "Company",
                                AssociatedEntityId = "CO-001",
                                Properties = new(StringComparer.OrdinalIgnoreCase)
                                {
                                    ["TicketNumber"] = "INC1001",
                                    ["QueueName"] = "Corporate IT Service Desk"
                                },
                                JsonPayload = "{\"ticket\":true}"
                            },
                            new PluginGeneratedRecord
                            {
                                Id = "PLUGIN-002",
                                PluginCapability = "FirstParty.ITSM",
                                RecordType = "ItsmQueueOwnership",
                                AssociatedEntityType = "Team",
                                AssociatedEntityId = "TEAM-001",
                                Properties = new(StringComparer.OrdinalIgnoreCase)
                                {
                                    ["relationship_type"] = "queue_owned_by_team",
                                    ["source_entity_type"] = "ItsmQueue",
                                    ["source_entity_id"] = "ITSM-QUEUE-CO-001",
                                    ["target_entity_type"] = "Team",
                                    ["target_entity_id"] = "TEAM-001"
                                },
                                JsonPayload = "{\"relationship\":true}"
                            }
                        }
                    },
                    Statistics = new GenerationStatistics()
                },
                new ExportRequest
                {
                    Format = ExportSerializationFormat.Json,
                    OutputPath = temp
                });

            Assert.Contains(manifest.Artifacts, artifact => artifact.LogicalName == "plugin_generated_records");
            Assert.Contains(manifest.Artifacts, artifact => artifact.LogicalName == "plugin_generated_relationships");

            var recordsJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "plugin_generated_records.json"));
            var relationshipsJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "links", "plugin_generated_relationships.json"));

            Assert.Contains("INC1001", recordsJson);
            Assert.Contains("FirstParty.ITSM", recordsJson);
            Assert.Contains("queue_owned_by_team", relationshipsJson);
            Assert.Contains("ITSM-QUEUE-CO-001", relationshipsJson);
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void Export_Writes_Temporal_Event_And_Snapshot_Artifacts()
    {
        var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(temp);

        try
        {
            var coordinator = new WorldExportCoordinator(
                new NormalizedEntityTableProvider(),
                new NormalizedLinkTableProvider(),
                new JsonArtifactWriter(),
                new ExportManifestBuilder(),
                new ExportSummaryBuilder(),
                new ExportPathResolver());

            var manifest = coordinator.Export(
                new GenerationResult
                {
                    World = new SyntheticEnterpriseWorld(),
                    Temporal = new TemporalSimulationResult
                    {
                        Timeline = new TimelineProfile
                        {
                            Enabled = true,
                            StartAtUtc = "2026-01-01T00:00:00Z",
                            DurationDays = 30,
                            SnapshotDays = new() { 0, 15, 30 }
                        },
                        Events =
                        {
                            new TemporalEventRecord
                            {
                                Id = "EVT-000001",
                                EventType = "person.hired",
                                EntityType = "Person",
                                EntityId = "PERS-001",
                                RelatedEntityType = "Department",
                                RelatedEntityId = "DEPT-001",
                                OccurredAt = DateTimeOffset.Parse("2026-01-02T09:30:00Z"),
                                Properties = new(StringComparer.OrdinalIgnoreCase)
                                {
                                    ["employment_type"] = "Employee",
                                    ["title"] = "Engineer"
                                }
                            }
                        },
                        Snapshots =
                        {
                            new TemporalSnapshotDescriptor
                            {
                                Id = "SNP-001",
                                Name = "Initial",
                                SnapshotAt = DateTimeOffset.Parse("2026-01-01T00:00:00Z"),
                                SnapshotMode = "AsOfDate",
                                EventCountThroughSnapshot = 0
                            },
                            new TemporalSnapshotDescriptor
                            {
                                Id = "SNP-002",
                                Name = "Current",
                                SnapshotAt = DateTimeOffset.Parse("2026-01-31T00:00:00Z"),
                                SnapshotMode = "AsOfDate",
                                EventCountThroughSnapshot = 1
                            }
                        }
                    },
                    Statistics = new GenerationStatistics()
                },
                new ExportRequest
                {
                    Format = ExportSerializationFormat.Json,
                    OutputPath = temp
                });

            Assert.Contains(manifest.Artifacts, artifact => artifact.LogicalName == "temporal_events");
            Assert.Contains(manifest.Artifacts, artifact => artifact.LogicalName == "temporal_snapshots");

            var eventsJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "temporal_events.json"));
            var snapshotsJson = File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "temporal_snapshots.json"));

            Assert.Contains("person.hired", eventsJson);
            Assert.Contains("EVT-000001", eventsJson);
            Assert.Contains("Initial", snapshotsJson);
            Assert.Contains("event_count_through_snapshot", snapshotsJson);
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void Export_Writes_Environment_Role_For_Target_Policy_Slice()
    {
        var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(temp);

        try
        {
            var coordinator = new WorldExportCoordinator(
                new NormalizedEntityTableProvider(),
                new NormalizedLinkTableProvider(),
                new JsonArtifactWriter(),
                new ExportManifestBuilder(),
                new ExportSummaryBuilder(),
                new ExportPathResolver());

            var manifest = coordinator.Export(
                new GenerationResult
                {
                    World = new SyntheticEnterpriseWorld
                    {
                        IdentityStores =
                        {
                            new IdentityStore
                            {
                                Id = "IDS-TARGET",
                                CompanyId = "CO-001",
                                Name = "target.contoso.test",
                                StoreType = "ActiveDirectoryDomain",
                                Provider = "Microsoft",
                                PrimaryDomain = "target.contoso.test",
                                NamingContext = "DC=target,DC=contoso,DC=test",
                                DirectoryMode = "HybridDirectory",
                                AuthenticationModel = "Kerberos",
                                Environment = "Production",
                                EnvironmentRole = "Target",
                                IsPrimary = false
                            }
                        },
                        OrganizationalUnits =
                        {
                            new DirectoryOrganizationalUnit
                            {
                                Id = "OU-TARGET",
                                CompanyId = "CO-001",
                                Name = "Target Workstations",
                                DistinguishedName = "OU=Target Workstations,DC=target,DC=contoso,DC=test",
                                Purpose = "Target managed workstations",
                                EnvironmentRole = "Target"
                            }
                        },
                        Containers =
                        {
                            new EnvironmentContainer
                            {
                                Id = "CNT-TARGET",
                                CompanyId = "CO-001",
                                Name = "Target Workstations",
                                ContainerType = "OrganizationalUnit",
                                Platform = "ActiveDirectory",
                                ContainerPath = "OU=Target Workstations,DC=target,DC=contoso,DC=test",
                                Purpose = "Target managed workstations",
                                Environment = "Production",
                                EnvironmentRole = "Target",
                                IdentityStoreId = "IDS-TARGET",
                                SourceEntityType = "DirectoryOrganizationalUnit",
                                SourceEntityId = "OU-TARGET"
                            }
                        },
                        Policies =
                        {
                            new PolicyRecord
                            {
                                Id = "POL-TARGET",
                                CompanyId = "CO-001",
                                PolicyGuid = "aaaaaaaa-bbbb-5ccc-8ddd-eeeeeeeeeeee",
                                Name = "Target Workstation Security Baseline",
                                PolicyType = "GroupPolicyObject",
                                Platform = "ActiveDirectory",
                                Category = "TargetEnvironment",
                                Environment = "Production",
                                EnvironmentRole = "Target",
                                Status = "Enabled",
                                Description = "Modeled target workstation baseline.",
                                IdentityStoreId = "IDS-TARGET"
                            }
                        },
                        PolicySettings =
                        {
                            new PolicySettingRecord
                            {
                                Id = "PST-TARGET",
                                CompanyId = "CO-001",
                                PolicyId = "POL-TARGET",
                                SettingName = "MinimumPasswordLength",
                                SettingCategory = "PasswordPolicy",
                                PolicyPath = @"Computer Configuration\Windows Settings\Account Policies\Password Policy",
                                ValueType = "Integer",
                                ConfiguredValue = "14",
                                Source = "GPO",
                                Behavior = "PasswordPolicy",
                                EnvironmentRole = "Target"
                            }
                        },
                        PolicyTargetLinks =
                        {
                            new PolicyTargetLink
                            {
                                Id = "PTL-TARGET",
                                CompanyId = "CO-001",
                                PolicyId = "POL-TARGET",
                                TargetType = "Container",
                                TargetId = "CNT-TARGET",
                                AssignmentMode = "Linked",
                                EnvironmentRole = "Target",
                                LinkEnabled = true,
                                IsEnforced = true,
                                LinkOrder = 1
                            }
                        }
                    },
                    Statistics = new GenerationStatistics()
                },
                new ExportRequest
                {
                    Format = ExportSerializationFormat.Json,
                    OutputPath = temp
                });

            Assert.Contains("\"environment_role\": \"Target\"", File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "identity_stores.json")));
            Assert.Contains("\"environment_role\": \"Target\"", File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "organizational_units.json")));
            Assert.Contains("\"environment_role\": \"Target\"", File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "containers.json")));
            Assert.Contains("\"environment_role\": \"Target\"", File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "policies.json")));
            Assert.Contains("\"environment_role\": \"Target\"", File.ReadAllText(Path.Combine(manifest.OutputPath, "entities", "policy_settings.json")));
            Assert.Contains("\"environment_role\": \"Target\"", File.ReadAllText(Path.Combine(manifest.OutputPath, "links", "policy_target_links.json")));
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void Export_DerivesDirectoryNameFromSuppliedTimestampSoRepeatedRunsArePathIdentical()
    {
        var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(temp);

        try
        {
            var exportedAt = DateTimeOffset.Parse("2026-07-22T13:45:09Z");

            var first = Export(temp, exportedAt);
            var second = Export(temp, exportedAt, overwrite: true);

            Assert.Equal(first.OutputPath, second.OutputPath);
            Assert.Equal(
                Path.Combine(Path.GetFullPath(temp), "synthetic_enterprise_export_20260722_134509"),
                first.OutputPath);

            // A different export timestamp must still resolve somewhere else, or the name would carry no identity.
            var other = Export(temp, DateTimeOffset.Parse("2026-07-22T13:45:10Z"));
            Assert.NotEqual(first.OutputPath, other.OutputPath);
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void Export_ResolvedRootIsIndependentOfTheLocalTimeZoneOffset()
    {
        var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(temp);

        try
        {
            var resolver = new ExportPathResolver();
            var utc = DateTimeOffset.Parse("2026-07-22T13:45:09Z");
            var sameInstantElsewhere = utc.ToOffset(TimeSpan.FromHours(9));

            Assert.Equal(
                resolver.ResolveRoot(temp, artifactPrefix: null, utc),
                resolver.ResolveRoot(temp, artifactPrefix: null, sameInstantElsewhere));
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void Export_RefusesToWriteIntoAnOccupiedExportRootWithoutOverwrite()
    {
        var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(temp);

        try
        {
            var exportedAt = DateTimeOffset.Parse("2026-07-22T13:45:09Z");
            var first = Export(temp, exportedAt);

            var error = Assert.Throws<IOException>(() => Export(temp, exportedAt));

            Assert.Contains(first.OutputPath, error.Message, StringComparison.Ordinal);
            Assert.Contains("-Overwrite", error.Message, StringComparison.Ordinal);
            // The first export must survive the refusal untouched.
            Assert.True(File.Exists(Path.Combine(first.OutputPath, "manifest.json")));
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void Export_OverwriteReplacesThePreviousExportInsteadOfMergingIntoIt()
    {
        var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(temp);

        try
        {
            var exportedAt = DateTimeOffset.Parse("2026-07-22T13:45:09Z");
            var first = Export(temp, exportedAt);

            // Stand in for an artifact an earlier, larger export wrote that this one does not produce. Merging would
            // leave it behind and yield a tree matching neither export.
            var stalePath = Path.Combine(first.OutputPath, "entities", "retired_table.json");
            File.WriteAllText(stalePath, "[]");

            var second = Export(temp, exportedAt, overwrite: true);

            Assert.Equal(first.OutputPath, second.OutputPath);
            Assert.False(File.Exists(stalePath));
            Assert.True(File.Exists(Path.Combine(second.OutputPath, "manifest.json")));
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    [Fact]
    public void Export_RefusesToOverwriteADirectoryHoldingContentItDidNotExport()
    {
        var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        var root = Path.Combine(temp, "occupied");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, "quarterly-report.xlsx"), "not an export");

        try
        {
            var error = Assert.Throws<IOException>(
                () => Export(temp, DateTimeOffset.Parse("2026-07-22T13:45:09Z"), overwrite: true, artifactPrefix: "occupied"));

            Assert.Contains("quarterly-report.xlsx", error.Message, StringComparison.Ordinal);
            Assert.True(File.Exists(Path.Combine(root, "quarterly-report.xlsx")));
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }

    private static ExportManifestV2 Export(
        string outputPath,
        DateTimeOffset exportedAtUtc,
        bool overwrite = false,
        string? artifactPrefix = null)
    {
        var coordinator = new WorldExportCoordinator(
            new CultureSensitiveEntityTableProvider(),
            new EmptyLinkTableProvider(),
            new JsonArtifactWriter(),
            new ExportManifestBuilder(),
            new ExportSummaryBuilder(),
            new ExportPathResolver());

        return coordinator.Export(new { }, new ExportRequest
        {
            Format = ExportSerializationFormat.Json,
            OutputPath = outputPath,
            ArtifactPrefix = artifactPrefix,
            IncludeManifest = true,
            IncludeSummary = true,
            Overwrite = overwrite,
            ExportedAtUtc = exportedAtUtc
        });
    }

    private sealed class EmptyEntityTableProvider : IEntityTableProvider
    {
        public IReadOnlyList<object> GetDescriptors() => [];
    }

    private sealed class EmptyLinkTableProvider : ILinkTableProvider
    {
        public IReadOnlyList<object> GetDescriptors() => [];
    }

    private sealed class CultureSensitiveEntityTableProvider : IEntityTableProvider
    {
        public IReadOnlyList<object> GetDescriptors()
            =>
            [
                new EntityTableDescriptor<string>
                {
                    LogicalName = "culture_rows",
                    RelativePathStem = "entities/culture_rows",
                    Columns = ["value"],
                    RecordAccessor = _ => ["\u00E4", "z"],
                    RowProjector = value => new Dictionary<string, object?> { ["value"] = value },
                    SortKeySelector = value => value
                }
            ];
    }

    private sealed class StatefulManifestBuilder : IExportManifestBuilder
    {
        public int CallCount { get; private set; }

        public ExportManifestV2 Build(ExportRequest request, IReadOnlyList<ExportArtifactDescriptor> artifacts)
        {
            CallCount++;
            return new ExportManifestV2
            {
                ExportId = $"stateful-{CallCount}",
                SchemaVersion = NormalizedExportSchema.CurrentVersion,
                Format = request.Format,
                Profile = request.Profile,
                ExportedAtUtc = request.ExportedAtUtc,
                OutputPath = request.OutputPath,
                Artifacts = artifacts
            };
        }
    }

    [Fact]
    public void Export_Writes_Collaboration_Topology_Artifacts()
    {
        var temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        var outputRoot = Path.Combine(temp, "topology");
        Directory.CreateDirectory(temp);

        try
        {
            var coordinator = new WorldExportCoordinator(
                new NormalizedEntityTableProvider(),
                new NormalizedLinkTableProvider(),
                new JsonArtifactWriter(),
                new ExportManifestBuilder(),
                new ExportSummaryBuilder(),
                new ExportPathResolver());

            coordinator.Export(
                new GenerationResult
                {
                    World = new SyntheticEnterpriseWorld
                    {
                        CollaborationSites =
                        {
                            new CollaborationSite
                            {
                                Id = "SITE-001",
                                CompanyId = "CO-001",
                                Platform = "Teams",
                                Name = "Operations Workspace",
                                Url = "https://collab.contoso.test/sites/operations",
                                OwnerPersonId = "PER-001",
                                OwnerDepartmentId = "DEP-001",
                                MemberCount = "42",
                                FileCount = "900",
                                TotalSizeGb = "12",
                                PrivacyType = "Private",
                                WorkspaceType = "Department"
                            }
                        },
                        CollaborationChannels =
                        {
                            new CollaborationChannel
                            {
                                Id = "CHAN-001",
                                CompanyId = "CO-001",
                                CollaborationSiteId = "SITE-001",
                                Name = "General",
                                ChannelType = "Standard",
                                MemberCount = "42",
                                MessageCount = "5000",
                                FileCount = "300"
                            }
                        },
                        CollaborationChannelTabs =
                        {
                            new CollaborationChannelTab
                            {
                                Id = "TAB-001",
                                CompanyId = "CO-001",
                                CollaborationChannelId = "CHAN-001",
                                Name = "Files",
                                TabType = "DocumentLibrary",
                                TargetType = "DocumentLibrary",
                                TargetId = "LIB-001",
                                TargetReference = "Documents",
                                Vendor = "Microsoft",
                                IsPinned = true
                            }
                        },
                        DocumentLibraries =
                        {
                            new DocumentLibrary
                            {
                                Id = "LIB-001",
                                CompanyId = "CO-001",
                                CollaborationSiteId = "SITE-001",
                                Name = "Documents",
                                TemplateType = "Documents",
                                ItemCount = "1500",
                                TotalSizeGb = "18",
                                Sensitivity = "Internal"
                            }
                        },
                        SitePages =
                        {
                            new SitePage
                            {
                                Id = "PAGE-001",
                                CompanyId = "CO-001",
                                CollaborationSiteId = "SITE-001",
                                Title = "Operations Workspace Home",
                                PageType = "Home",
                                AuthorPersonId = "PER-001",
                                AssociatedLibraryId = "LIB-001",
                                ViewCount = "900",
                                LastModified = DateTimeOffset.Parse("2026-04-10T12:00:00Z"),
                                PromotedState = "None"
                            }
                        },
                        DocumentFolders =
                        {
                            new DocumentFolder
                            {
                                Id = "FOLDER-001",
                                CompanyId = "CO-001",
                                DocumentLibraryId = "LIB-001",
                                Name = "Shared",
                                Depth = "1",
                                ItemCount = "300",
                                TotalSizeGb = "4",
                                Sensitivity = "Internal"
                            },
                            new DocumentFolder
                            {
                                Id = "FOLDER-002",
                                CompanyId = "CO-001",
                                DocumentLibraryId = "LIB-001",
                                ParentFolderId = "FOLDER-001",
                                Name = "Shared-01",
                                Depth = "2",
                                ItemCount = "120",
                                TotalSizeGb = "2",
                                Sensitivity = "Internal"
                            }
                        }
                    },
                    Statistics = new GenerationStatistics()
                },
                new ExportRequest
                {
                    Format = ExportSerializationFormat.Json,
                    OutputPath = temp,
                    ArtifactPrefix = "topology",
                    IncludeManifest = true,
                    IncludeSummary = false
                });

            Assert.True(File.Exists(Path.Combine(outputRoot, "entities", "collaboration_channel_tabs.json")));
            Assert.True(File.Exists(Path.Combine(outputRoot, "entities", "site_pages.json")));
            Assert.True(File.Exists(Path.Combine(outputRoot, "entities", "document_folders.json")));
            Assert.True(File.Exists(Path.Combine(outputRoot, "links", "collaboration_channel_tab_targets.json")));
            Assert.True(File.Exists(Path.Combine(outputRoot, "links", "site_page_library_links.json")));
            Assert.True(File.Exists(Path.Combine(outputRoot, "links", "document_folder_lineage.json")));
        }
        finally
        {
            Directory.Delete(temp, true);
        }
    }
}
