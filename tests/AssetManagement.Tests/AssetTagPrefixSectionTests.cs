using System;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Helpers;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;
using NUnit.Framework;

namespace AssetManagement.Tests
{
    /// <summary>
    /// Section-aware tag prefixes (migration 116: the prefix lives on the company's own section). NEW assets only:
    /// existing tags never change and the rename tool never retags because of a section prefix.
    /// </summary>
    [TestFixture]
    public class AssetTagPrefixSectionTests
    {
        private const int PrepSection = 1;
        private const int SeniorSection = 2;
        private const int OLevels = 3;

        private static Dictionary<int, Department> Tree(string gradeOverride = null, string roomOverride = null)
        {
            return new List<Department>
            {
                // No section: Year 2 > G2A (class)
                new Department { Id = 1, Name = "Year 2", Code = "G2", DepartmentKind = DepartmentKind.Grade, AssetTagPrefix = gradeOverride },
                new Department { Id = 2, Name = "G2A", Code = "G2A", ParentDepartmentId = 1, DepartmentKind = DepartmentKind.Class },
                // Section 1: a Year, its class and an independent room "Gala Hall"
                new Department { Id = 10, Name = "Year 3", Code = "G03", DepartmentKind = DepartmentKind.Grade, SectionId = PrepSection },
                new Department { Id = 11, Name = "3 Red", Code = "G03R", ParentDepartmentId = 10, DepartmentKind = DepartmentKind.Class, SectionId = PrepSection },
                new Department { Id = 12, Name = "Gala Hall", Code = "GALA", DepartmentKind = DepartmentKind.Room, SectionId = PrepSection, AssetTagPrefix = roomOverride },
                new Department { Id = 13, Name = "Senior Hall", Code = "SHALL", DepartmentKind = DepartmentKind.Room, SectionId = SeniorSection },
                // A class with no SectionId of its own under a Year in a sub-group: the nearest ancestor's section applies.
                new Department { Id = 20, Name = "Year 10", Code = "G10", DepartmentKind = DepartmentKind.Grade, SectionId = OLevels },
                new Department { Id = 21, Name = "10A", Code = "G10A", ParentDepartmentId = 20, DepartmentKind = DepartmentKind.Class }
            }.ToDictionary(x => x.Id);
        }

        private static IDictionary<int, string> Prefixes(string prep, string senior = null)
        {
            var d = new Dictionary<int, string>();
            if (prep != null) d[PrepSection] = prep;
            if (senior != null) d[SeniorSection] = senior;
            return d;
        }

        private static SectionCatalog Catalog(string prepPrefix, string seniorPrefix, string oLevelsPrefix = null, bool prepActive = true)
        {
            return new SectionCatalog(new[]
            {
                new OrganizationSection { Id = PrepSection, OrganizationId = 21, Code = "PREP", Name = "Prep", TagPrefix = prepPrefix, IsActive = prepActive },
                new OrganizationSection { Id = SeniorSection, OrganizationId = 21, Code = "SENIOR", Name = "Senior School", TagPrefix = seniorPrefix, IsActive = true },
                new OrganizationSection { Id = OLevels, OrganizationId = 21, Code = "OLEVELS", Name = "O levels", ParentSectionId = SeniorSection, TagPrefix = oLevelsPrefix, IsActive = true }
            });
        }

        [Test]
        public void SectionPrefix_GivesPrefixedTagsForThatSectionOnly()
        {
            var prep = AssetTagPrefixResolver.Resolve(12, Tree(), null, Prefixes("PP"));
            Assert.AreEqual("PP-GALA", prep.Prefix);
            Assert.AreEqual(AssetTagPrefixResolver.SourceSectionPrefix, prep.Source);
            Assert.AreEqual("PP-GALA-001", AssetTagPrefixResolver.FormatTag(prep.Prefix, 1));

            var other = AssetTagPrefixResolver.Resolve(2, Tree(), null, Prefixes("PP"));
            Assert.AreEqual("G2-G2A", other.Prefix, "a section prefix never touches units outside the section");
            Assert.AreEqual(AssetTagPrefixResolver.SourceDerivedDefault, other.Source);
        }

        [Test]
        public void SectionClass_UsesTheClassAsTheRoomSegment()
        {
            Assert.AreEqual("PP-G03R", AssetTagPrefixResolver.Resolve(11, Tree(), null, Prefixes("PP")).Prefix);
        }

