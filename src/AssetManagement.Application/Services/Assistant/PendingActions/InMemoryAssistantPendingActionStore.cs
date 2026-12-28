using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AssetManagement.Application.Services.Assistant.PendingActions
{
    /// <summary>Slice 1 store until SQL migration lands on integration branch.</summary>
    public sealed class InMemoryAssistantPendingActionStore : IAssistantPendingActionStore
    {
        private readonly object _sync = new object();
        private readonly Dictionary<string, AssistantPendingAction> _byTokenHash =
            new Dictionary<string, AssistantPendingAction>(StringComparer.OrdinalIgnoreCase);

        public Task InsertAsync(AssistantPendingAction action, CancellationToken cancellationToken)
        {
            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }

            lock (_sync)
            {
                _byTokenHash[action.TokenHash] = Clone(action);
            }

            return Task.CompletedTask;
        }

        public Task<AssistantPendingAction> FindByTokenHashAsync(string tokenHash, int organizationId, CancellationToken cancellationToken)
        {
            lock (_sync)
            {
                AssistantPendingAction action;
                if (!_byTokenHash.TryGetValue(tokenHash, out action))
                {
                    return Task.FromResult<AssistantPendingAction>(null);
                }

                if (action.OrganizationId != organizationId)
                {
                    return Task.FromResult<AssistantPendingAction>(null);
                }

                return Task.FromResult(Clone(action));
            }
        }

        public Task<int> TryClaimAsync(AssistantPendingClaim claim, CancellationToken cancellationToken)
        {
            if (claim == null)
            {
                throw new ArgumentNullException(nameof(claim));
            }

            lock (_sync)
            {
                AssistantPendingAction action;
                if (!_byTokenHash.TryGetValue(claim.TokenHash, out action))
                {
                    return Task.FromResult(0);
                }

                if (action.Status != AssistantPendingStatus.Pending)
                {
                    return Task.FromResult(0);
                }

                if (action.ExpiresAtUtc <= claim.ClaimedAtUtc)
                {
                    return Task.FromResult(0);
                }

                if (action.OrganizationId != claim.OrganizationId
                    || !string.Equals(action.UserId, claim.UserId, StringComparison.OrdinalIgnoreCase)
                    || action.ConversationId != claim.ConversationId
                    || !string.Equals(action.ImpersonationStamp, claim.ImpersonationStamp, StringComparison.Ordinal))
                {
                    return Task.FromResult(0);
                }

                action.Status = AssistantPendingStatus.Executing;
                action.ClaimedAtUtc = claim.ClaimedAtUtc;
                return Task.FromResult(1);
            }
        }

        public Task MarkExecutedAsync(Guid id, int organizationId, CancellationToken cancellationToken)
        {
            UpdateStatus(id, organizationId, AssistantPendingStatus.Executed, DateTime.UtcNow);
            return Task.CompletedTask;
        }

        public Task MarkFailedAsync(Guid id, int organizationId, string reason, CancellationToken cancellationToken)
        {
            UpdateStatus(id, organizationId, AssistantPendingStatus.Failed);
            return Task.CompletedTask;
        }

        public Task MarkRejectedAsync(Guid id, int organizationId, string reason, CancellationToken cancellationToken)
        {
            UpdateStatus(id, organizationId, AssistantPendingStatus.Rejected);
            return Task.CompletedTask;
        }

        /// <summary>Test-only helper to simulate tampering with stored payload bytes.</summary>
        public void TestOnly_MutatePayloadJson(string tokenHash, string payloadJson)
        {
            if (string.IsNullOrWhiteSpace(tokenHash))
            {
                throw new ArgumentException("Token hash is required.", nameof(tokenHash));
            }

            lock (_sync)
            {
                AssistantPendingAction action;
                if (_byTokenHash.TryGetValue(tokenHash, out action))
                {
                    action.PayloadJson = payloadJson;
                }
            }
        }

        private void UpdateStatus(Guid id, int organizationId, string status, DateTime? executedAtUtc = null)
        {
            lock (_sync)
            {
                var action = _byTokenHash.Values.FirstOrDefault(x => x.Id == id && x.OrganizationId == organizationId);
                if (action != null)
                {
                    action.Status = status;
                    if (executedAtUtc.HasValue)
                    {
                        action.ExecutedAtUtc = executedAtUtc;
                    }
                }
            }
        }

        private static AssistantPendingAction Clone(AssistantPendingAction source)
        {
            return new AssistantPendingAction
            {
                Id = source.Id,
                OrganizationId = source.OrganizationId,
                UserId = source.UserId,
                ConversationId = source.ConversationId,
                ImpersonationStamp = source.ImpersonationStamp,
                ImpersonatedByUserId = source.ImpersonatedByUserId,
                ToolName = source.ToolName,
                PayloadJson = source.PayloadJson,
                PayloadSha256 = source.PayloadSha256,
                TokenHash = source.TokenHash,
                PreviewJson = source.PreviewJson,
                IdempotencyKey = source.IdempotencyKey,
                Status = source.Status,
                ExpiresAtUtc = source.ExpiresAtUtc,
                CreatedAtUtc = source.CreatedAtUtc,
                ClaimedAtUtc = source.ClaimedAtUtc,
                ExecutedAtUtc = source.ExecutedAtUtc
            };
        }
    }
}