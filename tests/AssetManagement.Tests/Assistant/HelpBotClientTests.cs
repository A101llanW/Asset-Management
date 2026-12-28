using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Text.RegularExpressions;
using AssetManagement.Tests.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant
{
    [TestFixture]
    public class HelpBotClientTests
    {
        [Test]
        public void NodeHelpBotClientTests_Pass()
        {
            var script = TestRepoFiles.RepoFile("tests", "js", "help-bot-client.test.js");
            var info = new ProcessStartInfo("node", "\"" + script + "\"")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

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
                Assert.Fail("node help-bot-client tests timed out");
            }

            Assert.AreEqual(0, process.ExitCode, output);
            StringAssert.Contains("failed=0", output);
        }

        [Test]
        public void Layout_StillHidesHelpBotInLiveMarkup()
        {
            var layout = TestRepoFiles.Read("src", "AssetManagement.Web", "Views", "Shared", "_Layout.cshtml");
            var live = Regex.Replace(layout, @"@\*.*?\*@", string.Empty, RegexOptions.Singleline);
            StringAssert.DoesNotContain("_HelpBot", live);
            StringAssert.DoesNotContain("help-bot-boot.js", live);
        }

        [Test]
        public void SiteCss_NoHelpBotPanelRules()
        {
            var css = TestRepoFiles.Read("src", "AssetManagement.Web", "Content", "css", "site.css");
            StringAssert.DoesNotContain(".am-helpbot-panel", css);
            StringAssert.DoesNotContain(".am-helpbot-toggle", css);
        }

        [Test]
        public void HelpBotPartial_HasLazyBootAndAntiforgery()
        {
            var partial = TestRepoFiles.Read("src", "AssetManagement.Web", "Views", "Shared", "_HelpBot.cshtml");
            StringAssert.Contains("data-boot-src", partial);
            StringAssert.Contains("data-runtime-src", partial);
            StringAssert.Contains("data-guide-src", partial);
            StringAssert.Contains("data-css-href", partial);
            StringAssert.Contains("data-assistant-mode", partial);
            StringAssert.Contains("@Html.AntiForgeryToken()", partial);
            StringAssert.Contains("amHelpBotStop", partial);
            StringAssert.Contains("amHelpBotStatus", partial);
            StringAssert.Contains("help-bot-boot.js", partial);
        }

        [Test]
        public void HelpBotScripts_WithinSizeBudgets()
        {
            var boot = TestRepoFiles.RepoFile("src", "AssetManagement.Web", "Scripts", "app", "help-bot-boot.js");
            var runtime = TestRepoFiles.RepoFile("src", "AssetManagement.Web", "Scripts", "app", "help-bot-runtime.js");
            var css = TestRepoFiles.RepoFile("src", "AssetManagement.Web", "Content", "css", "help-bot.css");

            var bootLen = new System.IO.FileInfo(boot).Length;
            var runtimeLen = new System.IO.FileInfo(runtime).Length;
            var cssLen = new System.IO.FileInfo(css).Length;

            Assert.LessOrEqual(bootLen, 1536, "help-bot-boot.js exceeds 1.5 KB budget");
            Assert.LessOrEqual(runtimeLen, 12 * 1024, "help-bot-runtime.js exceeds 12 KB budget");
            Assert.LessOrEqual(cssLen, 6 * 1024, "help-bot.css exceeds 6 KB budget");
        }
    }
}