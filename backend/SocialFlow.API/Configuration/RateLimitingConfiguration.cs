using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;

namespace SocialFlow.API.Configuration;

public static class RateLimitingConfiguration
{
    public const string LoginPolicy = "auth-login";

    public const string RegisterPolicy = "auth-register";

    public const string ForgotPasswordPolicy =
        "auth-forgot-password";

    public const string ResetPasswordPolicy =
        "auth-reset-password";

    public const string ConfirmEmailPolicy =
        "auth-confirm-email";

    public const string ResendConfirmationPolicy =
        "auth-resend-confirmation";

    public static IServiceCollection AddSocialFlowRateLimiting(
        this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode =
                StatusCodes.Status429TooManyRequests;

            options.AddPolicy(LoginPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    GetPartitionKey(context),
                    _ => CreateOptions(
                        10,
                        TimeSpan.FromMinutes(1))));

            options.AddPolicy(RegisterPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(
                    GetPartitionKey(context),
                    _ => CreateOptions(
                        5,
                        TimeSpan.FromHours(1))));

            options.AddPolicy(
                ForgotPasswordPolicy,
                context =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        GetPartitionKey(context),
                        _ => CreateOptions(
                            3,
                            TimeSpan.FromHours(1))));

            options.AddPolicy(
                ResetPasswordPolicy,
                context =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        GetPartitionKey(context),
                        _ => CreateOptions(
                            10,
                            TimeSpan.FromMinutes(5))));

            options.AddPolicy(
                ConfirmEmailPolicy,
                context =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        GetPartitionKey(context),
                        _ => CreateOptions(
                            10,
                            TimeSpan.FromMinutes(5))));

            options.AddPolicy(
                ResendConfirmationPolicy,
                context =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        GetPartitionKey(context),
                        _ => CreateOptions(
                            3,
                            TimeSpan.FromHours(1))));

            options.OnRejected =
                async (context, cancellationToken) =>
                {
                    var http = context.HttpContext;

                    http.Response.Headers["Cache-Control"] =
                        "no-store";

                    if (context.Lease.TryGetMetadata(
                        MetadataName.RetryAfter,
                        out var retryAfter))
                    {
                        http.Response.Headers["Retry-After"] =
                            Math.Max(
                                1,
                                Math.Ceiling(
                                    retryAfter.TotalSeconds))
                            .ToString(
                                CultureInfo.InvariantCulture);
                    }

                    var problem = new ProblemDetails
                    {
                        Type = "about:blank",
                        Status =
                            StatusCodes.Status429TooManyRequests,
                        Title = "Too many requests.",
                        Detail = "Please try again later.",
                        Instance = http.Request.Path.Value
                    };

                    problem.Extensions["code"] =
                        "RATE_LIMITED";

                    problem.Extensions["traceId"] =
                        Activity.Current?.Id
                        ?? http.TraceIdentifier;

                    await http.Response.WriteAsJsonAsync(
                        problem,
                        options: (JsonSerializerOptions?)null,
                        contentType:
                            "application/problem+json",
                        cancellationToken:
                            cancellationToken);
                };
        });

        return services;
    }

    private static FixedWindowRateLimiterOptions CreateOptions(
        int permitLimit,
        TimeSpan window)
    {
        return new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitLimit,
            Window = window,
            QueueLimit = 0,
            AutoReplenishment = true
        };
    }

    private static string GetPartitionKey(
        HttpContext context)
    {
        var ip = context.Connection.RemoteIpAddress;

        if (ip?.IsIPv4MappedToIPv6 == true)
        {
            ip = ip.MapToIPv4();
        }

        return ip?.ToString() ?? "unknown";
    }
}