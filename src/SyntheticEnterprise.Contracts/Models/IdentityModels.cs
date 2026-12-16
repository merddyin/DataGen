namespace SyntheticEnterprise.Contracts.Models;

public record DirectoryOrganizationalUnit
{
    public string Id { get; init; } = "";
    public string CompanyId { get; init; } = "";
    public string Name { get; init; } = "";
    public string DistinguishedName { get; init; } = "";
    public string? ParentOuId { get; init; }
    public string Purpose { get; init; } = "";
    public string EnvironmentRole { get; init; } = "Source";

    /// <summary>
    /// True when the discretionary access control list on this organizational unit is protected from
    /// inheritance, so no inheritable access control entry set above it reaches it or anything below
    /// it. This is the SE_DACL_PROTECTED bit of the object's own security descriptor.
    ///
    /// It is not Group Policy link inheritance blocking. That is a separate, independent aspect of
    /// the same object, carried on <see cref="EnvironmentContainer.BlocksPolicyInheritance"/>. An
    /// organizational unit may have either, both or neither.
    /// </summary>
    public bool DaclInheritanceProtected { get; init; }
}

public record IdentityStore
{
    public string Id { get; init; } = "";
    public string CompanyId { get; init; } = "";
    public string Name { get; init; } = "";
    public string StoreType { get; init; } = "";
    public string Provider { get; init; } = "";
    public string PrimaryDomain { get; init; } = "";
    public string? NamingContext { get; init; }
    public string DirectoryMode { get; init; } = "";
    public string AuthenticationModel { get; init; } = "";
    public string Environment { get; init; } = "Production";
    public string EnvironmentRole { get; init; } = "Source";
    public bool IsPrimary { get; init; } = true;
    public string? CloudTenantId { get; init; }
}

/// <summary>
/// A foreign security principal: the object a resource forest holds for a member of another, trusted forest. Its common name is the member's
/// SID; groups in the resource forest list it as a member (opt-in, 0.16.0).
/// </summary>
public record ForeignSecurityPrincipal
{
    public string Id { get; init; } = "";

    /// <summary>The company (forest) that holds the object, the resource forest.</summary>
    public string CompanyId { get; init; } = "";
    public string IdentityStoreId { get; init; } = "";

    /// <summary>The SID of the member in its own forest; also the object's common name.</summary>
    public string Sid { get; init; } = "";
}

/// <summary>A trust between two directory forests, each named by the identity store of its primary domain (opt-in, 0.16.0).</summary>
public record DirectoryTrust
{
    public string Id { get; init; } = "";
    public string SourceIdentityStoreId { get; init; } = "";
    public string TargetIdentityStoreId { get; init; } = "";
    public string TrustType { get; init; } = "Forest";
    public string Direction { get; init; } = "Bidirectional";
    public bool IsTransitive { get; init; } = true;
    public bool SelectiveAuthentication { get; init; }
}

public record DirectoryAccount
{
    public string Id { get; init; } = "";
    public string CompanyId { get; init; } = "";

    /// <summary>Security identifier of the account (S-1-5-21-domain-RID). Null unless a scenario option that needs SIDs is on (0.16.0).</summary>
    public string? ObjectSid { get; init; }

    /// <summary>SIDs this account carried from migrated accounts that no longer exist (sIDHistory). Null unless <c>identity.sidHistory</c> is on (0.16.0).</summary>
    public IReadOnlyList<string>? SidHistory { get; init; }
    public string? PersonId { get; init; }
    public string AccountType { get; init; } = "User";
    public string DisplayName { get; init; } = "";

    /// <summary>
    /// Raw given name held on the directory object. Populated only for accounts that stand for a
    /// person; built-in, service, shared mailbox and machine accounts leave this null because such
    /// objects have no given name.
    /// </summary>
    public string? GivenName { get; init; }

