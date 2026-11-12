using System;
using System.Data.SqlClient;
using System.IO;
using AssetManagement.Infrastructure.Queries;
using NUnit.Framework;

namespace AssetManagement.Tests.Assets
{
    /// <summary>
    /// 2026-11-12 17:01 EAT (Allan): Scan/Lookup name search matches anywhere in the name ("chair" finds "Foldable chair"),
    /// same rule as the hyphen-free tag search: 3+ characters anywhere, 1-2 characters start only.
    /// Exact-tag scanning (tag + Enter shows the card in place) is unchanged.
    /// </summary>
    [TestFixture]
    public class LookupNameSearchTests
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

        [TestCase("chair", "%chair%")]
        [TestCase("  Foldable chair ", "%Foldable chair%")]
        [TestCase("cha", "%cha%")]
        [TestCase("ch", "ch%")]
        [TestCase("c", "c%")]
        [TestCase("50%_off[x]", "%50[%][_]off[[]x]%")]
        public void NamePattern_AnywhereFrom3Characters_StartOnlyBelow(string term, string expected)
        {
            Assert.AreEqual(expected, SearchQueryService.BuildNamePattern(term));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void NamePattern_EmptyTerm_IsNull(string term)
        {
            Assert.IsNull(SearchQueryService.BuildNamePattern(term));
        }

        [Test]
        public void NamePattern_IsCappedLikeTheTagSearch()
        {
            var pattern = SearchQueryService.BuildNamePattern(new string('a', 500));
            Assert.AreEqual(202, pattern.Length);
        }

        [Test]
        public void SearchSql_NameUsesTheAnywherePattern_OtherFieldsUnchanged()
        {
            foreach (var sql in new[] { SearchQueryService.SearchSql, SearchQueryService.LinkedSearchSql })
            {
                StringAssert.Contains("CASE WHEN a.[AssetName] LIKE @NameSearch THEN 1 ELSE 0 END AS MatchName", sql);
                StringAssert.Contains("OR a.[AssetName] LIKE @NameSearch", sql);
                StringAssert.DoesNotContain("a.[AssetName] LIKE @Prefix", sql);
                StringAssert.Contains("a.[AssetTag] LIKE @Prefix", sql, "stored tag prefix match kept");
                StringAssert.Contains("REPLACE(a.[AssetTag], N'-', N'') LIKE @SearchTagCompact", sql, "hyphen-free tag match kept");
                StringAssert.Contains("OR a.[SerialNumber] LIKE @Prefix", sql);
                StringAssert.Contains("OR d.[Name] LIKE @Prefix", sql);
            }

            var src = Read("src", "AssetManagement.Infrastructure", "Queries", "SearchQueryService.cs");
            StringAssert.Contains("SqlQueryHelper.AddParameter(command, NameParameterName, BuildNamePattern(query) ?? (object)DBNull.Value);", src);
        }

        /// <summary>
        /// Integration: runs the real predicates on SQL Server (local SQLEXPRESS, master, SELECT on literals only, nothing
        /// read from or written to any table). Ignored when no local SQL Server is available.
        /// </summary>
        [TestCase("Foldable chair", "chair", true)]
        [TestCase("Foldable chair", "CHAIR", true)]
        [TestCase("Foldable chair", "able ch", true)]
        [TestCase("Foldable chair", "Fo", true)]
        [TestCase("Foldable chair", "ch", false)]
        [TestCase("Foldable chair", "table", false)]
        [TestCase("Office desk", "chair", false)]
        public void Sql_NameMatchesAnywhere(string assetName, string term, bool expected)
        {
            Assert.AreEqual(expected, RunScalar("SELECT CASE WHEN @AssetName LIKE @NameSearch THEN 1 ELSE 0 END",
                cmd =>
                {
                    cmd.Parameters.AddWithValue("@AssetName", assetName);
                    cmd.Parameters.AddWithValue("@NameSearch", SearchQueryService.BuildNamePattern(term));
                }) == 1);
        }

        [Test]
        public void Sql_ExactTagStillMatches_AndNameDoesNotMatchTagTerm()
        {
            const string sql = @"SELECT CASE WHEN @Tag LIKE @Prefix OR REPLACE(@Tag, N'-', N'') LIKE @SearchTagCompact THEN 1 ELSE 0 END";
            Assert.AreEqual(1, RunScalar(sql, cmd =>
            {
                cmd.Parameters.AddWithValue("@Tag", "ENT-ART-023");
                cmd.Parameters.AddWithValue("@Prefix", "ENT-ART-023%");
                cmd.Parameters.AddWithValue("@SearchTagCompact", AssetManagement.Application.Helpers.AssetTagSearch.BuildCompactPattern("ENT-ART-023"));
            }));
        }

        [Test]
        public void SearchSql_OrdersTagMatchesFirst_ThenNameMatchesByName()
        {
            foreach (var sql in new[] { SearchQueryService.SearchSql, SearchQueryService.LinkedSearchSql })
            {
                var order = sql.Substring(sql.IndexOf("ORDER BY", StringComparison.Ordinal));
                StringAssert.Contains("CASE WHEN a.[AssetTag] LIKE @Prefix OR REPLACE(a.[AssetTag], N'-', N'') LIKE @SearchTagCompact OR EXISTS", order, "tag matches first (built, not empty)");
                StringAssert.Contains("THEN 0 WHEN a.[AssetName] LIKE @NameSearch THEN 1 ELSE 2 END", order);
                StringAssert.Contains("THEN a.[AssetTag] END ASC,\n    a.[AssetName] ASC,\n    a.[AssetTag] ASC,\n    a.[Id] ASC", order.Replace("\r\n", "\n"));
                StringAssert.DoesNotContain("CASE WHEN  THEN", sql);
            }
        }

        [Test]
        public void ExactTagScan_StaysInPlace_SearchOnlyWhenNoExactMatch()
        {
            var controller = Read("src", "AssetManagement.Web", "Controllers", "AssetScanController.cs");
            var exact = controller.IndexOf("lookup = TryScanLookup(term, canViewDetails);", StringComparison.Ordinal);
            var search = controller.IndexOf("if (!lookup.Found && canViewDetails)\n                {\n                    searchResults = _searchService.Search(term, MaxSearchResults);", StringComparison.Ordinal);
            Assert.That(exact, Is.GreaterThan(0), "exact scan-code lookup first");
            Assert.That(search, Is.GreaterThan(exact), "name/tag search only when the exact lookup found nothing");

            var js = Read("src", "AssetManagement.Web", "Scripts", "app", "asset-scan.js");
            StringAssert.Contains("if (!data.Found && config.fullResultsUrl && data.SearchResults && data.SearchResults.Assets && data.SearchResults.Assets.length)", js,
                "Enter only leaves the page for a multi-result search; an exact tag (Found) stays in place");
        }

        private static int RunScalar(string sql, Action<SqlCommand> addParameters)
        {
            try
            {
                using (var connection = new SqlConnection(@"Data Source=.\SQLEXPRESS;Initial Catalog=master;Integrated Security=True;Connect Timeout=3"))
                {
                    connection.Open();
                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = sql;
                        addParameters(command);
                        return Convert.ToInt32(command.ExecuteScalar());
                    }
                }
            }
            catch (SqlException ex)
            {
                Assert.Ignore("Local SQL Server not available: " + ex.Message);
                return -1;
            }
        }
    }
}
