using System;
using AssetManagement.Application.Contracts.Security;

namespace AssetManagement.Application.Services.Assistant.Security
{
    public sealed class AssistantRateLimiter
    {
        private readonly IDistributedRateLimiter _inner;

        public AssistantRateLimiter(IDistributedRateLimiter inner)
        {
            _inner = inner;
        }

        public bool TryAcquireTurn(int organizationId, string userId, int maxTurnsPerHour, int maxTurnsPerDay)
        {
            if (organizationId <= 0 || string.IsNullOrWhiteSpace(userId) || _inner == null)
            {
                return false;
            }

            var hourKey = "assistant:turn:" + organizationId + ":" + userId.Trim();
            var dayKey = "assistant:turn-day:" + organizationId + ":" + userId.Trim();
            var tenantDayKey = "assistant:tenant-day:" + organizationId;

            if (string.IsNullOrWhiteSpace(hourKey) || string.IsNullOrWhiteSpace(dayKey) || string.IsNullOrWhiteSpace(tenantDayKey))
            {
                return false;
            }

            if (!_inner.TryAcquire(hourKey, maxTurnsPerHour, TimeSpan.FromHours(1)))
            {
                return false;
            }

            if (!_inner.TryAcquire(dayKey, maxTurnsPerDay, TimeSpan.FromDays(1)))
            {
                return false;
            }

            return _inner.TryAcquire(tenantDayKey, maxTurnsPerDay, TimeSpan.FromDays(1));
        }

        public bool TryAcquireWrite(int organizationId, string userId, int maxWritesPerDay)
        {
            if (organizationId <= 0 || string.IsNullOrWhiteSpace(userId) || _inner == null || maxWritesPerDay <= 0)
            {
                return false;
            }

            var key = "assistant:write:" + organizationId + ":" + userId.Trim();
            if (string.IsNullOrWhiteSpace(key))
            {
                return false;
            }

            return _inner.TryAcquire(key, maxWritesPerDay, TimeSpan.FromDays(1));
        }
    }
}