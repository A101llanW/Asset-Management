using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.ViewModels;

namespace AssetManagement.Application.Services
{
    public static class LabelPrintReportPermissions
    {
        public const string View = "Reports.LabelPrints";
    }

    public class LabelPrintReportService : ILabelPrintReportService
    {
        private readonly ILabelPrintReportStore _store;
        private readonly IOrganizationScopeService _organizationScope;

        public LabelPrintReportService(ILabelPrintReportStore store, IOrganizationScopeService organizationScope)
        {
            if (store == null)
            {
                throw new ArgumentNullException("store");
            }

            if (organizationScope == null)
            {
                throw new ArgumentNullException("organizationScope");
            }

            _store = store;
            _organizationScope = organizationScope;
        }

        public LabelPrintReportVm GetReport(DateTime? fromLocalDate, DateTime? toLocalDate)
        {
            var organizationId = _organizationScope.GetCurrentOrganizationId();
            if (!organizationId.HasValue)
            {
                throw new InvalidOperationException("Open the printed-label report inside a company.");
            }

            DateTime? fromUtc = null;
            DateTime? toUtcExclusive = null;
            var isAllTime = !fromLocalDate.HasValue && !toLocalDate.HasValue;
            if (!isAllTime)
            {
                fromUtc = KenyaTimeHelper.StartOfLocalDayToUtc(fromLocalDate);
                toUtcExclusive = KenyaTimeHelper.ExclusiveEndOfLocalDayToUtc(toLocalDate);
            }

            var events = _store.GetEvents(organizationId.Value, fromUtc, toUtcExclusive) ?? new List<LabelPrintReportEvent>();
            return Build(events, isAllTime, fromLocalDate, toLocalDate);
        }

        public static LabelPrintReportVm Build(
            IList<LabelPrintReportEvent> events,
            bool isAllTime,
            DateTime? fromLocalDate,
            DateTime? toLocalDate)
        {
            var report = new LabelPrintReportVm
            {
                IsAllTime = isAllTime,
                FromLocalDate = fromLocalDate,
                ToLocalDate = toLocalDate
            };

            var byDate = new Dictionary<string, LabelPrintCountRowVm>(StringComparer.Ordinal);
            var byUser = new Dictionary<string, LabelPrintCountRowVm>(StringComparer.OrdinalIgnoreCase);
            var byType = new Dictionary<string, LabelPrintCountRowVm>(StringComparer.OrdinalIgnoreCase);

            foreach (var ev in events ?? new List<LabelPrintReportEvent>())
            {
                if (ev == null)
                {
                    continue;
                }

                if (ev.IsReprint)
                {
                    report.ReprintCount++;
                }
                else
                {
                    report.FirstPrintCount++;
                }

                Add(byDate, KenyaTimeHelper.FromUtc(ev.TimestampUtc).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), ev.IsReprint);
                var userKey = string.IsNullOrWhiteSpace(ev.ActorName)
                    ? (string.IsNullOrWhiteSpace(ev.ActorUserId) ? "(Unknown user)" : ev.ActorUserId)
                    : ev.ActorName.Trim();
                Add(byUser, userKey, ev.IsReprint);
                var typeKey = string.IsNullOrWhiteSpace(ev.AssetTypeName) ? "(Unknown type)" : ev.AssetTypeName.Trim();
                Add(byType, typeKey, ev.IsReprint);
            }

            report.ByDate = byDate.Values.OrderByDescending(r => r.Key, StringComparer.Ordinal).ToList();
            report.ByUser = byUser.Values.OrderByDescending(r => r.Total).ThenBy(r => r.Key, StringComparer.OrdinalIgnoreCase).ToList();
            report.ByAssetType = byType.Values.OrderByDescending(r => r.Total).ThenBy(r => r.Key, StringComparer.OrdinalIgnoreCase).ToList();
            return report;
        }

        private static void Add(IDictionary<string, LabelPrintCountRowVm> map, string key, bool isReprint)
        {
            LabelPrintCountRowVm row;
            if (!map.TryGetValue(key, out row))
            {
                row = new LabelPrintCountRowVm { Key = key };
                map[key] = row;
            }

            if (isReprint)
            {
                row.Reprints++;
            }
            else
            {
                row.FirstPrints++;
            }
        }
    }
}