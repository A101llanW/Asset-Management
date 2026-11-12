using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Web;
using System.Web.Mvc;
using System.Web.Routing;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Helpers;
using AssetManagement.Web.Areas.Platform.Controllers;
using AssetManagement.Web.Filters;
using AssetManagement.Web.Helpers;
using AssetManagement.Web.ViewModels;
using Moq;
using NUnit.Framework;

namespace AssetManagement.Tests.Platform
{
    /// <summary>
    /// Allan 2026-11-12: only a SuperAdmin can enter or edit the GA4 Measurement ID (Platform > GA4 Analytics); the ID is
    /// validated as ^G-[A-Z0-9]+$ after trim + upper-case; the site uses the DB value and falls back to Web.config when it
    /// is blank. Nothing here touches a database (settings service mocked).
    /// </summary>
    [TestFixture]
    public class Ga4SuperAdminSettingTests
    {
        private IDependencyResolver _previousResolver;
        private Func<IPrincipal, bool> _previousCheck;
        private Mock<IPlatformSettingsService> _settings;
        private Dictionary<string, string> _rows;

        [SetUp]
        public void SetUp()
        {
            _previousResolver = DependencyResolver.Current;
            _previousCheck = PlatformAdminOnlyAttribute.IsPlatformAdminCheck;
            _rows = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _settings = new Mock<IPlatformSettingsService>();
            _settings.Setup(s => s.SetSetting(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()))
                .Callback<string, string, string>((k, v, d) => _rows[k] = v);
            var resolver = new Mock<IDependencyResolver>();
            resolver.Setup(r => r.GetService(typeof(IPlatformSettingsService))).Returns(() => new StubSettings(_rows, _settings.Object));
            resolver.Setup(r => r.GetServices(It.IsAny<Type>())).Returns(Enumerable.Empty<object>());
            DependencyResolver.SetResolver(resolver.Object);
        }

        [TearDown]
        public void TearDown()
        {
            DependencyResolver.SetResolver(_previousResolver);
            PlatformAdminOnlyAttribute.IsPlatformAdminCheck = _previousCheck;
        }

        /// <summary>Row-backed settings: TryGetSetting sees what SetSetting wrote; SetSetting is also recorded on the mock.</summary>
        private sealed class StubSettings : IPlatformSettingsService
        {
            private readonly Dictionary<string, string> _rows;
            private readonly IPlatformSettingsService _spy;

            public StubSettings(Dictionary<string, string> rows, IPlatformSettingsService spy)
            {
                _rows = rows;
                _spy = spy;
            }

            public string GetSetting(string key, string defaultValue)
            {
                string v;
                return _rows.TryGetValue(key, out v) && !string.IsNullOrWhiteSpace(v) ? v : defaultValue;
            }

            public bool TryGetSetting(string key, out string value)
            {
                return _rows.TryGetValue(key, out value);
            }

            public void SetSetting(string key, string value, string description)
            {
                _spy.SetSetting(key, value, description);
            }

            public string GetExternalBaseUrl()
            {
                return null;
            }
        }

        private static AuthorizationContext AuthContext(IPrincipal user, ActionDescriptor action, ControllerBase controller)
        {
            const string rawUrl = "/Platform/PlatformSettings/Analytics";
            var request = new Mock<HttpRequestBase>();
            request.SetupGet(r => r.RawUrl).Returns(rawUrl);
            request.SetupGet(r => r.Url).Returns(new Uri("http://localhost" + rawUrl));
            request.SetupGet(r => r.ApplicationPath).Returns("/");
            request.SetupGet(r => r.AppRelativeCurrentExecutionFilePath).Returns("~" + rawUrl);
            request.SetupGet(r => r.HttpMethod).Returns("GET");
            request.SetupGet(r => r.Headers).Returns(new System.Collections.Specialized.NameValueCollection());
            request.SetupGet(r => r.QueryString).Returns(new System.Collections.Specialized.NameValueCollection());
            var response = new Mock<HttpResponseBase>();
            response.Setup(r => r.ApplyAppPathModifier(It.IsAny<string>())).Returns<string>(s => s);
            response.SetupGet(r => r.Cache).Returns(new Mock<HttpCachePolicyBase>().Object);
            var http = new Mock<HttpContextBase>();
            http.SetupGet(h => h.Request).Returns(request.Object);
            http.SetupGet(h => h.Response).Returns(response.Object);
            http.SetupGet(h => h.Items).Returns(new Hashtable());
            http.SetupGet(h => h.User).Returns(user);

            var route = new RouteData();
            route.Values["controller"] = "PlatformSettings";
            route.Values["action"] = "Analytics";
            route.DataTokens["area"] = "Platform";
            return new AuthorizationContext(new ControllerContext(http.Object, route, controller), action);
        }

