namespace Most.Core.Errors;

public static class WorkspacesErrors
{
    public const string NameRequired = "workspaces.name_required";
    public const string NameLength = "workspaces.name_length";
    public const string SlugInvalid = "workspaces.slug_invalid";
    public const string SlugTaken = "workspaces.slug_taken";
    public const string SlugReserved = "workspaces.slug_reserved";
    public const string IndustryTooLong = "workspaces.industry_too_long";
    public const string DefaultLanguageInvalid = "workspaces.default_language_invalid";
    public const string OwnerRequired = "workspaces.owner_required";
    public const string WorkspaceAccessDenied = "workspaces.workspace_access_denied";
    public const string WorkspaceSuspended = "workspaces.workspace_suspended";
    public const string PermissionDenied = "workspaces.permission_denied";
    public const string LastOwner = "workspaces.last_owner";
    public const string AlreadyMember = "workspaces.already_member";
    public const string RoleInvalid = "workspaces.role_invalid";
    public const string AccountNotFound = "workspaces.account_not_found";
    public const string PermissionChangesRequired = "workspaces.permission_changes_required";
    public const string PermissionInvalid = "workspaces.permission_invalid";
    public const string OwnerRoleRequired = "workspaces.owner_role_required";

    public const string SiteNameRequired = "workspaces.site_name_required";
    public const string SiteNameTooLong = "workspaces.site_name_too_long";
    public const string SiteTaglineTooLong = "workspaces.site_tagline_too_long";
    public const string SiteAccentColorInvalid = "workspaces.site_accent_color_invalid";
    public const string SiteAccentContrastTooLow = "workspaces.site_accent_contrast_too_low";
    public const string SiteContactEmailInvalid = "workspaces.site_contact_email_invalid";
    public const string SiteSocialLinkInvalid = "workspaces.site_social_link_invalid";
    public const string SiteAboutTooLong = "workspaces.site_about_too_long";
    public const string SitePrivacyPolicyTooLong = "workspaces.site_privacy_policy_too_long";
    public const string SiteDomainInvalid = "workspaces.site_domain_invalid";
    public const string SiteDomainTaken = "workspaces.site_domain_taken";
}
