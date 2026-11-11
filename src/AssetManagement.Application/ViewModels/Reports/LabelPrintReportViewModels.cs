using System;
using System.Collections.Generic;

namespace AssetManagement.Application.ViewModels
{
    public class LabelPrintReportEvent
    {
        public DateTime TimestampUtc { get; set; }

        public string ActorUserId { get; set; }

        public string ActorName { get; set; }

        public string Action { get; set; }

        public string AssetTypeName { get; set; }

        public bool IsReprint { get; set; }
    }

    public class LabelPrintCountRowVm
    {
        public string Key { get; set; }

        public int FirstPrints { get; set; }

        public int Reprints { get; set; }

        public int Total
        {
            get { return FirstPrints + Reprints; }
        }
    }

    public class LabelPrintReportVm
    {
        public bool IsAllTime { get; set; }

        public DateTime? FromLocalDate { get; set; }

        public DateTime? ToLocalDate { get; set; }

        public int FirstPrintCount { get; set; }

        public int ReprintCount { get; set; }

        public int TotalCount
        {
            get { return FirstPrintCount + ReprintCount; }
        }

        public IList<LabelPrintCountRowVm> ByDate { get; set; }

        public IList<LabelPrintCountRowVm> ByUser { get; set; }

        public IList<LabelPrintCountRowVm> ByAssetType { get; set; }

        public LabelPrintReportVm()
        {
            ByDate = new List<LabelPrintCountRowVm>();
            ByUser = new List<LabelPrintCountRowVm>();
            ByAssetType = new List<LabelPrintCountRowVm>();
        }
    }
}