        private static IPrincipal SignedIn(string name)
        {
            return new GenericPrincipal(new GenericIdentity(name, "Forms"), new string[0]);
        }

        private static IList<ActionDescriptor> AnalyticsActions()
        {
            return new ReflectedControllerDescriptor(typeof(PlatformSettingsController)).GetCanonicalActions()
                .Where(a => a.ActionName == "Analytics").ToList();
        }

        private static ActionResult RunSuperAdminFilter(IPrincipal user, ActionDescriptor action)
        {
            var controller = new PlatformSettingsController();
            var filter = action.GetCustomAttributes(typeof(PlatformAdminOnlyAttribute), true).OfType<PlatformAdminOnlyAttribute>().Single();
            var context = AuthContext(user, action, controller);
            filter.OnAuthorization(context);
            return context.Result;
        }

        [Test]
        public void AnalyticsGetAndPost_BothCarry_SuperAdminOnly_OnTopOfThePlatformPermission()
        {
            var actions = AnalyticsActions();
            Assert.AreEqual(2, actions.Count, "GET + POST");
            foreach (var a in actions)
            {
                Assert.AreEqual(1, a.GetCustomAttributes(typeof(PlatformAdminOnlyAttribute), true).Length, a.ActionName);
            }

            Assert.IsTrue(typeof(PlatformSettingsController).GetCustomAttributes(typeof(PermissionAuthorizeAttribute), true).Any());
        }

        [Test]
        public void SignedInNonSuperAdmin_Gets403_OnGetAndPost()
        {
            PlatformAdminOnlyAttribute.IsPlatformAdminCheck = p => false;
            foreach (var action in AnalyticsActions())
            {
                var result = RunSuperAdminFilter(SignedIn("companyadmin"), action);
                Assert.IsInstanceOf<ForbiddenViewResult>(result, action.ActionName);
                Assert.AreEqual(PlatformAdminOnlyAttribute.DeniedMessage, ((ForbiddenViewResult)result).Message);
            }
        }

        [Test]
        public void SuperAdmin_PassesTheFilter()
        {
            PlatformAdminOnlyAttribute.IsPlatformAdminCheck = p => p.Identity.Name == "superadmin";
            foreach (var action in AnalyticsActions())
            {
                Assert.IsNull(RunSuperAdminFilter(SignedIn("superadmin"), action), action.ActionName);
            }
        }

        [Test]
        public void Anonymous_IsNotLetIn_AndDoesNotSeeTheSuperAdminCheck()
        {
            var calls = 0;
            PlatformAdminOnlyAttribute.IsPlatformAdminCheck = p => { calls++; return true; };
            var anon = new GenericPrincipal(new GenericIdentity(string.Empty), new string[0]);
            foreach (var action in AnalyticsActions())
            {
                var result = RunSuperAdminFilter(anon, action);
                Assert.IsNotNull(result, action.ActionName);
                Assert.IsNotInstanceOf<ForbiddenViewResult>(result, action.ActionName + ": anonymous goes to login, not 403");
            }

            Assert.AreEqual(0, calls);
        }

        [Test]
        public void PlatformNav_ShowsTheGa4Link_OnlyForSuperAdmin()
        {
            var nav = File.ReadAllText(RepoFile("src", "AssetManagement.Web", "Areas", "Platform", "Views", "Shared", "_PlatformNav.cshtml"));
            var link = nav.IndexOf(">GA4 Analytics<", StringComparison.Ordinal);
            Assert.Greater(link, 0);
            var guard = nav.LastIndexOf("PlatformAdminHelper.IsPlatformAdmin(User)", link, StringComparison.Ordinal);
            Assert.Greater(guard, 0, "GA4 link must sit inside the SuperAdmin check");
            StringAssert.DoesNotContain("</ul>", nav.Substring(guard, link - guard));
        }

