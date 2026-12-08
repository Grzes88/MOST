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
}