    /// <summary>
    /// Raw surname held on the directory object. Populated only for accounts that stand for a
    /// person; built-in, service, shared mailbox and machine accounts leave this null because such
    /// objects have no surname.
    /// </summary>
    public string? Surname { get; init; }

    /// <summary>
    /// Free-text description attribute held on the directory object, stating the purpose the
    /// object serves. Populated for every account class.
    /// </summary>
    public string? Description { get; init; }

    public string SamAccountName { get; init; } = "";
    public string UserPrincipalName { get; init; } = "";
    public string? Mail { get; init; }
    public string? Domain { get; init; }
    public string DistinguishedName { get; init; } = "";
    public string OuId { get; init; } = "";
    public bool Enabled { get; init; } = true;
    public bool Privileged { get; init; }
    public bool MfaEnabled { get; init; } = true;
    public string? EmployeeId { get; init; }
    public string? ManagerAccountId { get; init; }
    public string? GeneratedPassword { get; init; }
    public string PasswordProfile { get; init; } = "Standard";
    public string? AdministrativeTier { get; init; }
    public DateTimeOffset? LastLogon { get; init; }
    public DateTimeOffset? WhenCreated { get; init; }
    public DateTimeOffset? WhenModified { get; init; }
    public DateTimeOffset? PasswordLastSet { get; init; }
    public DateTimeOffset? PasswordExpires { get; init; }
    public bool PasswordNeverExpires { get; init; }
    public bool MustChangePasswordAtNextLogon { get; init; }
    public string UserType { get; init; } = "Member";
    public string IdentityProvider { get; init; } = "HybridDirectory";
    public string? InvitedOrganizationId { get; init; }
    public string? InvitedByAccountId { get; init; }
    public string? HomeTenantDomain { get; init; }
    public string? ResourceTenantDomain { get; init; }
    public string? InvitationStatus { get; init; }
    public DateTimeOffset? InvitationSentAt { get; init; }
    public DateTimeOffset? InvitationRedeemedAt { get; init; }
    public DateTimeOffset? AccessExpiresAt { get; init; }
    public string? GuestLifecycleState { get; init; }
    public string? CrossTenantAccessPolicy { get; init; }
    public string? ExternalAccessCategory { get; init; }
    public string? EntitlementPackageName { get; init; }
    public string? EntitlementAssignmentState { get; init; }
    public DateTimeOffset? LastAccessReviewAt { get; init; }
    public string? AccessReviewStatus { get; init; }
    public string? PreviousInvitedByAccountId { get; init; }
    public DateTimeOffset? SponsorLastChangedAt { get; init; }
}

public record DirectoryGroup
{
    public string Id { get; init; } = "";
    public string CompanyId { get; init; } = "";

    /// <summary>Security identifier of the group. Null unless a scenario option that needs SIDs is on (0.16.0).</summary>
    public string? Sid { get; init; }

    /// <summary>SIDs this group carried from migrated groups that no longer exist (sIDHistory). Null unless <c>identity.sidHistory</c> is on (0.16.0).</summary>
    public IReadOnlyList<string>? SidHistory { get; init; }
    public string Name { get; init; } = "";
    public string GroupType { get; init; } = "Security";
    public string Scope { get; init; } = "Global";
    public bool MailEnabled { get; init; }
    public string DistinguishedName { get; init; } = "";
    public string OuId { get; init; } = "";
    public string Purpose { get; init; } = "";
    public string? AdministrativeTier { get; init; }
}

public record DirectoryGroupMembership
{
    public string Id { get; init; } = "";
    public string GroupId { get; init; } = "";
    public string MemberObjectId { get; init; } = "";
    public string MemberObjectType { get; init; } = "Account";
}

public record IdentityAnomaly
{
    public string Id { get; init; } = "";
    public string CompanyId { get; init; } = "";
    public string Category { get; init; } = "";
    public string Severity { get; init; } = "Medium";
    public string AffectedObjectId { get; init; } = "";
    public string Description { get; init; } = "";
}
