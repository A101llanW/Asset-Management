using System.Text.RegularExpressions;
using AssetManagement.Tests.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Requisitions
{
    /// <summary>File-read helpers for QA six requisition script tests (controller tests stay on legacy MVC until Web ports).</summary>
    public static class QaSixRequisitionTestSupport
    {
        public static void AssertIe11Safe(string js)
        {
            Assert.IsFalse(js.Contains("=>"), "no arrow functions (IE11)");
            Assert.IsFalse(Regex.IsMatch(js, @"\b(let|const|class)\s"), "no let/const/class (IE11)");
            Assert.IsFalse(js.Contains("`"), "no template literals (IE11)");
        }

        public static string Read(params string[] parts) => TestRepoFiles.Read(parts);
    }
}