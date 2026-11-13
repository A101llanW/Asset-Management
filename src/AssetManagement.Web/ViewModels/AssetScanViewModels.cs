using System.Collections.Generic;
using System.Web.Mvc;
using AssetManagement.Application.ViewModels;

namespace AssetManagement.Web.ViewModels
{
    public class AssetScanLookupPageVm
    {
        public AssetScanLookupVm Lookup { get; set; }

        /// <summary>rel1027: viewer-filtered scan card (null when nothing was found).</summary>
        public AssetScanCardVm Card { get; set; }

        /// <summary>rel1027: AssetScan/Photo?code=TAG when the asset has a photo.</summary>
        public string PhotoUrl { get; set; }

        public bool IsPublicScan { get; set; }

        /// <summary>rel1027: signed in, but the asset is outside the user's department scope; only the public card is shown.</summary>
        public bool OutsideYourDepartments { get; set; }

        public bool CanViewAssetDetails { get; set; }

        public bool CanOpenQuickActions { get; set; }

        public bool CanBatchPrintLabels { get; set; }

        public string StatusBadgeClass { get; set; }

        public string DetailsUrl { get; set; }

        /// <summary>2026-11-13 Create similar: signed in with Assets.View in scope plus Assets.Create (retired assets too).</summary>
        public bool CanCreateSimilar { get; set; }

        public string CreateSimilarUrl { get; set; }

        public string QuickActionsUrl { get; set; }

        public string BrandModelDisplay { get; set; }

        public string LookupJsonUrl { get; set; }

        /// <summary>QA 2026-10-27: search box placeholder that matches what this viewer can search.</summary>
        public string SearchPlaceholder { get; set; }

        /// <summary>QA 2026-10-27: hint under "not found" that matches what this viewer can search.</summary>
        public string NoResultHint { get; set; }

        /// <summary>Link to the separate bulk label print page; null when the user cannot print labels.</summary>
        public string BulkPrintUrl { get; set; }

        public string PrintCandidatesUrl { get; set; }

        /// <summary>rel1014a: PO filter options on Bulk Label Print (tenant purchases).</summary>
        public System.Collections.Generic.IEnumerable<System.Web.Mvc.SelectListItem> PurchaseOptions { get; set; }

        /// <summary>rel1014a: purchase preselected from ?purchaseId= (Send to Bulk Label Print); the page auto-loads it.</summary>
        public int? InitialPurchaseId { get; set; }

        public string InitialPurchaseLabel { get; set; }

        public string LabelPrintConfigUrl { get; set; }

        public string LabelZplUrlTemplate { get; set; }

        /// <summary>Saved label templates offered on Bulk Label Print ("" = active layout).</summary>
        public IList<SelectListItem> LabelTemplateOptions { get; set; }

        /// <summary>Category / type / sub-type options for the Bulk Label Print cascading filters.</summary>
        public AssetManagement.Web.Helpers.ClassificationCatalog ClassificationCatalog { get; set; }

        /// <summary>2026-11-12: AssetLabels/ClassificationSuggest (type-ahead Category / Type / Sub-type, company-scoped).</summary>
        public string ClassificationSuggestUrl { get; set; }

        /// <summary>2026-11-12: code type used for every Bulk Label Print label now that the picker is gone (Qr).</summary>
        public string DefaultCodeType { get; set; }

        /// <summary>2026-11-12: label printer settings for Check printer (read-only; the check never sends anything to the printer).</summary>
        public bool PrinterEnabled { get; set; }

        public string PrinterMode { get; set; }

        public string PrinterDeviceName { get; set; }

        /// <summary>rel1022a: print log endpoints (null on pages without bulk printing).</summary>
        public LabelPrintLogUrlsVm PrintLog { get; set; }

        /// <summary>rel1022a: batch sent from the Asset register (?batchId=), preloaded into the print queue.</summary>
        public LabelPrintBatchVm InitialPrintBatch { get; set; }

        /// <summary>?batchId= was given but the batch is not this tenant's, is cleared, or has no printable assets.</summary>
        public bool InitialPrintBatchMissing { get; set; }

        public string InitialCode { get; set; }

        public GlobalSearchResultVm SearchResults { get; set; }

        /// <summary>2026-11-12: linked Department + Room type-ahead boxes (this user's company and scope only).</summary>
        public AssetManagement.Application.Helpers.DepartmentRoomOptionsVm DepartmentRoomOptions { get; set; }

        public IEnumerable<SelectListItem> StatusOptions { get; set; }
    }

    /// <summary>rel1022a: URLs the label pages use to log prints and manage print batches.</summary>
    public class LabelPrintLogUrlsVm
    {
        public string RecordPrintUrl { get; set; }
        public string CreateBatchUrl { get; set; }
        public string CompleteBatchUrl { get; set; }
        public string BatchesUrl { get; set; }
        public string BatchItemsUrl { get; set; }
        public string BatchAssetsUrl { get; set; }
        public string ClearBatchUrl { get; set; }
    }
}
