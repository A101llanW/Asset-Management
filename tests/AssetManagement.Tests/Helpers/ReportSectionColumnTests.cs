using System.Collections.Generic;
using AssetManagement.Application.Helpers;
using AssetManagement.Domain.Entities;
using NUnit.Framework;

namespace AssetManagement.Tests.Helpers
{
    /// <summary>QA S1.10 / migration 116: the asset register export has a Section column from the company's own sections.</summary>
    [TestFixture]
    public class ReportSectionColumnTests
    {
        private static SectionCatalog Catalog()
        {
            return new SectionCatalog(new[]
            {
                new OrganizationSection { Id = 2, OrganizationId = 1, Code = "PREP", Name = "Prep", DisplayOrder = 1, IsActive = true },
                new OrganizationSection { Id = 3, OrganizationId = 1, Code = "SENIOR", Name = "Senior School", DisplayOrder = 2, IsActive = true },
                new OrganizationSection { Id = 4, OrganizationId = 1, Code = "OLEVEL", Name = "O levels", ParentSectionId = 3, DisplayOrder = 1, IsActive = true }
            });
        }

        [Test]
        public void Label_UsesTheUnitsSection_InheritedFromItsParent_AndIsBlankWithoutOne()
        {
            var sections = ReportSectionColumn.LoadSections(new List<Department>
            {
                new Department { Id = 1, Name = "Gala", SectionId = 2 },
                new Department { Id = 2, Name = "Year 10", SectionId = 4 },
                new Department { Id = 3, Name = "10A", ParentDepartmentId = 2 },
                new Department { Id = 5, Name = "Bursary" }
            }, Catalog());

            Assert.AreEqual("Prep", ReportSectionColumn.Label(1, sections));
            Assert.AreEqual("Senior School / O levels", ReportSectionColumn.Label(2, sections));
            Assert.AreEqual("Senior School / O levels", ReportSectionColumn.Label(3, sections));
            Assert.AreEqual(string.Empty, ReportSectionColumn.Label(5, sections), "school-wide");
            Assert.AreEqual(string.Empty, ReportSectionColumn.Label(null, sections));
            Assert.AreEqual(string.Empty, ReportSectionColumn.Label(99, sections));
            Assert.AreEqual(string.Empty, ReportSectionColumn.Label(1, null));
        }

        [Test]
        public void ZeroSections_NoLabels()
        {
            var sections = ReportSectionColumn.LoadSections(new List<Department> { new Department { Id = 1, Name = "Gala", SectionId = 2 } }, SectionCatalog.Empty);
            Assert.AreEqual(0, sections.Count);
        }
    }
}
