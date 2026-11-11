using System;
using System.Web.Mvc;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Services;
using AssetManagement.Application.ViewModels;
using AssetManagement.Web.Filters;
using AssetManagement.Web.Helpers;

namespace AssetManagement.Web.Controllers
{
    [PermissionAuthorize(LabelPrintReportPermissions.View)]
    public class LabelPrintsController : BaseController
    {
        private readonly ILabelPrintReportService _reportService;

        public LabelPrintsController()
            : this(DependencyResolver.Current.GetService<ILabelPrintReportService>())
        {
        }

        public LabelPrintsController(ILabelPrintReportService reportService)
        {
            _reportService = reportService;
        }

        [HttpGet]
        public ActionResult Index(DateTime? from, DateTime? to, bool? allTime)
        {
            LabelPrintReportVm model;
            if (allTime == true || (!from.HasValue && !to.HasValue))
            {
                model = _reportService.GetReport(null, null);
            }
            else
            {
                model = _reportService.GetReport(from, to);
            }

            return View(model);
        }
    }
}