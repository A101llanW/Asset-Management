using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AssetManagement.Web.Core
{
    public static class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // MVC, DI, and auth register in PR 5+ (no Global.asax / Autofac pipeline here).
            builder.Services.AddRouting();

            var app = builder.Build();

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

            app.MapGet("/health", () => Results.Json(new
            {
                status = "ok",
                app = "AssetManagement.Web.Core",
                migration = "net11-pr4-shell"
            }));

            // Shell routes for legacy URL shapes (controllers/filters land in PR 5–6).
            app.MapGet("/{tenant}/{**remainder}", (string tenant) => Results.Text(
                "ASP.NET Core routing shell (net11 PR 4). MVC port pending. Tenant: " + tenant,
                "text/plain"));

            app.MapGet("/{**remainder}", () => Results.Text(
                "ASP.NET Core routing shell (net11 PR 4). MVC port pending.",
                "text/plain"));

            app.Run();
        }
    }
}