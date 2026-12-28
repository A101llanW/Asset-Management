using System;
using System.IO;
using System.Web;
using System.Web.Mvc;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.Services;
using AssetManagement.Web.Filters;

namespace AssetManagement.Web.Controllers
{
    /// <summary>Help and Feedback chat for signed-in tenant users. Threads are private to the author.</summary>
    public class FeedbackController : BaseController
    {
        public const string ScreenshotRootVirtualPath = "~/App_Data/Feedback";

        [HttpGet]
        public JsonResult List()
        {
            if (IsImpersonating())
            {
                return ImpersonationJson(JsonRequestBehavior.AllowGet);
            }

            var organizationId = ResolveCurrentOrganizationId();
            var userId = CurrentUserContext == null ? null : CurrentUserContext.UserId;
            if (!organizationId.HasValue || string.IsNullOrWhiteSpace(userId))
            {
                return Json(new { threads = new object[0], unread = 0 }, JsonRequestBehavior.AllowGet);
            }

            var service = BuildService();
            return Json(new
            {
                threads = service.ListForUser(organizationId.Value, userId),
                unread = service.CountUnread(organizationId.Value, userId)
            }, JsonRequestBehavior.AllowGet);
        }

        [HttpGet]
        public ActionResult Thread(int id)
        {
            if (IsImpersonating())
            {
                return ImpersonationJson(JsonRequestBehavior.AllowGet);
            }

            var organizationId = ResolveCurrentOrganizationId();
            var userId = CurrentUserContext == null ? null : CurrentUserContext.UserId;
            if (!organizationId.HasValue || string.IsNullOrWhiteSpace(userId))
            {
                return HttpNotFound();
            }

            var service = BuildService();
            var thread = service.RequireOwnThread(organizationId.Value, userId, id);
            if (thread == null)
            {
                return HttpNotFound();
            }

            service.MarkUserRead(id, organizationId.Value, userId);
            return Json(new { thread = thread, messages = service.GetMessages(id) }, JsonRequestBehavior.AllowGet);
        }

