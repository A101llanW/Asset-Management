using AssetManagement.Application.Contracts;
using Microsoft.Extensions.Configuration;

namespace AssetManagement.Web.Core.Services
{
    public interface IExternalBaseUrlResolver
    {
        string GetConfiguredBaseUrl();
    }

    public sealed class ExternalBaseUrlResolver : IExternalBaseUrlResolver
    {
        private readonly IPlatformSettingsService _platformSettings;
        private readonly IConfiguration _configuration;

        public ExternalBaseUrlResolver(IPlatformSettingsService platformSettings, IConfiguration configuration)
        {
            _platformSettings = platformSettings;
            _configuration = configuration;
        }

        public string GetConfiguredBaseUrl()
        {
            try
            {
                var configured = _platformSettings != null
                    ? _platformSettings.GetExternalBaseUrl()
                    : _configuration["ExternalBaseUrl"];
                return string.IsNullOrWhiteSpace(configured) ? null : configured.Trim();
            }
            catch (System.InvalidOperationException)
            {
                var fallback = _configuration["ExternalBaseUrl"];
                return string.IsNullOrWhiteSpace(fallback) ? null : fallback.Trim();
            }
        }
    }
}