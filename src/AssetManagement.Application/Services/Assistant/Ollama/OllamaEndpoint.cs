using System;

namespace AssetManagement.Application.Services.Assistant.Ollama
{
    internal static class OllamaEndpoint
    {
        public static string NormalizeAndValidate(string baseUrl)
        {
            if (string.IsNullOrWhiteSpace(baseUrl))
            {
                throw new ArgumentException("Ollama BaseUrl is required.", nameof(baseUrl));
            }

            Uri uri;
            if (!Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out uri))
            {
                throw new ArgumentException("Ollama BaseUrl must be an absolute URI.", nameof(baseUrl));
            }

            if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("Ollama BaseUrl must use http or https.", nameof(baseUrl));
            }

            if (string.IsNullOrWhiteSpace(uri.Host))
            {
                throw new ArgumentException("Ollama BaseUrl must include a host.", nameof(baseUrl));
            }

            return uri.ToString().TrimEnd('/');
        }
    }
}