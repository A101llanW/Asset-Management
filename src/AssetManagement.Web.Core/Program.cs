using AssetManagement.Application.Contracts;
using AssetManagement.Application.Helpers;
using AssetManagement.Infrastructure.Persistence;
using AssetManagement.Infrastructure.Queries;
using AssetManagement.Web.Core.DependencyInjection;
using AssetManagement.Web.Core.Hosting;
using AssetManagement.Web.Core.Security;
using AssetManagement.Web.Core.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace AssetManagement.Web.Core
{
    public static class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            builder.Services.AddRouting();
            builder.Services.AddAssetManagementApplicationServices();
            builder.Services.AddAssetManagementAuthentication(builder.Configuration, builder.Environment);
            builder.Services.AddAuthorization();

            var app = builder.Build();

            DataProtectionDeploymentValidator.WarnIfMissingInProduction(
                app.Environment,
                app.Services.GetRequiredService<IOptions<AssetManagementDataProtectionOptions>>());

            DepreciationCalculator.BackgroundOrganizationRefresh = (organizationId, asOfUtc) =>
                DepreciationRefreshRunner.Run(
                    new ConfigurationSqlConnectionFactory(builder.Configuration),
                    organizationId,
                    asOfUtc);

            var pathBase = builder.Configuration["PathBase"];
            if (!string.IsNullOrWhiteSpace(pathBase))
            {
                app.UsePathBase(pathBase);
            }

            if (!app.Environment.IsDevelopment())
            {
                app.UseExceptionHandler("/Error");
            }

            app.UseRouting();
            app.UseAuthentication();
            app.UseMiddleware<RequestAmbientMiddleware>();
            app.UseAuthorization();

            app.MapGet("/health", () => Results.Json(new
            {
                status = "ok",
                app = "AssetManagement.Web.Core",
                migration = "net11-pr5-di-auth"
            }));

            // Vertical slice: resolve scoped application services from DI (controllers land in PR 6).
            app.MapGet("/slice/current-user", (ICurrentUserContext currentUser) => Results.Json(new
            {
                userId = currentUser?.UserId,
                userName = currentUser?.UserName,
                hasAmbient = AssetManagement.Infrastructure.Hosting.RequestAmbient.HasContext
            }));

            app.MapGet("/slice/platform-settings-resolver", (IExternalBaseUrlResolver resolver) => Results.Json(new
            {
                externalBaseUrl = resolver.GetConfiguredBaseUrl()
            }));

            app.MapGet("/{tenant}/{**remainder}", (string tenant) => Results.Text(
                "ASP.NET Core routing shell (net11 PR 5). Controllers/filters land in PR 6. Tenant: " + tenant,
                "text/plain"));

            app.MapGet("/{**remainder}", () => Results.Text(
                "ASP.NET Core routing shell (net11 PR 5). Controllers/filters land in PR 6.",
                "text/plain"));

            app.Run();
        }
    }
}