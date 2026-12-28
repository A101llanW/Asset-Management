using System;
using AssetManagement.Domain.Entities;

namespace AssetManagement.Application.Services.Assistant.Security
{
    public interface IAssistantPendingActionStore
    {
        AssistantPendingAction Get(Guid id, int organizationId);

        bool TryClaim(Guid id, int organizationId, string userId);

        void MarkRejected(Guid id, int organizationId);

        void MarkExpired(Guid id, int organizationId);
    }
}