        [Test]
        public void SectionPrefixOnTwoSections()
        {
            var p = Prefixes("PP", "SS");
            Assert.AreEqual("PP-GALA", AssetTagPrefixResolver.Resolve(12, Tree(), null, p).Prefix);
            Assert.AreEqual("SS-SHALL", AssetTagPrefixResolver.Resolve(13, Tree(), null, p).Prefix);
            Assert.AreEqual("G2-G2A", AssetTagPrefixResolver.Resolve(2, Tree(), null, p).Prefix, "no section = no section prefix");
        }

        [Test]
        public void SubGroup_AlwaysUsesItsSectionsPrefix_AndAClassInheritsItsYearsSection()
        {
            var options = AssetTagPrefixResolver.GetOptions(new Dictionary<string, string>(), Catalog("PP", "SS"));
            Assert.AreEqual("SS", options.SectionPrefixes[OLevels], "O levels has no prefix of its own: Senior School's applies");
            Assert.AreEqual("SS-G10A", AssetTagPrefixResolver.ResolveWithOptions(21, Tree(), options).Prefix);

            var own = AssetTagPrefixResolver.GetOptions(null, Catalog("PP", "SS", "OL"));
            Assert.AreEqual("SS-G10A", AssetTagPrefixResolver.ResolveWithOptions(21, Tree(), own).Prefix, "a sub-group never has its own prefix: even a stray OL value is ignored and Senior School's applies");
        }

        [Test]
        public void InactiveSection_GivesNoPrefixForNewTags_ButStaysProtectedFromRenames()
        {
            var catalog = Catalog("PP", null, null, prepActive: false);
            Assert.IsFalse(AssetTagPrefixResolver.GetSectionPrefixes(catalog).ContainsKey(PrepSection));
            Assert.IsTrue(AssetTagPrefixResolver.GetAllSectionPrefixes(catalog).Contains("PP"));
        }

        [Test]
        public void Precedence_NodeOverrideBeatsSectionPrefix_SectionPrefixBeatsTenantDefault()
        {
            var overrideWins = AssetTagPrefixResolver.Resolve(12, Tree(roomOverride: "GL"), "NIS", Prefixes("PP"));
            Assert.AreEqual("GL", overrideWins.Prefix);
            Assert.AreEqual(AssetTagPrefixResolver.SourceRoomOverride, overrideWins.Source);

            var gradeOverride = AssetTagPrefixResolver.Resolve(2, Tree(gradeOverride: "GR2"), "NIS", Prefixes(null, "SS"));
            Assert.AreEqual("GR2", gradeOverride.Prefix);

            Assert.AreEqual("PP-GALA", AssetTagPrefixResolver.Resolve(12, Tree(), "NIS", Prefixes("PP")).Prefix);

            var tenantStill = AssetTagPrefixResolver.Resolve(2, Tree(), "NIS", Prefixes("PP"));
            Assert.AreEqual("NIS", tenantStill.Prefix);
            Assert.AreEqual(AssetTagPrefixResolver.SourceTenantDefault, tenantStill.Source);
        }

        [Test]
        public void NoSectionPrefixes_BehavesExactlyLikeTheThreeArgumentResolve()
        {
            foreach (var id in new[] { 1, 2, 10, 11, 12, 13, 21 })
            {
                foreach (var tenant in new string[] { null, "NIS" })
                {
                    var old = AssetTagPrefixResolver.Resolve(id, Tree(), tenant);
                    Assert.AreEqual(old.Prefix, AssetTagPrefixResolver.Resolve(id, Tree(), tenant, null).Prefix);
                    Assert.AreEqual(old.Prefix, AssetTagPrefixResolver.Resolve(id, Tree(), tenant, Prefixes(null)).Prefix);
                    Assert.AreEqual(old.Source, AssetTagPrefixResolver.Resolve(id, Tree(), tenant, new Dictionary<int, string>()).Source);
                    Assert.AreEqual(old.Prefix, AssetTagPrefixResolver.ResolveWithOptions(id, Tree(), AssetTagPrefixResolver.GetOptions(
                        tenant == null ? null : new Dictionary<string, string> { { AssetTagPrefixResolver.TenantPrefixSettingKey, tenant } },
                        SectionCatalog.Empty)).Prefix, "a company with zero sections keeps today's tags");
                }
            }
        }

        [Test]
        public void SectionPrefix_IsNotRepeatedAndStaysWithinTheMaximumLength()
        {
            var same = new Dictionary<int, Department>
            {
                { 1, new Department { Id = 1, Name = "Prep", Code = "PP", DepartmentKind = DepartmentKind.Room, SectionId = PrepSection } }
            };
            Assert.AreEqual("PP", AssetTagPrefixResolver.Resolve(1, same, null, Prefixes("PP")).Prefix);

            var longPrefix = new string('A', 18);
            var tree = new Dictionary<int, Department>
            {
                { 1, new Department { Id = 1, Name = "Library Annex", Code = "LIBRARYANNEX", DepartmentKind = DepartmentKind.Room, SectionId = PrepSection } }
            };
            var r = AssetTagPrefixResolver.Resolve(1, tree, null, Prefixes(longPrefix));
            Assert.LessOrEqual(r.Prefix.Length, AssetTagPrefixResolver.MaxPrefixLength);
            Assert.IsTrue(r.Prefix.StartsWith(longPrefix));
        }