        private PlatformSettingsController ControllerWithContext()
        {
            var controller = new PlatformSettingsController();
            var http = new Mock<HttpContextBase>();
            http.SetupGet(h => h.Items).Returns(new Hashtable());
            var route = new RouteData();
            route.Values["controller"] = "PlatformSettings";
            route.Values["action"] = "Analytics";
            controller.ControllerContext = new ControllerContext(http.Object, route, controller);
            return controller;
        }

        [TestCase("UA-123456-1")]
        [TestCase("G-")]
        [TestCase("G-ABC DEF")]
        [TestCase("GTM-ABC123")]
        public void Post_InvalidId_IsRejected_AndNothingIsSaved(string raw)
        {
            var result = ControllerWithContext().Analytics(new PlatformGa4SettingsViewModel { Enabled = true, MeasurementId = raw }) as ViewResult;
            Assert.IsNotNull(result);
            Assert.IsFalse(result.ViewData.ModelState.IsValid);
            Assert.IsTrue(result.ViewData.ModelState.ContainsKey("MeasurementId"));
            _settings.Verify(s => s.SetSetting(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never());
        }

        [Test]
        public void Post_ValidId_IsTrimmedUpperCased_AndSaved()
        {
            var result = ControllerWithContext().Analytics(new PlatformGa4SettingsViewModel { Enabled = true, MeasurementId = "  g-b7fdynvt7g " });
            Assert.IsInstanceOf<RedirectToRouteResult>(result);
            Assert.AreEqual("G-B7FDYNVT7G", _rows[Ga4AnalyticsRules.MeasurementIdKey]);
            Assert.AreEqual("true", _rows[Ga4AnalyticsRules.EnabledSettingKey]);
        }

        [Test]
        public void Post_BlankId_IsAllowed_AndStoredBlank_SoTheSiteFallsBackToWebConfig()
        {
            var result = ControllerWithContext().Analytics(new PlatformGa4SettingsViewModel { Enabled = true, MeasurementId = "   " });
            Assert.IsInstanceOf<RedirectToRouteResult>(result);
            Assert.AreEqual(string.Empty, _rows[Ga4AnalyticsRules.MeasurementIdKey]);
        }

        [Test]
        public void Runtime_UsesTheDbId_WhenSet()
        {
            _rows[Ga4AnalyticsRules.EnabledSettingKey] = "true";
            _rows[Ga4AnalyticsRules.MeasurementIdKey] = "G-DBVALUE1";
            var cfg = Ga4AnalyticsHelper.ResolveRuntimeConfig();
            Assert.IsTrue(cfg.FromDatabase);
            Assert.AreEqual("G-DBVALUE1", cfg.MeasurementId);
        }

        [Test]
        public void Runtime_BlankDbId_FallsBackToWebConfig()
        {
            _rows[Ga4AnalyticsRules.EnabledSettingKey] = "true";
            _rows[Ga4AnalyticsRules.MeasurementIdKey] = string.Empty;
            var webId = Ga4AnalyticsRules.NormalizeMeasurementId(System.Configuration.ConfigurationManager.AppSettings[Ga4AnalyticsRules.MeasurementIdKey]);
            var cfg = Ga4AnalyticsHelper.ResolveRuntimeConfig();
            Assert.IsFalse(cfg.FromDatabase);
            Assert.AreEqual(webId, cfg.MeasurementId, "blank DB value -> Web.config value (null when the test config has none)");
        }

        [Test]
        public void Runtime_SuperAdminOffSwitch_TurnsGaOff_EvenWithAnId()
        {
            _rows[Ga4AnalyticsRules.EnabledSettingKey] = "false";
            _rows[Ga4AnalyticsRules.MeasurementIdKey] = "G-DBVALUE1";
            var cfg = Ga4AnalyticsHelper.ResolveRuntimeConfig();
            Assert.IsNull(cfg.MeasurementId);
            Assert.IsFalse(Ga4AnalyticsRules.IsEffectivelyOn(cfg));
        }

        private static string RepoFile(params string[] parts)
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null)
            {
                var candidate = Path.Combine(dir.FullName, Path.Combine(parts));
                if (File.Exists(candidate))
                {
                    return candidate;
                }

                dir = dir.Parent;
            }

            Assert.Inconclusive("Repo file not found: " + Path.Combine(parts));
            return null;
        }
    }
}
