using System.IO;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Services;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Infrastructure.Persistence;
using AssetManagement.Infrastructure.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace AssetManagement.Web.Core.DependencyInjection
{
    internal static class AttachmentStorageServiceCollectionExtensions
    {
        private const string AttachmentRootPathKey = "Attachment.RootPath";

        public static IServiceCollection AddAttachmentStorageServices(this IServiceCollection services)
        {
            services.AddScoped<IFileStorageProvider>(sp =>
            {
                var unitOfWork = sp.GetRequiredService<IUnitOfWork>();
                var env = sp.GetRequiredService<IWebHostEnvironment>();
                var root = ResolveAttachmentRoot(unitOfWork, env);
                return new HybridFileStorageProvider(sp.GetRequiredService<ISqlConnectionFactory>(), root);
            });
            services.AddScoped<IAssetDocumentRequirementService, AssetDocumentRequirementService>();
            services.AddScoped<IAssetDocumentService, AssetDocumentService>();
            return services;
        }

        private static string ResolveAttachmentRoot(IUnitOfWork unitOfWork, IWebHostEnvironment env)
        {
            var configuredPath = ApprovalWorkflowSettingsHelper.GetString(
                ApprovalWorkflowSettingsHelper.ToDictionary(unitOfWork.Repository<SystemSetting>().GetAll()),
                AttachmentRootPathKey,
                "~/App_Data/Attachments");

            if (string.IsNullOrWhiteSpace(configuredPath))
            {
                return Path.Combine(env.ContentRootPath, "App_Data", "Attachments");
            }

            if (configuredPath.StartsWith("~/", System.StringComparison.Ordinal))
            {
                var relative = configuredPath.Substring(2).Replace('/', Path.DirectorySeparatorChar);
                return Path.Combine(env.ContentRootPath, relative);
            }

            return configuredPath;
        }
    }
}