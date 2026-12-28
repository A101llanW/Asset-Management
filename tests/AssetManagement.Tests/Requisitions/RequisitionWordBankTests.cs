using System;
using System.IO;
using System.Linq;
using AssetManagement.Application.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Requisitions
{
    /// <summary>Requisition wizard: word-bank item search ("seat" finds foldable chairs) and the wizard page wiring.</summary>
    [TestFixture]
    public class RequisitionWordBankTests
    {
        // Sub-type names as they appear in the Test-WF catalog (typos included on purpose).
        private static readonly string[] Catalog =
        {
            "Black foldable chair", "Folding chair", "Black folderable chair", "Office chair", "Plastic stool",
            "Dell Latitude laptop", "HP EliteBook notebook computer", "Desktop computer", "Whiteboard", "Black couch",
            "Projector", "Glass"
        };

        [Test]
        public void Seat_FindsFoldableChairs()
        {
            var hits = RequisitionWordBank.Search("seat", Catalog, x => x);
            CollectionAssert.Contains(hits, "Black foldable chair");
            CollectionAssert.Contains(hits, "Folding chair");
            CollectionAssert.Contains(hits, "Black folderable chair");
            CollectionAssert.Contains(hits, "Plastic stool");
            CollectionAssert.Contains(hits, "Black couch");
            CollectionAssert.DoesNotContain(hits, "Whiteboard");
        }

        [Test]
        public void IsCaseInsensitive_AndReadsPlurals()
        {
            Assert.IsTrue(RequisitionWordBank.Matches("SEAT", "Black Foldable CHAIR"));
            Assert.IsTrue(RequisitionWordBank.Matches("Seats", "Folding chair"));
            Assert.IsTrue(RequisitionWordBank.Matches("chairs", "Office chair"));
        }

        [Test]
        public void Laptop_FindsNotebookComputers()
        {
            var hits = RequisitionWordBank.Search("laptop", Catalog, x => x);
            Assert.AreEqual("Dell Latitude laptop", hits.First(), "plain name hits come first");
            CollectionAssert.Contains(hits, "HP EliteBook notebook computer");
            CollectionAssert.DoesNotContain(hits, "Office chair");
        }

        [Test]
        public void NormalNameSearch_StillWorks()
        {
            Assert.IsTrue(RequisitionWordBank.Matches("proj", "Projector"), "part of a name");
            Assert.IsTrue(RequisitionWordBank.Matches("black fold", "Black foldable chair"));
            Assert.IsFalse(RequisitionWordBank.Matches("", "Projector"));
            Assert.IsFalse(RequisitionWordBank.Matches("   ", "Projector"));
        }

        [Test]
        public void SeveralWords_MustAllMatch_ByNameOrWordBank()
        {
            Assert.IsTrue(RequisitionWordBank.Matches("foldable seat", "Folding chair"));
            Assert.IsTrue(RequisitionWordBank.Matches("black seat", "Black folderable chair"));
            Assert.IsFalse(RequisitionWordBank.Matches("foldable seat", "Office chair"));
        }

        [Test]
        public void WordBankWords_MatchWholeWordsOnly()
        {
            // "ac" (air conditioner) must not match the letters inside "black" or "glass".
            Assert.IsFalse(RequisitionWordBank.Matches("air conditioner", "Black couch"));
            Assert.IsTrue(RequisitionWordBank.Matches("air conditioner", "Split AC 12000 BTU"));
            Assert.IsFalse(RequisitionWordBank.Matches("seat", "Glass"));
        }

        [Test]
        public void Normalize_DropsApostrophesAndPunctuation()
        {
            Assert.AreEqual("teachers chair", RequisitionWordBank.Normalize("Teacher\u2019s  chair!"));
            Assert.AreEqual("trs chair", RequisitionWordBank.Normalize("Trs. Chair"));
            Assert.AreEqual("chair", RequisitionWordBank.Singular("chairs"));
            Assert.AreEqual("bench", RequisitionWordBank.Singular("benches"));
            Assert.AreEqual("glass", RequisitionWordBank.Singular("glass"));
            Assert.AreEqual("ups", RequisitionWordBank.Singular("ups"));
        }

        [Test]
        public void EntriesForScript_StartWithTheWord_AndIncludeSeat()
        {
            var entries = RequisitionWordBank.EntriesForScript();
            var seat = entries.FirstOrDefault(e => e[0] == "seat");
            Assert.IsNotNull(seat);
            CollectionAssert.Contains(seat, "chair");
            CollectionAssert.Contains(seat, "foldable chair");
            CollectionAssert.Contains(seat, "stool");
            Assert.IsTrue(entries.All(e => e.Length >= 2 && e.All(w => w == RequisitionWordBank.Normalize(w))), "entries are stored normalized");
        }

        [Test]
        public void SearchHandlesNulls()
        {
            Assert.AreEqual(0, RequisitionWordBank.Search<string>("seat", null, x => x).Count);
            Assert.AreEqual(0, RequisitionWordBank.Search("seat", Catalog, null).Count);
            Assert.IsFalse(RequisitionWordBank.Matches(null, "chair"));
            Assert.IsFalse(RequisitionWordBank.Matches("seat", null));
        }

        // ---- page wiring (file rules; nothing here touches a database) ----

        private static string RepositoryRoot()
        {
            var directory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (directory != null && !File.Exists(Path.Combine(directory.FullName, "AssetManagementModule.sln")))
            {
                directory = directory.Parent;
            }

            Assert.IsNotNull(directory, "repository root not found");
            return directory.FullName;
        }

        private static string Read(params string[] parts)
        {
            return File.ReadAllText(Path.Combine(new[] { RepositoryRoot() }.Concat(parts).ToArray()));
        }

        [Test]
        public void CreatePage_HasFourSteps_AndKeepsTheSameFieldNames()
        {
            var view = Read("src", "AssetManagement.Web", "Views", "PurchaseRequests", "Create.cshtml");
            for (var i = 1; i <= 4; i++)
            {
                StringAssert.Contains("data-am-wiz-step=\"" + i + "\"", view);
                StringAssert.Contains("data-am-wiz-go=\"" + i + "\"", view);
            }

            Assert.Less(view.IndexOf("data-am-wiz-step=\"1\"", StringComparison.Ordinal), view.IndexOf("id=\"requisition-target\"", StringComparison.Ordinal));
            Assert.Less(view.IndexOf("data-am-wiz-step=\"2\"", StringComparison.Ordinal), view.IndexOf("id=\"purchase-line-items\"", StringComparison.Ordinal));
            Assert.Less(view.IndexOf("data-am-wiz-step=\"3\"", StringComparison.Ordinal), view.IndexOf("m => m.Justification", StringComparison.Ordinal));
            StringAssert.Contains("RequisitionWordBank.EntriesForScript()", view);
            StringAssert.Contains("requisition-wizard.js", view);
            // The finder input has no name, so it is never posted.
            var finder = view.Substring(view.IndexOf("id=\"am-req-find-input\"", StringComparison.Ordinal) - 40, 200);
            StringAssert.DoesNotContain("name=", finder);
        }

        [Test]
        public void WizardFiles_AreDeployedWithTheSite()
        {
            var csproj = Read("src", "AssetManagement.Web", "AssetManagement.Web.csproj");
            StringAssert.Contains("Scripts\\app\\requisition-wizard.js", csproj);
            StringAssert.Contains("Content\\css\\requisition-wizard.css", csproj);
        }
    }
}
