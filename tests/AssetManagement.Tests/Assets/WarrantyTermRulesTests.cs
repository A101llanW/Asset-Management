using System;
using System.Linq;
using AssetManagement.Application.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Assets
{
    /// <summary>2026-11-13 Create similar (Q15): warranty end = start + length - 1 day; the length is read back from old data.</summary>
    [TestFixture]
    public class WarrantyTermRulesTests
    {
        [TestCase("2026-01-01", 12, "months", "2026-12-31")]
        [TestCase("2026-03-15", 12, "months", "2027-03-14")]
        [TestCase("2026-01-01", 1, "months", "2026-01-31")]
        [TestCase("2026-01-01", 90, "days", "2026-03-31")]
        [TestCase("2026-01-01", 1, "days", "2026-01-01")]
        [TestCase("2024-02-29", 12, "months", "2025-02-28")]
        [TestCase("2026-01-31", 1, "months", "2026-02-28")]
        [TestCase("2024-01-31", 1, "months", "2024-02-29")]
        [TestCase("2026-01-01", 24, "MONTHS", "2027-12-31")]
        [TestCase("2026-01-01", 30, " Days ", "2026-01-30")]
        public void EndDate_IsStartPlusLengthMinusOneDay(string start, int length, string unit, string expected)
        {
            Assert.AreEqual(DateTime.Parse(expected), WarrantyTermRules.EndDate(DateTime.Parse(start), length, unit));
        }

        [TestCase(null)]
        [TestCase(0)]
        [TestCase(-5)]
        public void EndDate_NoLength_NoWarranty(int? length)
        {
            Assert.IsNull(WarrantyTermRules.EndDate(new DateTime(2026, 1, 1), length, "months"));
        }

        [Test]
        public void Derive_MonthsByTheRule_AndOldExactMonths()
        {
            var ruled = WarrantyTermRules.Derive(new DateTime(2025, 1, 1), new DateTime(2025, 12, 31), null);
            Assert.AreEqual(12, ruled.Length);
            Assert.AreEqual(WarrantyTermRules.Months, ruled.Unit);
            Assert.IsFalse(ruled.Estimated);

            var exact = WarrantyTermRules.Derive(new DateTime(2025, 1, 1), new DateTime(2026, 1, 1), null);
            Assert.AreEqual(12, exact.Length);
            Assert.AreEqual(WarrantyTermRules.Months, exact.Unit);
        }

        [Test]
        public void Derive_OddLength_IsDays()
        {
            var term = WarrantyTermRules.Derive(new DateTime(2026, 1, 1), new DateTime(2026, 3, 31), null);
            Assert.AreEqual(3, term.Length, "1 Jan - 31 Mar is exactly 3 months by the rule");
            var days = WarrantyTermRules.Derive(new DateTime(2026, 1, 1), new DateTime(2026, 1, 20), null);
            Assert.AreEqual(20, days.Length);
            Assert.AreEqual(WarrantyTermRules.Days, days.Unit);
        }

        [Test]
        public void Derive_EndOnly_IsEstimatedFromThePurchaseDate()
        {
            var term = WarrantyTermRules.Derive(null, new DateTime(2026, 6, 30), new DateTime(2025, 7, 1));
            Assert.AreEqual(12, term.Length);
            Assert.IsTrue(term.Estimated);
            StringAssert.Contains("estimated", WarrantyTermRules.Describe(term));
        }

        [Test]
        public void Derive_NoEnd_OrEndBeforeStart_IsNoWarranty()
        {
            Assert.IsNull(WarrantyTermRules.Derive(new DateTime(2026, 1, 1), null, null));
            Assert.IsNull(WarrantyTermRules.Derive(new DateTime(2026, 1, 1), new DateTime(2025, 1, 1), null));
            Assert.IsNull(WarrantyTermRules.Derive(null, new DateTime(2026, 1, 1), null));
        }

        [Test]
        public void Derive_RoundTripsWithEndDate()
        {
            var start = new DateTime(2026, 1, 31);
            for (var months = 1; months <= 36; months++)
            {
                var end = WarrantyTermRules.EndDate(start, months, "months");
                var term = WarrantyTermRules.Derive(start, end, null);
                Assert.AreEqual(months, term.Length, "months " + months);
                Assert.AreEqual(WarrantyTermRules.Months, term.Unit);
            }
        }

        [Test]
        public void Validate_Limits()
        {
            Assert.IsNull(WarrantyTermRules.Validate(null, "months"));
            Assert.IsNull(WarrantyTermRules.Validate(0, "months"));
            Assert.IsNull(WarrantyTermRules.Validate(120, "months"));
            Assert.IsNull(WarrantyTermRules.Validate(3650, "days"));
            Assert.AreEqual("Warranty length must be 0 to 120 months.", WarrantyTermRules.Validate(121, "months"));
            Assert.AreEqual("Warranty length must be 0 to 120 months.", WarrantyTermRules.Validate(-1, null));
            Assert.AreEqual("Warranty length must be 0 to 3650 days.", WarrantyTermRules.Validate(3651, "days"));
        }

        [Test]
        public void Describe_Singular_Plural()
        {
            Assert.AreEqual("1 month", WarrantyTermRules.Describe(new WarrantyTermRules.Term { Length = 1, Unit = "months" }));
            Assert.AreEqual("90 days", WarrantyTermRules.Describe(new WarrantyTermRules.Term { Length = 90, Unit = "days" }));
            Assert.AreEqual(string.Empty, WarrantyTermRules.Describe(null));
        }

        [Test]
        public void CreateSimilarRules_QuantityAndSerials()
        {
            Assert.IsFalse(CreateSimilarRules.IsValidQuantity(0));
            Assert.IsTrue(CreateSimilarRules.IsValidQuantity(1));
            Assert.IsTrue(CreateSimilarRules.IsValidQuantity(100));
            Assert.IsFalse(CreateSimilarRules.IsValidQuantity(101));
            Assert.IsNull(CreateSimilarRules.NormalizeSerial("   "));
            Assert.AreEqual("SN-1", CreateSimilarRules.NormalizeSerial(" SN-1 "));

            var duplicates = CreateSimilarRules.FindDuplicateSerials(new[] { "a", null, "B", "A", " b", "a" });
            Assert.AreEqual(2, duplicates.Count);
            Assert.AreEqual("Rows 1, 4 and 6 have the same serial a.", CreateSimilarRules.DuplicateSerialMessage(duplicates[0]));
            Assert.AreEqual("Rows 3 and 5 have the same serial B.", CreateSimilarRules.DuplicateSerialMessage(duplicates[1]));
            Assert.AreEqual(0, CreateSimilarRules.FindDuplicateSerials(new string[] { null, "", " " }).Count);
        }
    }
}
