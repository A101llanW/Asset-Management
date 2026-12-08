using System.Globalization;
using System.Web;
using System.Web.Mvc;

namespace AssetManagement.Web.Helpers
{
    public enum AssetPhotoThumbSize
    {
        Normal = 0,
        Small = 1,
        Large = 2
    }

    /// <summary>
    /// 2026-12-08 asset photo column (Allan): the Photo column of asset lists. The server always writes a neat
    /// placeholder; Scripts/app/asset-photo.js asks which assets have a photo (one request per page), loads the
    /// thumbnails lazily, and opens the full photo on hover, tap, click or Enter. No photo = placeholder, never a broken image.
    /// </summary>
    public static class AssetPhotoHtmlHelpers
    {
        public const string PlaceholderSvg =
            "<svg class=\"am-asset-thumb__icon\" viewBox=\"0 0 24 24\" width=\"18\" height=\"18\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"1.6\" stroke-linecap=\"round\" stroke-linejoin=\"round\" aria-hidden=\"true\" focusable=\"false\">"
            + "<rect x=\"3\" y=\"5\" width=\"18\" height=\"14\" rx=\"2\"></rect><circle cx=\"9\" cy=\"10\" r=\"1.6\"></circle><path d=\"M21 16l-5-5-8 8\"></path></svg>";

        public static MvcHtmlString AssetPhotoHeader(this HtmlHelper html)
        {
            return MvcHtmlString.Create(BuildHeaderMarkup());
        }

        public static MvcHtmlString AssetPhotoThumb(this HtmlHelper html, int? assetId, string assetName)
        {
            return MvcHtmlString.Create(BuildThumbMarkup(assetId, assetName, AssetPhotoThumbSize.Normal));
        }

        public static MvcHtmlString AssetPhotoThumb(this HtmlHelper html, int? assetId, string assetName, AssetPhotoThumbSize size)
        {
            return MvcHtmlString.Create(BuildThumbMarkup(assetId, assetName, size));
        }

        /// <summary>A Photo cell: &lt;td class="am-photo-col"&gt; with the thumbnail.</summary>
        public static MvcHtmlString AssetPhotoCell(this HtmlHelper html, int? assetId, string assetName)
        {
            return MvcHtmlString.Create("<td class=\"am-photo-col\">" + BuildThumbMarkup(assetId, assetName, AssetPhotoThumbSize.Normal) + "</td>");
        }

        public static string BuildHeaderMarkup()
        {
            return "<th class=\"am-photo-col\" scope=\"col\">Photo</th>";
        }

        public static string BuildThumbMarkup(int? assetId, string assetName, AssetPhotoThumbSize size)
        {
            var sizeClass = size == AssetPhotoThumbSize.Large
                ? " am-asset-thumb--lg"
                : size == AssetPhotoThumbSize.Small ? " am-asset-thumb--sm" : string.Empty;

            if (!assetId.HasValue || assetId.Value <= 0)
            {
                // No asset on this row (for example a requisition for a category): keep the cell, show nothing.
                return "<span class=\"am-asset-thumb is-none" + sizeClass + "\" aria-hidden=\"true\"></span>";
            }

            var name = string.IsNullOrWhiteSpace(assetName) ? string.Empty : assetName.Trim();
            return "<span class=\"am-asset-thumb is-empty" + sizeClass + "\""
                + " data-am-asset-photo=\"" + assetId.Value.ToString(CultureInfo.InvariantCulture) + "\""
                + " data-am-asset-name=\"" + HttpUtility.HtmlAttributeEncode(name) + "\""
                + " title=\"No photo yet\">"
                + PlaceholderSvg
                + "</span>";
        }

        /// <summary>A preview next to an asset drop-down: shows the photo of the selected asset (selector = "#ElementId").</summary>
        public static MvcHtmlString AssetPhotoSelectPreview(this HtmlHelper html, string selectSelector)
        {
            return MvcHtmlString.Create(
                "<span class=\"am-asset-thumb am-asset-thumb--lg is-empty am-asset-photo-preview\" hidden=\"hidden\""
                + " data-am-asset-photo-for=\"" + HttpUtility.HtmlAttributeEncode(selectSelector ?? string.Empty) + "\""
                + " title=\"No photo yet\">" + PlaceholderSvg + "</span>");
        }
    }
}
