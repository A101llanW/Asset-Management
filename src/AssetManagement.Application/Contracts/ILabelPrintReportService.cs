using System;
using AssetManagement.Application.ViewModels;

namespace AssetManagement.Application.Contracts
{
    public interface ILabelPrintReportService
    {
        LabelPrintReportVm GetReport(DateTime? fromLocalDate, DateTime? toLocalDate);
    }
}