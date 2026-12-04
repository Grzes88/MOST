namespace Most.Core.Errors;

public static class IdentityErrors
{
    /// <summary>Wrong e-mail, wrong password or locked account — deliberately indistinguishable.</summary>
    public const string InvalidCredentials = "identity.invalid_credentials";
    public const string RefreshTokenInvalid = "identity.refresh_token_invalid";
    public const string EmailRequired = "identity.email_required";
    public const string EmailInvalid = "identity.email_invalid";
    public const string EmailTaken = "identity.email_taken";
    public const string DisplayNameRequired = "identity.display_name_required";
    public const string DisplayNameLength = "identity.display_name_length";
    public const string PasswordRequired = "identity.password_required";
    public const string PasswordInvalid = "identity.password_invalid";
    public const string CurrentPasswordRequired = "identity.current_password_required";

    /// <summary>Wrong current password or locked account when changing the password — deliberately indistinguishable.</summary>
    public const string CurrentPasswordInvalid = "identity.current_password_invalid";
    public const string NewPasswordSameAsCurrent = "identity.new_password_same_as_current";
    public const string PreferredLanguageInvalid = "identity.preferred_language_invalid";
    public const string OperatorOnly = "identity.operator_only";
}
