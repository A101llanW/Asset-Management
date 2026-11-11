using System;
using System.Collections.Generic;
using AssetManagement.Application.ViewModels;

namespace AssetManagement.Application.Contracts
{
    public interface ILabelPrintReportStore
    {
        IList<LabelPrintReportEvent> GetEvents(int organizationId, DateTime? fromUtc, DateTime? toUtcExclusive);
    }
}