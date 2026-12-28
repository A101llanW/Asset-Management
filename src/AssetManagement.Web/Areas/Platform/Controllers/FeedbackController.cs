using System.IO;
using System.Web.Mvc;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.Services;
using AssetManagement.Web.Filters;
using AssetManagement.Web.Helpers;
using AssetManagement.Web.Security;

namespace AssetManagement.Web.Areas.Platform.Controllers
{
    [PermissionAuthorize("Platform.Organizations.View")]
    public class FeedbackController : Controller
    {
        [HttpGet]
        public ActionResult Index(string status = null, string feedbackType = null, int? organizationId = null)
        {
            EnsurePlatformAccess();
            var service = BuildService();
            ViewBag.Status = status;
            ViewBag.FeedbackType = feedbackType;
            ViewBag.OrganizationId = organizationId;
            ViewBag.AlertEmail = DependencyResolver.Current.GetService<IPlatformSettingsService>().GetSetting(FeedbackRules.AlertEmailSettingKey, string.Empty);
            return View(service.ListForAdmin(status, feedbackType, organizationId));
        }

        [HttpGet]
        public ActionResult Details(int id)
        {
            EnsurePlatformAccess();
            var service = BuildService();
            var thread = service.OpenForAdmin(id, User.GetUserId());
            if (thread == null)
            {
                return HttpNotFound();
            }

            ViewBag.Messages = service.GetMessages(id);
            return View(thread);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Reply(int id, string body)
        {
            EnsurePlatformAccess();
            try
            {
                BuildService().ReplyAsAdmin(User.GetUserId(), User.Identity.Name, id, body);
                TempData["Message"] = "Reply sent.";
            }
            catch (BusinessException ex)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction("Details", new { id = id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SetStatus(int id, string status)
        {
            EnsurePlatformAccess();
            try
            {
                BuildService().SetStatus(id, status, User.GetUserId());
                TempData["Message"] = "Status updated.";
            }
            catch (BusinessException ex)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction("Details", new { id = id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult AlertEmail(string alertEmail)
        {
            EnsurePlatformAccess();
            var settings = DependencyResolver.Current.GetService<IPlatformSettingsService>();
            settings.SetSetting(FeedbackRules.AlertEmailSettingKey, (alertEmail ?? string.Empty).Trim(), "Email address that receives Help and Feedback alerts.");
            TempData["Message"] = "Alert email saved.";
            return RedirectToAction("Index");
        }

        [HttpGet]
        public ActionResult Screenshot(int id)
        {
            EnsurePlatformAccess();
            var service = BuildService();
            var message = service.GetMessage(id);
            if (message == null || string.IsNullOrWhiteSpace(message.ScreenshotStoredName))
            {
                return HttpNotFound();
            }

            var path = Path.Combine(Server.MapPath("~/App_Data/Feedback/" + message.OrganizationId), message.ScreenshotStoredName);
            if (!System.IO.File.Exists(path))
            {
                return HttpNotFound();
            }

            // 2026-12-28 (NANOSEC L2): the browser must not guess a different content type for the screenshot.
            Response.AddHeader("X-Content-Type-Options", "nosniff");
            return File(path, message.ScreenshotContentType ?? "application/octet-stream");
        }

        private void EnsurePlatformAccess()
        {
            var scope = DependencyResolver.Current.GetService<IOrganizationScopeService>();
            if (scope != null && scope.IsImpersonating())
            {
                throw new System.UnauthorizedAccessException("Platform feedback is not available during impersonation.");
            }

            if (scope == null || !scope.IsActualPlatformAdmin())
            {
                throw new System.UnauthorizedAccessException("Platform access required.");
            }
        }

        private static FeedbackService BuildService()
        {
            return new FeedbackService(
                DependencyResolver.Current.GetService<IFeedbackStore>(),
                DependencyResolver.Current.GetService<IEmailService>(),
                DependencyResolver.Current.GetService<IPlatformSettingsService>());
        }
    }
}
