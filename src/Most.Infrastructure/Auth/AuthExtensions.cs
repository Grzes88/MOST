using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Most.Application.Abstractions;
using Most.Core.Errors;
using Most.Infrastructure.DAL;
using Most.Infrastructure.Exceptions;

namespace Most.Infrastructure.Auth;

internal static class AuthExtensions
{
    public const int MaxFailedSignInAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    public const int PasswordMinLength = 8;

    public static IServiceCollection AddAccounts(this IServiceCollection services)
    {
        services
            .AddIdentityCore<UserAccount>(options =>
            {
                options.User.RequireUniqueEmail = true;

                options.Password.RequiredLength = PasswordMinLength;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;

                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = MaxFailedSignInAttempts;
                options.Lockout.DefaultLockoutTimeSpan = LockoutDuration;
            })
            .AddEntityFrameworkStores<MostDbContext>();

        services.AddScoped<IIdentityService, IdentityService>();

        services.AddOptions<BootstrapOperatorOptions>().BindConfiguration(BootstrapOperatorOptions.SectionName);
        services.AddHostedService<BootstrapOperator>();

        return services;
    }

    public static IServiceCollection AddSignInRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        AddPolicyOptions(RateLimitPolicies.SignIn, RateLimitPolicies.SignInDefaultLimit);
        AddPolicyOptions(RateLimitPolicies.Refresh, RateLimitPolicies.RefreshDefaultLimit);
        AddPolicyOptions(RateLimitPolicies.ChangePassword, RateLimitPolicies.ChangePasswordDefaultLimit);
        AddPolicyOptions(RateLimitPolicies.Delivery, RateLimitPolicies.DeliveryDefaultLimit);

        services.AddRateLimiter(limiter =>
        {
            AddFixedWindowPerClient(limiter, RateLimitPolicies.SignIn);
            AddFixedWindowPerClient(limiter, RateLimitPolicies.Refresh);
            AddFixedWindowPerClient(limiter, RateLimitPolicies.ChangePassword);
            AddFixedWindowPerClient(limiter, RateLimitPolicies.Delivery);

            limiter.OnRejected = async (rejected, cancellationToken) =>
            {
                if (rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    rejected.HttpContext.Response.Headers.RetryAfter =
                        ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                var writer = rejected.HttpContext.RequestServices.GetRequiredService<ErrorResponseWriter>();
                await writer.WriteAsync(rejected.HttpContext, StatusCodes.Status429TooManyRequests, CommonErrors.TooManyRequests);
            };
        });

        return services;

        // Each policy has its own options (RateLimiting:<Policy>) with its own default limit.
        void AddPolicyOptions(string policy, int defaultLimit)
            => services.AddOptions<RateLimitPolicyOptions>(policy)
                .Configure(options => options.PermitLimit = defaultLimit)
                .Bind(configuration.GetSection($"{RateLimitPolicyOptions.SectionPrefix}:{policy}"))
                .ValidateDataAnnotations()
                .ValidateOnStart();
    }

    private static void AddFixedWindowPerClient(RateLimiterOptions limiter, string policy)
        => limiter.AddPolicy(policy, context =>
        {
            var options = context.RequestServices.GetRequiredService<IOptionsMonitor<RateLimitPolicyOptions>>().Get(policy);
            var client = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

            return RateLimitPartition.GetFixedWindowLimiter(client, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = options.PermitLimit,
                Window = options.Window,
                QueueLimit = 0
            });
        });

    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<ITokenService, TokenService>();

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;

                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = TokenService.SigningKey(jwt),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = JwtRegisteredClaimNames.Sub,
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
            });

        // Every endpoint requires a signed-in user unless it says [AllowAnonymous].
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(RequiresOperatorAttribute.PolicyName, policy => policy
                .RequireAuthenticatedUser()
                .AddRequirements(new OperatorRequirement()));

        services.AddScoped<IAuthorizationHandler, OperatorRequirementHandler>();
        services.AddScoped<IAuthorizationHandler, PermissionRequirementHandler>();

        services.AddSingleton<IAuthorizationMiddlewareResultHandler, LocalizedAuthorizationResultHandler>();

        return services;
    }
}
