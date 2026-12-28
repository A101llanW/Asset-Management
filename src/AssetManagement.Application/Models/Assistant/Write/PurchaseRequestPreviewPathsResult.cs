using System.Collections.Generic;

namespace AssetManagement.Application.Models.Assistant.Write
{
    public sealed class PurchaseRequestPreviewPathsResult
    {
        public string Error { get; set; }

        public bool IsMixed { get; set; }

        public bool WillBlock { get; set; }

        public IList<PurchaseRequestPreviewPathsLineResult> Lines { get; set; }

        public IList<PurchaseRequestPreviewPathsGroupResult> Groups { get; set; }
    }

    public sealed class PurchaseRequestPreviewPathsLineResult
    {
        public int LineNumber { get; set; }

        public int GroupNumber { get; set; }

        public string SourceLabel { get; set; }
    }

    public sealed class PurchaseRequestPreviewPathsGroupResult
    {
        public int GroupNumber { get; set; }

        public string SourceLabel { get; set; }

        public IList<int> LineNumbers { get; set; }
    }
}