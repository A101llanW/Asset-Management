using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.ViewModels;
using AssetManagement.Infrastructure.Queries;
using AssetManagement.Web.Security;
using Moq;
using NUnit.Framework;

namespace AssetManagement.Tests.Assets
{
    /// <summary>
    /// 2026-11-12 16:15 EAT QA findings (Test-WF): Assignments search HTTP 500,
    /// Lookup Enter -> full results, and HTTP 429 for signed-in staff on Lookup / LookupJson.
    /// </summary>
    [TestFixture]
    public class QaFindingsBatchTests
    {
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

        private static string Read(params string[] parts)
        {
            return File.ReadAllText(RepoFile(parts)).Replace("\r\n", "\n");
        }

        [Test]
        public void AssignmentsSearch_CountQueryJoinsUsers()
        {
            var where = OperationsQueryRepository.BuildAssignmentWhereClauseForTests(new AssignmentFilterVm { Search = "chair" });
            StringAssert.Contains("tu.[FirstName] LIKE @SearchContains", where);
            var count = OperationsQueryRepository.BuildAssignmentCountSql(where);
            StringAssert.Contains("LEFT JOIN [Users] tu ON tu.[Id] = aa.[ToUserId]", count, "tu.FirstName / LastName / Email must be bound in the COUNT query");
            StringAssert.Contains("LEFT JOIN [Department] td ON td.[Id] = aa.[ToDepartmentId]", count);
            StringAssert.Contains("aa.[OrganizationId] = @OrganizationId", count, "tenant boundary stays");
            Assert.IsTrue(count.TrimEnd().EndsWith(where.TrimEnd(), StringComparison.Ordinal));
            StringAssert.DoesNotContain("'chair'", count, "search stays a parameter");
            Assert.DoesNotThrow(() => OperationsQueryRepository.BuildAssignmentCountSql(null));
        }

        [Test]
        public void ScanLimiter_SignedInStaffGetTheirOwnBucket_PublicBucketUnchanged()
        {
            var limiter = new Mock<IDistributedRateLimiter>();
            limiter.Setup(x => x.TryAcquire(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<TimeSpan>())).Returns(true);

            Assert.IsTrue(ScanLookupRateLimiter.Acquire(limiter.Object, "a46138179", "10.0.0.9", "Finance.A46138179@asset.local"));
            limiter.Verify(x => x.TryAcquire("scan-lookup-user|a46138179|finance.a46138179@asset.local", 240, TimeSpan.FromMinutes(1)), Times.Once());

            Assert.IsTrue(ScanLookupRateLimiter.Acquire(limiter.Object, "a46138179", "10.0.0.9", null));
            limiter.Verify(x => x.TryAcquire("scan-lookup|a46138179|10.0.0.9", 30, TimeSpan.FromMinutes(1)), Times.Once());
            Assert.AreEqual(30, ScanLookupRateLimiter.PublicLimitPerMinute, "public QR page limit is not weakened");
            Assert.IsFalse(ScanLookupRateLimiter.Acquire(null, "t", "1.2.3.4", "user"), "fails closed without a limiter");
        }

        [Test]
        public void ScanLimiter_PublicFloodDoesNotTouchStaffBucket()
        {
            var limiter = new Mock<IDistributedRateLimiter>();
            limiter.Setup(x => x.TryAcquire(It.Is<string>(k => k.StartsWith("scan-lookup|")), 30, It.IsAny<TimeSpan>())).Returns(false);
            limiter.Setup(x => x.TryAcquire(It.Is<string>(k => k.StartsWith("scan-lookup-user|")), 240, It.IsAny<TimeSpan>())).Returns(true);
            Assert.IsFalse(ScanLookupRateLimiter.Acquire(limiter.Object, "nis", "10.0.0.1", ""));
            Assert.IsTrue(ScanLookupRateLimiter.Acquire(limiter.Object, "nis", "10.0.0.1", "staff@nis"));
        }

        [Test]
        public void ScanController_OnlyThePublicParameterlessConstructor_SoAutofacInjectsTheLimiter()
        {
            // Autofac RegisterControllers uses the public constructor with the most resolvable parameters. A public
            // test constructor made it skip the parameterless one, so the rate limiter was null and every scan lookup got 429.
            var ctors = typeof(AssetManagement.Web.Controllers.AssetScanController).GetConstructors(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            Assert.That(ctors.Length, Is.EqualTo(1));
            Assert.That(ctors[0].GetParameters().Length, Is.EqualTo(0));
        }

        [Test]
        public void ScanController_TestConstructorIsInternal_AndDefaultResolvesLimiter()
        {
            var src = Read("src", "AssetManagement.Web", "Controllers", "AssetScanController.cs");
            StringAssert.Contains("internal AssetScanController(IAssetService assetService, IDepartmentService departmentService)", src);
            StringAssert.Contains("_rateLimiter = DependencyResolver.Current.GetService<IDistributedRateLimiter>();", src);
        }

        [Test]
        public void Lookup_EnterOpensFullResults_ForSignedInSearchOnly()
        {
            var js = Read("src", "AssetManagement.Web", "Scripts", "app", "asset-scan.js");
            StringAssert.Contains("if (!data.Found && config.fullResultsUrl && data.SearchResults && data.SearchResults.Assets && data.SearchResults.Assets.length)", js);
            StringAssert.Contains("window.location.href = fullResultsHref(rawCode);", js);
            StringAssert.Contains("hideSuggestions();", js);
            var view = Read("src", "AssetManagement.Web", "Views", "AssetScan", "Lookup.cshtml");
            StringAssert.Contains("fullResultsUrl: \"@(string.IsNullOrEmpty(lookupSuggestUrl) ? \"\" : TenantUrlHelper.TenantRouteUrl(Url, \"Lookup\", \"AssetScan\"))\"", view);
            StringAssert.Contains("var lookupSuggestUrl = !Model.IsPublicScan && Request.IsAuthenticated", view, "public QR page: no suggest, no redirect");
        }

        [TestCase("filter-layout.test.js")]
        [TestCase("asset-scan-keep-tag.test.js")]
        public void JsTests(string file)
        {
            var script = RepoFile("tests", "js", file);
            var info = new ProcessStartInfo("node", "\"" + script + "\"") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            Process process;
            try
            {
                process = Process.Start(info);
            }
            catch (Win32Exception)
            {
                Assert.Ignore("node is not installed");
                return;
            }

            var output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
            if (!process.WaitForExit(60000))
            {
                process.Kill();
                Assert.Fail("node tests timed out");
            }

            Assert.AreEqual(0, process.ExitCode, output);
            StringAssert.Contains("failed=0", output);
        }
    }
}
