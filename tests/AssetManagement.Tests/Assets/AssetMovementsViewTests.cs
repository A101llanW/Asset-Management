using System;
using System.IO;
using NUnit.Framework;

namespace AssetManagement.Tests.Assets
{
    /// <summary>
    /// 5ff465c (live search) opened the live-results wrapper inside the Razor else block of AssetMovements/Index, so the
    /// view failed to parse ("The else block is missing a closing }"). The wrapper opens after the filter block and
    /// closes at the end of the view.
    /// </summary>
    [TestFixture]
    public class AssetMovementsViewTests
    {
        private static string ReadView()
        {
            var directory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (directory != null)
            {
                var path = Path.Combine(directory.FullName, "src", "AssetManagement.Web", "Views", "AssetMovements", "Index.cshtml");
                if (File.Exists(path))
                {
                    return File.ReadAllText(path).Replace("\r\n", "\n");
                }

                directory = directory.Parent;
            }

            Assert.Inconclusive("AssetMovements/Index.cshtml not found.");
            return null;
        }

        [Test]
        public void LiveResultsWrapper_OpensAfterFilterElseBlock_AndClosesAtEnd()
        {
            var view = ReadView();
            StringAssert.Contains("    </form>\n}\n<div id=\"amAssetMovementsLiveResults\" data-live-results>\n@if (isBatch)", view);
            StringAssert.DoesNotContain("</form>\n<div id=\"amAssetMovementsLiveResults\"", view);
            Assert.AreEqual(1, view.Split(new[] { "id=\"amAssetMovementsLiveResults\"" }, StringSplitOptions.None).Length - 1);
            StringAssert.EndsWith("}\n</div>\n", view.EndsWith("\n") ? view : view + "\n");
        }
    }
}
