using System.IO;
using System.Text.RegularExpressions;
using AssetManagement.Application.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Assets
{
    [TestFixture]
    public class AssetTagReplaceTests
    {
        [Test]
        public void Reasons_AreTheFourAgreedChoices()
        {
            CollectionAssert.AreEqual(
                new[] { "Tag fell off", "Tag damaged or unreadable", "Tag lost", "Other" },
                AssetTagReplaceRules.Reasons);
        }

        [Test]
        public void Other_RequiresANote_UpTo300Characters()
        {
            Assert.AreEqual("Add a short note when the reason is Other.", AssetTagReplaceRules.ValidateReason("Other", " "));
            Assert.AreEqual("The note can be at most 300 characters.", AssetTagReplaceRules.ValidateReason("Other", new string('x', 301)));
            Assert.IsNull(AssetTagReplaceRules.ValidateReason("Other", "fell off during PE"));
            Assert.IsNull(AssetTagReplaceRules.ValidateReason("Tag lost", null));
            Assert.AreEqual("Choose a reason for replacing the tag.", AssetTagReplaceRules.ValidateReason("", null));
        }

        [Test]
        public void CurrentTagConfirm_IsCaseInsensitive()
        {
            Assert.IsTrue(AssetTagReplaceRules.CurrentTagMatches(" ss-mu-158 ", "SS-MU-158"));
            Assert.IsFalse(AssetTagReplaceRules.CurrentTagMatches("SS-MU-157", "SS-MU-158"));
        }

        [Test]
        public void ArchivedSpareTag_KeepsTheRecordId_AndFitsTheTagColumn()
        {
            Assert.AreEqual("SP-001-USED-42", AssetTagReplaceRules.ArchivedSpareTag("SP-001", 42));
            var archived = AssetTagReplaceRules.ArchivedSpareTag(new string('A', 60), 99);
            Assert.LessOrEqual(archived.Length, 60);
            StringAssert.EndsWith("-USED-99", archived);
        }

        [Test]
        public void ConcurrentPick_UsesTheAgreedMessage()
        {
            Assert.AreEqual("That spare tag was just used by someone else", AssetTagReplaceRules.ConcurrentSpareMessage);
            Assert.AreEqual("TagReplace", AssetTagReplaceRules.BatchStatus);
        }

        [Test]
        public void SpareRoom_IsNamedSpareTags()
        {
            Assert.IsTrue(AssetTagReplaceRules.IsSpareRoomName(" Spare Tags "));
            Assert.IsFalse(AssetTagReplaceRules.IsSpareRoomName("Music Room"));
        }

        [Test]
        public void DetailsPage_HasReplaceTagButton_ForEditors()
        {
            var view = ReadRepo("src", "AssetManagement.Web", "Views", "Assets", "Details.cshtml");
            StringAssert.Contains("Replace tag", view);
            StringAssert.Contains("ReplaceTag", view);
        }

        [Test]
        public void RenameUndo_StillRequiresAppliedStatus()
        {
            var store = ReadRepo("src", "AssetManagement.Infrastructure", "Queries", "AssetTagRenameStore.cs");
            StringAssert.Contains("string.Equals(status, \"Applied\"", store);
        }

        private static string ReadRepo(params string[] parts)
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AssetManagementModule.sln")))
            {
                dir = dir.Parent;
            }

            Assert.IsNotNull(dir, "repo root not found");
            return File.ReadAllText(Path.Combine(dir.FullName, Path.Combine(parts)));
        }
    }
}
