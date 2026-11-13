using System;

namespace AssetManagement.Application.Helpers
{
    /// <summary>
    /// 2026-11-13 (Allan, Create similar, design 5.5 / Q15): Asset stores only WarrantyStartDate and WarrantyEndDate (no term
    /// column), so the warranty LENGTH is worked out from the dates, and new dates are worked out from a length.
    /// End date rule: end = start + length - 1 day (12 months from 1 Jan 2026 ends 31 Dec 2026; 90 days from 1 Jan ends 31 Mar).
    /// When adding months lands past the end of a shorter month (31 Jan + 1 month), the warranty ends on that month's last day.
    /// </summary>
    public static class WarrantyTermRules
    {
        public const string Months = "months";
        public const string Days = "days";
        public const int MaxMonths = 120;
        public const int MaxDays = 3650;

        public sealed class Term
        {
            public int Length { get; set; }

            /// <summary>"months" or "days".</summary>
            public string Unit { get; set; }

            /// <summary>True when no start date was stored and the purchase date was used instead.</summary>
            public bool Estimated { get; set; }
        }

        public static string NormalizeUnit(string unit)
        {
            return string.Equals((unit ?? string.Empty).Trim(), Days, StringComparison.OrdinalIgnoreCase) ? Days : Months;
        }

        /// <summary>The warranty end date for a start date and length (null when there is no warranty: blank or 0 length).</summary>
        public static DateTime? EndDate(DateTime start, int? length, string unit)
        {
            if (!length.HasValue || length.Value <= 0)
            {
                return null;
            }

            var day = start.Date;
            if (NormalizeUnit(unit) == Days)
            {
                return day.AddDays(length.Value - 1);
            }

            var shifted = day.AddMonths(length.Value);
            if (shifted.Day < day.Day)
            {
                // Clamped (e.g. 31 Jan + 1 month = 28 Feb): the warranty runs to the end of that shorter month.
                return shifted;
            }

            return shifted.AddDays(-1);
        }

        /// <summary>
        /// Length of an existing warranty: whole months when the end is N months minus one day after the start (or exactly N
        /// months, for older data), otherwise days (end - start + 1). Only an end date: estimated from the purchase date.
        /// Only a start date, or neither, or an end before the start: no warranty (null).
        /// </summary>
        public static Term Derive(DateTime? start, DateTime? end, DateTime? purchaseDate)
        {
            if (!end.HasValue)
            {
                return null;
            }

            var estimated = false;
            DateTime from;
            if (start.HasValue && start.Value.Year > 1900)
            {
                from = start.Value.Date;
            }
            else if (purchaseDate.HasValue && purchaseDate.Value.Year > 1900)
            {
                from = purchaseDate.Value.Date;
                estimated = true;
            }
            else
            {
                return null;
            }

            var to = end.Value.Date;
            if (to < from)
            {
                return null;
            }

            for (var months = 1; months <= MaxMonths * 10; months++)
            {
                var ruled = EndDate(from, months, Months);
                var exact = from.AddMonths(months);
                if (ruled == to || exact == to)
                {
                    return new Term { Length = months, Unit = Months, Estimated = estimated };
                }

                if (exact > to.AddDays(1))
                {
                    break;
                }
            }

            return new Term { Length = (int)(to - from).TotalDays + 1, Unit = Days, Estimated = estimated };
        }

        /// <summary>Null when valid (blank / 0 = no warranty), otherwise a plain message.</summary>
        public static string Validate(int? length, string unit)
        {
            if (!length.HasValue || length.Value == 0)
            {
                return null;
            }

            if (NormalizeUnit(unit) == Days)
            {
                return length.Value < 0 || length.Value > MaxDays ? "Warranty length must be 0 to " + MaxDays + " days." : null;
            }

            return length.Value < 0 || length.Value > MaxMonths ? "Warranty length must be 0 to " + MaxMonths + " months." : null;
        }

        public static string Describe(Term term)
        {
            if (term == null)
            {
                return string.Empty;
            }

            var unit = term.Unit == Days ? (term.Length == 1 ? "day" : "days") : (term.Length == 1 ? "month" : "months");
            return term.Length + " " + unit + (term.Estimated ? " (estimated from the purchase date; no start date stored)" : string.Empty);
        }
    }
}
