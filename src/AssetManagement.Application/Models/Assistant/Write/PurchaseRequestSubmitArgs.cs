using System;
using System.Collections.Generic;

namespace AssetManagement.Application.Models.Assistant.Write
{
    public sealed class PurchaseRequestSubmitArgs
    {
        public int DepartmentId { get; set; }

        public string Justification { get; set; }

        public string RequisitionTargetKind { get; set; }

        public string TargetUserId { get; set; }

        public string TargetPlacement { get; set; }

        public DateTime? RequiredDate { get; set; }

        public string Notes { get; set; }

        public int? HeaderAssetCategoryId { get; set; }

        public int? HeaderAssetTypeId { get; set; }

        public int? HeaderAssetSubTypeId { get; set; }

        public IList<PurchaseRequestLineArgs> Lines { get; set; }
    }
}