        [Test]
        public void GetOptionsFromSettingsAlone_HasNoSectionPrefixes_SoTheRenameToolNeverAppliesThem()
        {
            var options = AssetTagPrefixResolver.GetOptions(new Dictionary<string, string>
            {
                { AssetTagPrefixResolver.LegacySectionPrefixSettingKeyStart + "Prep", "PP" }
            });
            Assert.IsNull(options.SectionPrefixes, "old per-section settings keys are no longer read (116 copies them onto the section)");
            Assert.AreEqual("GALA", AssetTagPrefixResolver.ResolveWithOptions(12, Tree(), options).Prefix);
        }

        [Test]
        public void RenamePlanner_NeverRenamesATagThatStartsWithASectionPrefix_NoRetag()
        {
            var departments = Tree();
            Func<string, int> next = p => 1;
            Func<string, ISet<string>> taken = p => new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var candidates = new[]
            {
                new AssetTagRenameCandidate { AssetId = 1, AssetTag = "PP-GALA-004", AssetName = "Piano", DepartmentId = 12 },
                new AssetTagRenameCandidate { AssetId = 2, AssetTag = "OLD-2", AssetName = "Desk", DepartmentId = 2 },
                new AssetTagRenameCandidate { AssetId = 3, AssetTag = "XX-GALA-009", AssetName = "Chair", DepartmentId = 12 }
            };

            // As the rename tool builds it: settings only (no section prefixes applied) + every section prefix protected.
            var options = AssetTagPrefixResolver.GetOptions(new Dictionary<string, string>());
            options.ProtectedTagPrefixes = AssetTagPrefixResolver.GetAllSectionPrefixes(Catalog("PP", "SS"));
            var plan = AssetTagRenamePlanner.BuildPlan(candidates, departments, options, next, taken);

            Assert.IsFalse(plan.Any(x => x.AssetId == 1), "a printed PP- tag is never renamed, even though the derived prefix is GALA");
            Assert.AreEqual("G2-G2A-001", plan.Single(x => x.AssetId == 2).NewTag);
            Assert.AreEqual("GALA-001", plan.Single(x => x.AssetId == 3).NewTag, "the section prefix is not applied by the rename tool");

            // Changing the section prefix (PP -> KP) still protects the old PP tags only if PP is a known prefix: here it is gone,
            // so the planner would treat PP-... like any other tag; the rename tool itself is the user's explicit action.
            Assert.IsTrue(AssetTagRenamePlanner.StartsWithProtectedPrefix("pp-gala-004", new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "PP" }));
            Assert.IsFalse(AssetTagRenamePlanner.StartsWithProtectedPrefix("PPX-1", new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "PP" }));
            Assert.IsFalse(AssetTagRenamePlanner.StartsWithProtectedPrefix("PP-1", null));
        }

        [Test]
        public void RenamePlanner_SectionOverload_StillAvailableForExplicitPlans()
        {
            var departments = Tree();
            Func<string, int> next = p => 1;
            Func<string, ISet<string>> taken = p => new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var candidates = new[]
            {
                new AssetTagRenameCandidate { AssetId = 1, AssetTag = "OLD-1", AssetName = "Piano", DepartmentId = 12 },
                new AssetTagRenameCandidate { AssetId = 2, AssetTag = "OLD-2", AssetName = "Desk", DepartmentId = 2 }
            };

            var withSection = AssetTagRenamePlanner.BuildPlan(candidates, departments, null, next, taken, null, Prefixes("PP"));
            Assert.AreEqual("PP-GALA-001", withSection.Single(x => x.AssetId == 1).NewTag);
            Assert.AreEqual("G2-G2A-001", withSection.Single(x => x.AssetId == 2).NewTag);

            var without = AssetTagRenamePlanner.BuildPlan(candidates, departments, null, next, taken);
            var explicitNull = AssetTagRenamePlanner.BuildPlan(candidates, departments, null, next, taken, null, null);
            Assert.AreEqual(without.Select(x => x.NewTag).ToArray(), explicitNull.Select(x => x.NewTag).ToArray());
            Assert.AreEqual("GALA-001", without.Single(x => x.AssetId == 1).NewTag);
        }
    }
}
