using System;
using System.Threading.Tasks;
using AssetManagement.Infrastructure.Hosting;
using Microsoft.AspNetCore.Http;

namespace AssetManagement.Web.Core.Hosting
{
    public sealed class RequestAmbientMiddleware
    {
        private readonly RequestDelegate _next;

        public RequestAmbientMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            var state = new RequestAmbient.AmbientState
            {
                Principal = context.User,
                RequestUrl = BuildRequestUrl(context.Request),
                ApplicationVirtualPath = context.Request.PathBase.HasValue ? context.Request.PathBase.Value : "/",
                UserHostAddress = context.Connection.RemoteIpAddress?.ToString()
            };

            if (context.Items != null)
            {
                foreach (var key in context.Items.Keys)
                {
                    state.Items[key] = context.Items[key];
                }
            }

            using (RequestAmbient.Push(state))
            {
                await _next(context).ConfigureAwait(false);
            }
        }

        private static Uri BuildRequestUrl(HttpRequest request)
        {
            if (request == null)
            {
                return null;
            }

            var display = $"{request.Scheme}://{request.Host}{request.PathBase}{request.Path}{request.QueryString}";
            Uri uri;
            return Uri.TryCreate(display, UriKind.Absolute, out uri) ? uri : null;
        }
    }
}