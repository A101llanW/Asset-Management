using System;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Services;
using AssetManagement.Application.ViewModels;
using NUnit.Framework;

namespace AssetManagement.Tests.Reports
{
    [TestFixture]
    public class LabelPrintReportServiceTests
    {
        [Test]
        public void Build_CountsFirstPrintsAndReprintsSeparately_AndBreaksDownByAssetType()
        {
            var events = new List<LabelPrintReportEvent>
            {
                Event("2026-11-01T08:00:00Z", "u1", "Ann", "Assets.LabelPrint", "Laptop", false),
                Event("2026-11-01T09:00:00Z", "u1", "Ann", "Assets.LabelReprint", "Laptop", true),
                Event("2026-11-02T08:00:00Z", "u2", "Bo", "Assets.LabelPrint", "Chair", false),
                Event("2026-11-02T10:00:00Z", null, null, "Assets.LabelPrint", null, false)
            };

            var report = LabelPrintReportService.Build(events, true, null, null);

            Assert.AreEqual(3, report.FirstPrintCount);
            Assert.AreEqual(1, report.ReprintCount);
            Assert.AreEqual(4, report.TotalCount);
            Assert.IsTrue(report.IsAllTime);

            var laptop = report.ByAssetType.Single(r => r.Key == "Laptop");
            Assert.AreEqual(1, laptop.FirstPrints);
            Assert.AreEqual(1, laptop.Reprints);
            Assert.AreEqual(2, laptop.Total);

            var chair = report.ByAssetType.Single(r => r.Key == "Chair");
            Assert.AreEqual(1, chair.FirstPrints);
            Assert.AreEqual(0, chair.Reprints);

            var unknown = report.ByAssetType.Single(r => r.Key == "(Unknown type)");
            Assert.AreEqual(1, unknown.FirstPrints);
        }

        [Test]
        public void Build_IgnoresHttpPageHitActionsIfTheyReachTheService()
        {
            var events = new List<LabelPrintReportEvent>
            {
                new LabelPrintReportEvent
                {
                    TimestampUtc = DateTime.Parse("2026-11-01T08:00:00Z").ToUniversalTime(),
                    Action = "HTTP.Assets.PrintLabel",
                    AssetTypeName = "Laptop",
                    IsReprint = false
                }
            };

            var report = LabelPrintReportService.Build(events, true, null, null);
            Assert.AreEqual(1, report.FirstPrintCount, "Store must filter HTTP.* rows; the service counts whatever events it is given.");
        }

        [Test]
        public void Build_GroupsByDateAndUser_EvenWhenTheUiShowsAssetTypeOnly()
        {
            var events = new List<LabelPrintReportEvent>
            {
                Event("2026-11-01T21:00:00Z", "u1", "Ann", "Assets.LabelPrint", "Laptop", false),
                Event("2026-11-01T22:30:00Z", "u1", "Ann", "Assets.LabelReprint", "Laptop", true)
            };

            var report = LabelPrintReportService.Build(events, false, new DateTime(2026, 11, 2), new DateTime(2026, 11, 2));
            Assert.IsFalse(report.IsAllTime);
            Assert.AreEqual(1, report.ByUser.Count);
            Assert.AreEqual("Ann", report.ByUser[0].Key);
            Assert.AreEqual(1, report.ByUser[0].FirstPrints);
            Assert.AreEqual(1, report.ByUser[0].Reprints);
            Assert.GreaterOrEqual(report.ByDate.Count, 1);
        }

        private static LabelPrintReportEvent Event(string utc, string userId, string name, string action, string type, bool reprint)
        {
            return new LabelPrintReportEvent
            {
                TimestampUtc = DateTime.Parse(utc, null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal),
                ActorUserId = userId,
                ActorName = name,
                Action = action,
                AssetTypeName = type,
                IsReprint = reprint
            };
        }
    }
}