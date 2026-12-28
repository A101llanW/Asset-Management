using System;
using System.Collections.Generic;
using AssetManagement.Domain.Entities;

namespace AssetManagement.Application.Services.Assistant.Security
{
    /// <summary>In-memory claim store for unit tests; production uses SQL claim in a later slice.</summary>
    public sealed class InMemoryAssistantPendingActionStore : IAssistantPendingActionStore
    {
        private readonly object _sync = new object();
        private readonly Dictionary<Guid, AssistantPendingAction> _rows = new Dictionary<Guid, AssistantPendingAction>();

        public void Seed(AssistantPendingAction row)
        {
            if (row != null)
            {
                lock (_sync)
                {
                    _rows[row.Id] = row;
                }
            }
        }

        public AssistantPendingAction Get(Guid id, int organizationId)
        {
            lock (_sync)
            {
                AssistantPendingAction row;
                if (!_rows.TryGetValue(id, out row))
                {
                    return null;
                }

                if (!row.OrganizationId.HasValue || row.OrganizationId.Value != organizationId)
                {
                    return null;
                }

                return row;
            }
        }

        public bool TryClaim(Guid id, int organizationId, string userId)
        {
            lock (_sync)
            {
                AssistantPendingAction row;
                if (!_rows.TryGetValue(id, out row))
                {
                    return false;
                }

                if (!row.OrganizationId.HasValue
                    || row.OrganizationId.Value != organizationId
                    || !string.Equals(row.UserId, userId, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(row.Status, "Pending", StringComparison.OrdinalIgnoreCase)
                    || row.ExpiresAtUtc <= DateTime.UtcNow)
                {
                    return false;
                }

                row.Status = "Executing";
                row.ClaimedAtUtc = DateTime.UtcNow;
                return true;
            }
        }

        public void MarkRejected(Guid id, int organizationId)
        {
            lock (_sync)
            {
                AssistantPendingAction row;
                if (_rows.TryGetValue(id, out row)
                    && row.OrganizationId.HasValue
                    && row.OrganizationId.Value == organizationId)
                {
                    row.Status = "Rejected";
                }
            }
        }

        public void MarkExpired(Guid id, int organizationId)
        {
            lock (_sync)
            {
                AssistantPendingAction row;
                if (_rows.TryGetValue(id, out row)
                    && row.OrganizationId.HasValue
                    && row.OrganizationId.Value == organizationId)
                {
                    row.Status = "Expired";
                }
            }
        }
    }
}