        [HttpGet]
        public ActionResult Screenshot(int id)
        {
            if (IsImpersonating())
            {
                Response.StatusCode = 403;
                Response.TrySkipIisCustomErrors = true;
                return new HttpStatusCodeResult(403, "Feedback is not available during impersonation.");
            }

            var organizationId = ResolveCurrentOrganizationId();
            var userId = CurrentUserContext == null ? null : CurrentUserContext.UserId;
            if (!organizationId.HasValue || string.IsNullOrWhiteSpace(userId))
            {
                return HttpNotFound();
            }

            var service = BuildService();
            var message = service.GetMessage(id);
            if (message == null || string.IsNullOrWhiteSpace(message.ScreenshotStoredName))
            {
                return HttpNotFound();
            }

            var thread = service.RequireOwnThread(organizationId.Value, userId, message.FeedbackId);
            if (thread == null)
            {
                return HttpNotFound();
            }

            var path = ScreenshotPath(organizationId.Value, message.ScreenshotStoredName);
            if (path == null || !System.IO.File.Exists(path))
            {
                return HttpNotFound();
            }

            // 2026-12-28 (NANOSEC L2): the browser must not guess a different content type for the screenshot.
            Response.AddHeader("X-Content-Type-Options", "nosniff");
            return File(path, message.ScreenshotContentType ?? "application/octet-stream");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult Create(string feedbackType, string body, string pageUrl, HttpPostedFileBase screenshot)
        {
            try
            {
                if (IsImpersonating())
                {
                    return ImpersonationJson(JsonRequestBehavior.DenyGet);
                }

                var organizationId = ResolveCurrentOrganizationId();
                var userId = CurrentUserContext == null ? null : CurrentUserContext.UserId;
                if (!organizationId.HasValue || string.IsNullOrWhiteSpace(userId))
                {
                    return Json(new { ok = false, error = "Sign in to send feedback." });
                }

                string storedName;
                string originalName;
                string contentType;
                int? sizeBytes;
                var screenshotError = SaveScreenshot(organizationId.Value, screenshot, out storedName, out originalName, out contentType, out sizeBytes);
                if (screenshotError != null)
                {
                    return Json(new { ok = false, error = screenshotError });
                }

                var profile = GetCurrentUserProfile();
                var service = BuildService();
                var id = service.Create(new FeedbackCreateRequest
                {
                    OrganizationId = organizationId.Value,
                    CreatedById = userId,
                    CreatedByName = profile == null ? CurrentUserContext.UserName : ((profile.FirstName + " " + profile.LastName).Trim()),
                    CreatedByEmail = profile == null ? null : profile.Email,
                    FeedbackType = feedbackType,
                    Body = body,
                    PageUrl = pageUrl ?? (Request.Url == null ? null : Request.Url.ToString()),
                    UserAgent = Request.UserAgent,
                    ScreenshotOriginalName = originalName,
                    ScreenshotStoredName = storedName,
                    ScreenshotContentType = contentType,
                    ScreenshotSizeBytes = sizeBytes
                });
                return Json(new { ok = true, id = id });
            }
            catch (BusinessException ex)
            {
                return Json(new { ok = false, error = ex.Message });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult Reply(int id, string body, string pageUrl, HttpPostedFileBase screenshot)
        {
            try
            {
                if (IsImpersonating())
                {
                    return ImpersonationJson(JsonRequestBehavior.DenyGet);
                }

                var organizationId = ResolveCurrentOrganizationId();
                var userId = CurrentUserContext == null ? null : CurrentUserContext.UserId;
                if (!organizationId.HasValue || string.IsNullOrWhiteSpace(userId))
                {
                    return Json(new { ok = false, error = "Sign in to reply." });
                }

                var service = BuildService();
                if (service.RequireOwnThread(organizationId.Value, userId, id) == null)
                {
                    Response.StatusCode = 404;
                    return Json(new { ok = false, error = "Feedback not found." });
                }

                string storedName;
                string originalName;
                string contentType;
                int? sizeBytes;
                var screenshotError = SaveScreenshot(organizationId.Value, screenshot, out storedName, out originalName, out contentType, out sizeBytes);
                if (screenshotError != null)
                {
                    return Json(new { ok = false, error = screenshotError });
                }

                var profile = GetCurrentUserProfile();
                service.ReplyAsUser(
                    organizationId.Value,
                    userId,
                    profile == null ? CurrentUserContext.UserName : ((profile.FirstName + " " + profile.LastName).Trim()),
                    id,
                    body,
                    pageUrl ?? (Request.Url == null ? null : Request.Url.ToString()),
                    Request.UserAgent,
                    originalName,
                    storedName,
                    contentType,
                    sizeBytes);
                return Json(new { ok = true });
            }
            catch (BusinessException ex)
            {
                return Json(new { ok = false, error = ex.Message });
            }
        }

        private string SaveScreenshot(int organizationId, HttpPostedFileBase screenshot, out string storedName, out string originalName, out string contentType, out int? sizeBytes)
        {
            storedName = null;
            originalName = null;
            contentType = null;
            sizeBytes = null;
            if (screenshot == null || screenshot.ContentLength <= 0 || string.IsNullOrWhiteSpace(screenshot.FileName))
            {
                return null;
            }

            var header = new byte[Math.Min(16, screenshot.ContentLength)];
            screenshot.InputStream.Read(header, 0, header.Length);
            screenshot.InputStream.Position = 0;
            var error = FeedbackRules.ValidateScreenshot(screenshot.FileName, screenshot.ContentType, screenshot.ContentLength, header);
            if (error != null)
            {
                return error;
            }

            contentType = FeedbackRules.DetectImageContentType(header);
            originalName = Path.GetFileName(screenshot.FileName);
            storedName = FeedbackRules.StoredFileName(contentType);
            sizeBytes = screenshot.ContentLength;
            var folder = Server.MapPath(ScreenshotRootVirtualPath + "/" + organizationId);
            Directory.CreateDirectory(folder);
            screenshot.SaveAs(Path.Combine(folder, storedName));
            return null;
        }

        private string ScreenshotPath(int organizationId, string storedName)
        {
            if (string.IsNullOrWhiteSpace(storedName) || storedName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                return null;
            }

            return Path.Combine(Server.MapPath(ScreenshotRootVirtualPath + "/" + organizationId), storedName);
        }

        private bool IsImpersonating()
        {
            var scope = DependencyResolver.Current.GetService<IOrganizationScopeService>();
            return scope != null && scope.IsImpersonating();
        }

        private JsonResult ImpersonationJson(JsonRequestBehavior behavior)
        {
            Response.StatusCode = 403;
            Response.TrySkipIisCustomErrors = true;
            return Json(new { ok = false, error = "Feedback is not available during impersonation.", threads = new object[0], unread = 0 }, behavior);
        }

        private FeedbackService BuildService()
        {
            return new FeedbackService(
                DependencyResolver.Current.GetService<IFeedbackStore>(),
                DependencyResolver.Current.GetService<IEmailService>(),
                DependencyResolver.Current.GetService<IPlatformSettingsService>());
        }
    }
}
