using System;
using System.Threading;
using System.Threading.Tasks;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Assistant.Security;
using AssetManagement.Application.Services.Assistant.Orchestration;
using AssetManagement.Application.Services.Assistant.Security;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AssetManagement.Application.Services.Assistant.PendingActions
{
    public sealed class AssistantPendingActionService : IAssistantConfirmActionService
    {
        public static readonly TimeSpan PendingTtl = TimeSpan.FromMinutes(10);

        private readonly IAssistantPendingActionStore _store;
        private readonly IAssistantToolCatalog _toolCatalog;
        private readonly IAssistantToolRegistry _registry;
        private readonly AssistantToolGatekeeper _gatekeeper;
        private readonly IAssistantTenantSettingsProvider _tenantSettings;
        private readonly IAssistantAuditSink _audit;
        private readonly IAssistantClock _clock;

        public AssistantPendingActionService(
            IAssistantPendingActionStore store,
            IAssistantToolCatalog toolCatalog,
            IAssistantToolRegistry registry,
            AssistantToolGatekeeper gatekeeper,
            IAssistantTenantSettingsProvider tenantSettings,
            IAssistantAuditSink audit,
            IAssistantClock clock)
        {
            _store = store;
            _toolCatalog = toolCatalog;
            _registry = registry;
            _gatekeeper = gatekeeper;
            _tenantSettings = tenantSettings;
            _audit = audit;
            _clock = clock;
        }

        public async Task<AssistantPendingPreview> CreatePreviewAsync(
            AssistantExecutionContext context,
            string conversationId,
            AssistantToolCall call,
            AssistantToolPreview preview,
            CancellationToken cancellationToken)
        {
            var canonicalPayload = AssistantPayloadCanonicalizer.Canonicalize(call.ArgumentsJson);
            var payloadSha256 = AssistantPayloadHasher.HashSha256Hex(canonicalPayload);
            var stamp = AssistantImpersonationStamp.Normalize(context.ImpersonationStamp);
            var tokenBytes = AssistantConfirmToken.GenerateBytes();
            var token = AssistantConfirmToken.ToBase64Url(tokenBytes);
            var tokenHash = AssistantPayloadHasher.HashToken(tokenBytes);
            var expiresAt = _clock.UtcNow.Add(PendingTtl);
            var previewJson = JsonConvert.SerializeObject(new
            {
                summary = preview.Summary,
                details = preview.DetailsJson
            });

            var conversationGuid = AssistantConversationIds.ParseRequired(conversationId);
            var entity = new AssistantPendingAction
            {
                Id = Guid.NewGuid(),
                OrganizationId = context.OrganizationId,
                UserId = context.UserId,
                ConversationId = conversationGuid,
                ImpersonationStamp = stamp,
                ImpersonatedByUserId = context.ImpersonatedByUserId,
                ToolName = call.Name,
                PayloadJson = canonicalPayload,
                PayloadSha256 = payloadSha256,
                TokenHash = tokenHash,
                PreviewJson = previewJson,
                IdempotencyKey = tokenHash,
                Status = AssistantPendingStatus.Pending,
                ExpiresAtUtc = expiresAt,
                CreatedAtUtc = _clock.UtcNow
            };

            await _store.InsertAsync(entity, cancellationToken).ConfigureAwait(false);
            await _audit.WriteAsync(new AssistantAuditEntry
            {
                OrganizationId = context.OrganizationId,
                UserId = context.UserId,
                ImpersonatedByUserId = context.ImpersonatedByUserId,
                ConversationId = conversationId,
                Action = "Allowed",
                ToolName = call.Name,
                PayloadSha256 = payloadSha256,
                Outcome = "Allowed"
            }, cancellationToken).ConfigureAwait(false);

            return new AssistantPendingPreview
            {
                Token = token,
                ToolName = call.Name,
                PreviewJson = previewJson,
                ExpiresAtUtc = expiresAt
            };
        }

        public async Task<AssistantConfirmResult> ConfirmAndExecuteAsync(
            AssistantExecutionContext context,
            AssistantConfirmRequest request,
            CancellationToken cancellationToken)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Token))
            {
                return Fail("invalid_token", "Confirmation token is required.");
            }

            context = context with { IsConfirmed = true };

            byte[] tokenBytes;
            try
            {
                tokenBytes = AssistantConfirmToken.FromBase64Url(request.Token);
            }
            catch
            {
                return Fail("invalid_token", "Confirmation token is invalid.");
            }

            var tokenHash = AssistantPayloadHasher.HashToken(tokenBytes);
            var pending = await _store.FindByTokenHashAsync(tokenHash, context.OrganizationId, cancellationToken).ConfigureAwait(false);
            if (pending == null)
            {
                return Fail("already_used_or_expired", "This confirmation is invalid or has expired.");
            }

            Guid requestConversationId;
            if (!AssistantConversationIds.TryParse(request.ConversationId, out requestConversationId)
                || pending.ConversationId != requestConversationId
                || !string.Equals(pending.UserId, context.UserId, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(pending.ImpersonationStamp, AssistantImpersonationStamp.Normalize(context.ImpersonationStamp), StringComparison.Ordinal))
            {
                return Fail("binding_mismatch", "Confirmation binding does not match the current session.");
            }

            var claim = new AssistantPendingClaim
            {
                TokenHash = tokenHash,
                OrganizationId = context.OrganizationId,
                UserId = context.UserId,
                ConversationId = requestConversationId,
                ImpersonationStamp = AssistantImpersonationStamp.Normalize(context.ImpersonationStamp),
                ClaimedAtUtc = _clock.UtcNow
            };

            if (await _store.TryClaimAsync(claim, cancellationToken).ConfigureAwait(false) != 1)
            {
                return Fail("already_used_or_expired", "This confirmation was already used or expired.");
            }

            IAssistantTool tool;
            AssistantToolDescriptor descriptor;
            if (!_toolCatalog.TryGet(pending.ToolName, out tool)
                || !_registry.TryGet(pending.ToolName, out descriptor)
                || !AssistantToolInvoker.IsWriteKind(descriptor.Kind))
            {
                await _store.MarkRejectedAsync(pending.Id, context.OrganizationId, "tool_missing", cancellationToken).ConfigureAwait(false);
                return Fail("tool_unavailable", "The pending tool is no longer available.");
            }

            var canonical = AssistantPayloadCanonicalizer.Canonicalize(pending.PayloadJson);
            if (!string.Equals(AssistantPayloadHasher.HashSha256Hex(canonical), pending.PayloadSha256, StringComparison.OrdinalIgnoreCase))
            {
                await _store.MarkRejectedAsync(pending.Id, context.OrganizationId, "payload_hash", cancellationToken).ConfigureAwait(false);
                return Fail("payload_mismatch", "Payload integrity check failed.");
            }

            var settings = await _tenantSettings.GetAsync(context.OrganizationId, cancellationToken).ConfigureAwait(false);
            var prepared = _gatekeeper.TryPrepare(
                context,
                new AssistantToolCall { Name = pending.ToolName, ArgumentsJson = pending.PayloadJson },
                settings.Mode,
                settings.AllowedRoleIds);

            if (prepared.Status == AssistantDispatchStatus.Denied)
            {
                await _store.MarkRejectedAsync(pending.Id, context.OrganizationId, prepared.DenyCode, cancellationToken).ConfigureAwait(false);
                await _audit.WriteAsync(new AssistantAuditEntry
                {
                    OrganizationId = context.OrganizationId,
                    UserId = context.UserId,
                    ImpersonatedByUserId = context.ImpersonatedByUserId,
                    ConversationId = request.ConversationId,
                    Action = "Blocked",
                    ToolName = pending.ToolName,
                    PayloadSha256 = pending.PayloadSha256,
                    Outcome = "Blocked"
                }, cancellationToken).ConfigureAwait(false);
                return Fail(prepared.DenyCode, prepared.DenyMessage);
            }

            var livePreview = await _gatekeeper.PreviewAsync(tool, context, pending.PayloadJson, cancellationToken).ConfigureAwait(false);
            var livePreviewJson = JsonConvert.SerializeObject(new { summary = livePreview.Summary, details = livePreview.DetailsJson });
            if (!string.Equals(NormalizeJson(pending.PreviewJson), NormalizeJson(livePreviewJson), StringComparison.Ordinal))
            {
                await _store.MarkRejectedAsync(pending.Id, context.OrganizationId, "preview_drift", cancellationToken).ConfigureAwait(false);
                return Fail("preview_drift", "The preview changed since you were asked to confirm.");
            }

            var executed = await _gatekeeper.ExecuteAsync(tool, context, pending.PayloadJson, cancellationToken).ConfigureAwait(false);
            if (executed.IsSuccess)
            {
                await _store.MarkExecutedAsync(pending.Id, context.OrganizationId, cancellationToken).ConfigureAwait(false);
                await _audit.WriteAsync(new AssistantAuditEntry
                {
                    OrganizationId = context.OrganizationId,
                    UserId = context.UserId,
                    ImpersonatedByUserId = context.ImpersonatedByUserId,
                    ConversationId = request.ConversationId,
                    Action = "Confirmed",
                    ToolName = pending.ToolName,
                    PayloadSha256 = pending.PayloadSha256,
                    Outcome = "Confirmed"
                }, cancellationToken).ConfigureAwait(false);
                return new AssistantConfirmResult { Succeeded = true, ToolResult = executed };
            }

            await _store.MarkFailedAsync(pending.Id, context.OrganizationId, executed.Message, cancellationToken).ConfigureAwait(false);
            await _audit.WriteAsync(new AssistantAuditEntry
            {
                OrganizationId = context.OrganizationId,
                UserId = context.UserId,
                ImpersonatedByUserId = context.ImpersonatedByUserId,
                ConversationId = request.ConversationId,
                Action = "Failed",
                ToolName = pending.ToolName,
                PayloadSha256 = pending.PayloadSha256,
                Outcome = "Failed"
            }, cancellationToken).ConfigureAwait(false);
            return new AssistantConfirmResult
            {
                Succeeded = false,
                ErrorCode = "execute_failed",
                ErrorMessage = executed.Message ?? "Tool execution failed.",
                ToolResult = executed
            };
        }

        private static string NormalizeJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return string.Empty;
            }

            return JToken.Parse(json).ToString(Newtonsoft.Json.Formatting.None);
        }

        private static AssistantConfirmResult Fail(string code, string message)
        {
            return new AssistantConfirmResult
            {
                Succeeded = false,
                ErrorCode = code,
                ErrorMessage = message
            };
        }
    }
}