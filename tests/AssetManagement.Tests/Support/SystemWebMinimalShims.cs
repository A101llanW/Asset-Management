// Minimal System.Web / System.Web.Mvc stubs for net11 unit tests that compile selected
// AssetManagement.Web helper sources without referencing the legacy net40 web project.
using System.Collections.Specialized;
using System.Configuration;

namespace System.Web
{
    public abstract class HttpRequestBase
    {
        public abstract NameValueCollection Headers { get; }
        public virtual bool IsSecureConnection => false;
        public virtual Uri Url { get; set; }
        public virtual string ApplicationPath { get; set; }
        public virtual string UserHostAddress { get; set; }
    }

    public abstract class HttpResponseBase
    {
        public virtual HttpCookieCollection Cookies { get; } = new HttpCookieCollection();
    }

    public class HttpCookie
    {
        public HttpCookie(string name)
        {
            Name = name;
        }

        public string Name { get; set; }
        public string Value { get; set; }
        public DateTime Expires { get; set; }
        public bool HttpOnly { get; set; }
        public bool Secure { get; set; }
    }

    public class HttpCookieCollection
    {
        private readonly System.Collections.Generic.Dictionary<string, HttpCookie> _cookies =
            new System.Collections.Generic.Dictionary<string, HttpCookie>(StringComparer.OrdinalIgnoreCase);

        public HttpCookie this[string name]
        {
            get
            {
                _cookies.TryGetValue(name, out var cookie);
                return cookie;
            }
        }

        public void Add(HttpCookie cookie)
        {
            _cookies[cookie.Name] = cookie;
        }
    }

    public abstract class HttpSessionStateBase
    {
        public abstract void Abandon();
        public abstract void Clear();
    }

    public abstract class HttpContextBase
    {
        public abstract HttpRequestBase Request { get; }
        public abstract HttpResponseBase Response { get; }
        public abstract HttpSessionStateBase Session { get; }
    }

    public static class HttpUtility
    {
        public static string UrlEncode(string value) => Uri.EscapeDataString(value ?? string.Empty);

        public static string HtmlAttributeEncode(string value) =>
            System.Net.WebUtility.HtmlEncode(value ?? string.Empty);

        public static HttpValueCollection ParseQueryString(string query)
        {
            var collection = new HttpValueCollection();
            if (string.IsNullOrEmpty(query))
            {
                return collection;
            }

            var q = query;
            if (q.StartsWith("?", StringComparison.Ordinal))
            {
                q = q.Substring(1);
            }

            foreach (var pair in q.Split('&'))
            {
                if (string.IsNullOrEmpty(pair))
                {
                    continue;
                }

                var parts = pair.Split(new[] { '=' }, 2);
                var key = Uri.UnescapeDataString(parts[0].Replace('+', ' '));
                var value = parts.Length > 1 ? Uri.UnescapeDataString(parts[1].Replace('+', ' ')) : string.Empty;
                collection[key] = value;
            }

            return collection;
        }
    }

    public sealed class HttpValueCollection : NameValueCollection
    {
        public override string ToString()
        {
            var parts = new System.Collections.Generic.List<string>();
            foreach (string key in AllKeys)
            {
                if (key == null)
                {
                    continue;
                }

                var value = this[key] ?? string.Empty;
                parts.Add(HttpUtility.UrlEncode(key) + "=" + HttpUtility.UrlEncode(value));
            }

            return string.Join("&", parts);
        }
    }

    public class HttpSessionState : HttpSessionStateBase
    {
        public override void Abandon()
        {
        }

        public override void Clear()
        {
        }
    }
}

namespace System.Web.Security
{
    public static class FormsAuthentication
    {
        public const string FormsCookieName = ".ASPXAUTH";

        public static void SignOut()
        {
        }
    }
}

namespace System.Web.Mvc
{
    public class HtmlHelper
    {
    }

    public class MvcHtmlString
    {
        private readonly string _value;

        public MvcHtmlString(string value)
        {
            _value = value ?? string.Empty;
        }

        public static MvcHtmlString Create(string value) => new MvcHtmlString(value);

        public override string ToString() => _value;
    }

    public class SelectListItem
    {
        public bool Selected { get; set; }
        public string Text { get; set; }
        public string Value { get; set; }
    }

    public interface IDependencyResolver
    {
        object GetService(System.Type serviceType);
        System.Collections.Generic.IEnumerable<object> GetServices(System.Type serviceType);
    }

    public static class DependencyResolver
    {
        public static IDependencyResolver Current { get; private set; }

        public static void SetResolver(IDependencyResolver resolver)
        {
            Current = resolver;
        }
    }

    public static class DependencyResolverExtensions
    {
        public static T GetService<T>(this IDependencyResolver resolver)
            where T : class
        {
            return resolver == null ? null : resolver.GetService(typeof(T)) as T;
        }
    }
}