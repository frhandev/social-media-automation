using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using SocialFlow.API.Authentication;
using SocialFlow.API.Configuration;
using SocialFlow.API.ErrorHandling;
using SocialFlow.Application;
using SocialFlow.Application.Authentication;
using SocialFlow.Infrastructure.DependencyInjection;
using SocialFlow.Infrastructure.Email;
using SocialFlow.Infrastructure.Identity;
using SocialFlow.Infrastructure.YouTube;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

builder.Services.AddApplication();

builder.Services.AddInfrastructure(builder.Configuration, builder.Environment.IsDevelopment());

builder.Services.AddYouTubeIntegration();

builder.Services.AddSocialFlowEmail(builder.Configuration, builder.Environment.IsDevelopment());

builder.Services.AddScoped<IPasswordRecoveryService, PasswordRecoveryService>();

builder.Services.AddSingleton<PasswordRecoveryQueue>();

builder.Services.AddHostedService<PasswordRecoveryWorker>();

builder.Services.AddScoped<IEmailConfirmationService, EmailConfirmationService>();

builder.Services.AddSingleton<EmailConfirmationQueue>();

builder.Services.AddHostedService<EmailConfirmationWorker>();

builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = context =>
    {
        var problem = context.ProblemDetails;

        problem.Instance ??= context.HttpContext.Request.Path.Value;

        if (!problem.Extensions.ContainsKey("traceId"))
        {
            problem.Extensions["traceId"] = Activity.Current?.Id
                ?? context.HttpContext.TraceIdentifier;
        }

        if (!problem.Extensions.ContainsKey("code"))
        {
            var status = problem.Status ?? context.HttpContext.Response.StatusCode;

            problem.Extensions["code"] = status switch
            {
                StatusCodes.Status400BadRequest when problem is ValidationProblemDetails =>
                    "VALIDATION_FAILED",

                StatusCodes.Status400BadRequest => "BAD_REQUEST",

                StatusCodes.Status401Unauthorized => "UNAUTHORIZED",

                StatusCodes.Status403Forbidden => "FORBIDDEN",

                StatusCodes.Status404NotFound => "NOT_FOUND",

                StatusCodes.Status500InternalServerError => "INTERNAL_ERROR",

                _ => "HTTP_ERROR",
            };
        }
    };
});

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddAuthorization();

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());

    options.ModelMetadataDetailsProviders.Add(new SystemTextJsonValidationMetadataProvider());
});

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";

    options.Cookie.Name = builder.Environment.IsDevelopment()
        ? "socialflow-csrf-dev"
        : "__Host-socialflow-csrf";

    options.Cookie.HttpOnly = true;

    options.Cookie.SameSite = SameSiteMode.Strict;

    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;

    options.Cookie.Path = "/";
    options.Cookie.Domain = null;
});

builder.Services.AddSocialFlowRateLimiting();

builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);

var app = builder.Build();

app.UseExceptionHandler();

app.UseStatusCodePages();

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseRouting();

app.Use(
    async (context, next) =>
    {
        var path = context.Request.Path;

        if (
            path.StartsWithSegments("/api/v1/auth")
            || path.StartsWithSegments("/api/v1/workspaces")
            || path.StartsWithSegments("/api/v1/media")
            || path.StartsWithSegments("/api/v1/posts")
            || path.StartsWithSegments("/api/v1/social-accounts")
            || path.StartsWithSegments("/api/v1/integrations/youtube")
        )
        {
            context.Response.OnStarting(() =>
            {
                context.Response.Headers["Cache-Control"] = "no-store";

                if (
                    path.StartsWithSegments("/api/v1/integrations/youtube")
                    || path.StartsWithSegments("/api/v1/social-accounts")
                )
                {
                    context.Response.Headers["Pragma"] = "no-cache";

                    context.Response.Headers["Referrer-Policy"] = "no-referrer";
                }

                if (
                    context.Response.StatusCode
                    is StatusCodes.Status401Unauthorized
                        or StatusCodes.Status403Forbidden
                )
                {
                    context.Response.Headers.Remove("Location");
                }

                return Task.CompletedTask;
            });
        }

        await next(context);
    }
);

app.UseAuthentication();

app.UseRateLimiter();

app.UseAuthorization();

app.MapHealthChecks("/api/v1/health/live", new HealthCheckOptions { Predicate = _ => false });

if (app.Environment.IsDevelopment())
{
    app.MapHealthChecks(
        "/api/v1/health/ready",
        new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }
    );
}

app.MapControllers();

app.Run();

public partial class Program { }
