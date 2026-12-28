using System.Text.RegularExpressions;
using AssetManagement.Tests.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.HelpVideos
{
    /// <summary>
    /// Restores HelpVideoTests.Controller_ManageActions_NeedSettingsManage_AndAntiforgery for net11 without a net40 Web reference.
    /// Uses source + attribute name checks until controllers compile in PR 6+.
    /// </summary>
    [TestFixture]
    public class HelpVideoAntiForgeryReflectionTests
    {
        private static string MethodBlock(string source, string methodName)
        {
            var pattern = @"\[(?:HttpPost|HttpGet)[^\]]*\][\s\S]*?public\s+ActionResult\s+" + Regex.Escape(methodName) + @"\s*\(";
            var match = Regex.Match(source, pattern);
            Assert.IsTrue(match.Success, "Expected action " + methodName);
            var start = source.LastIndexOf('[', match.Index);
            Assert.GreaterOrEqual(start, 0);
            return source.Substring(start, match.Index + match.Length - start);
        }

        [Test]
        public void HelpVideosController_ManageActions_HavePermissionAuthorize_AndValidateAntiForgeryToken()
        {
            var source = TestRepoFiles.Read("src", "AssetManagement.Web", "Controllers", "HelpVideosController.cs");
            StringAssert.Contains(": BaseController", source, "TenantAuthorize via BaseController");

            foreach (var name in new[] { "UploadStart", "UploadChunk", "UploadComplete", "UploadCancel", "SetYouTube", "Delete" })
            {
                var block = MethodBlock(source, name);
                StringAssert.Contains("[ValidateAntiForgeryToken]", block, name);
                StringAssert.Contains("[PermissionAuthorize(", block, name);
                StringAssert.Contains("[HttpPost", block, name);
            }

            var indexBlock = MethodBlock(source, "Index");
            StringAssert.DoesNotContain("[PermissionAuthorize(", indexBlock, "Index is for every signed-in user");

            var streamMatch = Regex.Match(
                source,
                @"\[AcceptVerbs[^\]]*\][\s\S]*?public\s+ActionResult\s+Stream\s*\(");
            Assert.IsTrue(streamMatch.Success, "Expected Stream action");
            var streamStart = source.LastIndexOf('[', streamMatch.Index);
            var streamBlock = source.Substring(streamStart, streamMatch.Index + streamMatch.Length - streamStart);
            StringAssert.DoesNotContain("[PermissionAuthorize(", streamBlock, "Stream is for every signed-in user");
        }
    }
}