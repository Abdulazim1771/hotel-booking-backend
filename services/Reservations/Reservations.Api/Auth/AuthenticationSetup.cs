using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Reservations.Domain.Accounts;

namespace Reservations.Api.Auth;

public static class AuthenticationSetup
{
    public const string GuestPolicy = "guest";
    public const string StaffPolicy = "staff";

    /// <summary>
    /// Session cookie for the same-origin React app. SameSite=Strict and the absence of a CORS policy keep
    /// cross-site requests from carrying it, so writes need no separate CSRF token.
    /// </summary>
    public static IServiceCollection AddSessionAuthentication(this IServiceCollection services, IHostEnvironment environment)
    {
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = "hotel_session";
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.SecurePolicy = environment.IsDevelopment()
                    ? CookieSecurePolicy.SameAsRequest
                    : CookieSecurePolicy.Always;
                options.ExpireTimeSpan = TimeSpan.FromHours(8);
                options.SlidingExpiration = true;
                options.Events.OnRedirectToLogin = context =>
                    WriteProblemAsync(context, StatusCodes.Status401Unauthorized, "Sign in to continue.");
                options.Events.OnRedirectToAccessDenied = context =>
                    WriteProblemAsync(context, StatusCodes.Status403Forbidden, "You do not have access to this resource.");
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(GuestPolicy, policy => policy.RequireRole(Roles.Guest))
            .AddPolicy(StaffPolicy, policy => policy.RequireRole(Roles.Staff));
        return services;
    }

    private static async Task WriteProblemAsync(
        RedirectContext<CookieAuthenticationOptions> context, int status, string title)
    {
        context.Response.StatusCode = status;
        await context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new()
        {
            HttpContext = context.HttpContext,
            ProblemDetails = new ProblemDetails { Status = status, Title = title }
        });
    }
}
