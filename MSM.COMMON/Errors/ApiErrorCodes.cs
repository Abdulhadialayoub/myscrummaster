namespace MSM.COMMON.Errors;

public static class ApiErrorCodes
{
    public const string ValidationError = "VALIDATION_ERROR";
    public const string BadRequest = "BAD_REQUEST";
    public const string NotFound = "NOT_FOUND";
    public const string Conflict = "CONFLICT";
    public const string AuthInvalidCredentials = "AUTH_INVALID_CREDENTIALS";
    public const string AuthEmailAlreadyExists = "AUTH_EMAIL_ALREADY_EXISTS";
    public const string AuthUnauthorized = "AUTH_UNAUTHORIZED";
    public const string AuthSessionInvalid = "AUTH_SESSION_INVALID";
    public const string AuthTwoFactorRequired = "AUTH_TWO_FACTOR_REQUIRED";
    public const string AuthTwoFactorInvalidCode = "AUTH_TWO_FACTOR_INVALID_CODE";
    public const string AuthTwoFactorChallengeExpired = "AUTH_TWO_FACTOR_CHALLENGE_EXPIRED";
    public const string AuthTwoFactorNotConfigured = "AUTH_TWO_FACTOR_NOT_CONFIGURED";
    public const string AuthTwoFactorAlreadyEnabled = "AUTH_TWO_FACTOR_ALREADY_ENABLED";
    public const string AuthResetCodeInvalid = "AUTH_RESET_CODE_INVALID";
    public const string AuthResetCodeExpired = "AUTH_RESET_CODE_EXPIRED";
    public const string AuthCurrentPasswordInvalid = "AUTH_CURRENT_PASSWORD_INVALID";
    public const string AuthAccountDisabled = "AUTH_ACCOUNT_DISABLED";
    public const string EmailDeliveryFailed = "EMAIL_DELIVERY_FAILED";
    public const string UserNotFound = "USER_NOT_FOUND";
    public const string AdminLastAccountProtected = "ADMIN_LAST_ACCOUNT_PROTECTED";
    public const string AdminOwnAccountProtected = "ADMIN_OWN_ACCOUNT_PROTECTED";
    public const string UserOwnsProject = "USER_OWNS_PROJECT";
    public const string ProjectNotFound = "PROJECT_NOT_FOUND";
    public const string ProjectMemberNotFound = "PROJECT_MEMBER_NOT_FOUND";
    public const string ProjectAccessDenied = "PROJECT_ACCESS_DENIED";
    public const string ProjectRepositoryTaken = "PROJECT_REPOSITORY_TAKEN";
    public const string ProjectInvalidInviteCode = "PROJECT_INVALID_INVITE_CODE";
    public const string ProjectOwnerCannotBeRemoved = "PROJECT_OWNER_CANNOT_BE_REMOVED";
    public const string PlanItemNotFound = "PLAN_ITEM_NOT_FOUND";
    public const string DevOpsNotConfigured = "DEVOPS_NOT_CONFIGURED";
    public const string DevOpsSyncFailed = "DEVOPS_SYNC_FAILED";
    public const string RateLimited = "RATE_LIMITED";
    public const string DatabaseUnavailable = "DATABASE_UNAVAILABLE";
    public const string UpstreamTimeout = "UPSTREAM_TIMEOUT";
    public const string InternalServerError = "INTERNAL_SERVER_ERROR";
}
