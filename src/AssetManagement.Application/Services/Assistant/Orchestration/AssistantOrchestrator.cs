using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Services.Assistant.Ollama;
using AssetManagement.Application.Services.Assistant.PendingActions;
using IAssistantConfirmActionService = AssetManagement.Application.Services.Assistant.PendingActions.IAssistantConfirmActionService;
using Newtonsoft.Json;

namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    public sealed class AssistantOrchestrator : IAssistantOrchestrator
    {
        public const int MaxToolSteps = 5;

        private readonly IAssistantContextFactory _contextFactory;
        private readonly IAssistantTenantSettingsProvider _tenantSettings;
        private readonly IModelRouter _modelRouter;
        private readonly IOllamaChatClient _ollama;
        private readonly IAssistantToolCatalog _toolCatalog;
        private readonly IAssistantToolDispatcher _dispatcher;
        private readonly IAssistantConfirmActionService _pendingActions;
        private readonly IHelpBotFallback _helpBot;
        private readonly OllamaOptions _ollamaOptions;

        public AssistantOrchestrator(
            IAssistantContextFactory contextFactory,
            IAssistantTenantSettingsProvider tenantSettings,
            IModelRouter modelRouter,
            IOllamaChatClient ollama,
            IAssistantToolCatalog toolCatalog,
            IAssistantToolDispatcher dispatcher,
            IAssistantConfirmActionService pendingActions,
            IHelpBotFallback helpBot,
            OllamaOptions ollamaOptions)
        {
            _contextFactory = contextFactory;
            _tenantSettings = tenantSettings;
            _modelRouter = modelRouter;
            _ollama = ollama;
            _toolCatalog = toolCatalog;
            _dispatcher = dispatcher;
            _pendingActions = pendingActions;
            _helpBot = helpBot;
            _ollamaOptions = ollamaOptions ?? new OllamaOptions();
        }

        public async Task RunTurnAsync(
            AssistantTurnRequest request,
            IAssistantSseWriter sse,
            CancellationToken cancellationToken)
        {
            if (request == null)
            {
                throw new ArgumentNullException(nameof(request));
            }

            var context = _contextFactory.Create();
            var settings = await _tenantSettings.GetAsync(context.OrganizationId, cancellationToken).ConfigureAwait(false);

            if (settings.Mode == AssistantMode.Off)
            {
                await EmitFallbackAsync(sse, request, "mode_off", cancellationToken).ConfigureAwait(false);
                return;
            }

            context = context with { TenantMode = AssistantTenantModeText.FromAssistantMode(settings.Mode) };
            if (!AssistantRoleAccess.IsRoleAllowed(context, settings.AllowedRoleIds))
            {
                await WriteAsync(sse, "error", new { code = "forbidden", message = "Your role cannot use the assistant." }, cancellationToken).ConfigureAwait(false);
                await WriteAsync(sse, "done", new { conversationId = request.ConversationId }, cancellationToken).ConfigureAwait(false);
                return;
            }

            var route = _modelRouter.Resolve(settings.ModelTier);
            await WriteAsync(sse, "status", new { phase = "thinking" }, cancellationToken).ConfigureAwait(false);

            var messages = BuildMessages(request);
            var ollamaRequest = new OllamaChatRequest
            {
                UserId = context.UserId,
                Model = route.OllamaTag,
                Stream = true,
                Messages = messages,
                Tools = route.ToolsEnabled
                    ? BuildOllamaTools(_toolCatalog.ListForMode(settings.Mode, route.ToolsEnabled))
                    : null
            };

            var timeouts = new OllamaTimeouts(
                _ollamaOptions.ConnectTimeoutMs,
                _ollamaOptions.IdleTimeoutMs,
                _ollamaOptions.TurnTimeoutMs);

            IReadOnlyList<OllamaToolCall> pendingToolCalls = null;
            try
            {
                await foreach (var chunk in _ollama.ChatStreamAsync(ollamaRequest, timeouts, cancellationToken).ConfigureAwait(false))
                {
                    if (!string.IsNullOrEmpty(chunk.ContentDelta))
                    {
                        await WriteAsync(sse, "delta", new { text = chunk.ContentDelta }, cancellationToken).ConfigureAwait(false);
                    }

                    if (chunk.ToolCalls != null && chunk.ToolCalls.Count > 0)
                    {
                        pendingToolCalls = chunk.ToolCalls;
                    }

                    if (chunk.Done)
                    {
                        break;
                    }
                }
            }
            catch (OllamaUnreachableException)
            {
                await EmitFallbackAsync(sse, request, "ollama_unreachable", cancellationToken).ConfigureAwait(false);
                return;
            }

            if (!route.ToolsEnabled || pendingToolCalls == null || pendingToolCalls.Count == 0)
            {
                await WriteAsync(sse, "done", new { conversationId = request.ConversationId }, cancellationToken).ConfigureAwait(false);
                return;
            }

            var toolSteps = 0;
            for (var i = 0; i < pendingToolCalls.Count; i++)
            {
                toolSteps++;
                if (toolSteps > MaxToolSteps)
                {
                    await WriteAsync(sse, "error", new { code = "max_tool_steps", message = "Maximum tool steps exceeded." }, cancellationToken).ConfigureAwait(false);
                    await WriteAsync(sse, "done", new { conversationId = request.ConversationId }, cancellationToken).ConfigureAwait(false);
                    return;
                }

                var function = pendingToolCalls[i].Function;
                var call = new AssistantToolCall
                {
                    Name = function?.Name,
                    ArgumentsJson = function?.Arguments ?? "{}"
                };

                await WriteAsync(sse, "tool_start", new { tool = call.Name, step = toolSteps }, cancellationToken).ConfigureAwait(false);
                var dispatch = await _dispatcher.DispatchAsync(context, request.ConversationId, call, cancellationToken).ConfigureAwait(false);

                if (dispatch.Status == AssistantDispatchStatus.Denied)
                {
                    await WriteAsync(sse, "tool_result", new { tool = call.Name, ok = false, result = dispatch.DenyMessage }, cancellationToken).ConfigureAwait(false);
                    await WriteAsync(sse, "error", new { code = dispatch.DenyCode, message = dispatch.DenyMessage }, cancellationToken).ConfigureAwait(false);
                    await WriteAsync(sse, "done", new { conversationId = request.ConversationId }, cancellationToken).ConfigureAwait(false);
                    return;
                }

                if (dispatch.Status == AssistantDispatchStatus.AwaitingConfirmation)
                {
                    var preview = dispatch.PendingPreview;
                    await WriteAsync(sse, "confirm_required", new
                    {
                        awaitingConfirmation = true,
                        conversationId = request.ConversationId,
                        token = preview.Token,
                        tool = preview.ToolName,
                        preview = preview.PreviewJson,
                        expiresAtUtc = preview.ExpiresAtUtc
                    }, cancellationToken).ConfigureAwait(false);
                    await WriteAsync(sse, "done", new { conversationId = request.ConversationId, awaitingConfirmation = true }, cancellationToken).ConfigureAwait(false);
                    return;
                }

                await WriteAsync(sse, "tool_result", new
                {
                    tool = call.Name,
                    ok = dispatch.ToolResult != null && dispatch.ToolResult.IsSuccess,
                    result = AssistantToolInvoker.ToResultPayload(dispatch.ToolResult)
                }, cancellationToken).ConfigureAwait(false);
            }

            await WriteAsync(sse, "done", new { conversationId = request.ConversationId }, cancellationToken).ConfigureAwait(false);
        }

        public async Task ConfirmAsync(
            AssistantConfirmRequest request,
            IAssistantSseWriter sse,
            CancellationToken cancellationToken)
        {
            var context = _contextFactory.Create() with
            {
                IsConfirmed = true,
                IdempotencyKey = request.Token
            };
            var result = await _pendingActions.ConfirmAndExecuteAsync(context, request, cancellationToken).ConfigureAwait(false);
            if (!result.Succeeded)
            {
                await WriteAsync(sse, "error", new { code = result.ErrorCode, message = result.ErrorMessage }, cancellationToken).ConfigureAwait(false);
                await WriteAsync(sse, "done", new { conversationId = request.ConversationId }, cancellationToken).ConfigureAwait(false);
                return;
            }

            await WriteAsync(sse, "tool_result", new
            {
                tool = "confirmed_write",
                ok = true,
                result = AssistantToolInvoker.ToResultPayload(result.ToolResult)
            }, cancellationToken).ConfigureAwait(false);
            await WriteAsync(sse, "done", new { conversationId = request.ConversationId }, cancellationToken).ConfigureAwait(false);
        }

        private async Task EmitFallbackAsync(
            IAssistantSseWriter sse,
            AssistantTurnRequest request,
            string reason,
            CancellationToken cancellationToken)
        {
            await WriteAsync(sse, "fallback", new { reason }, cancellationToken).ConfigureAwait(false);
            var text = _helpBot.Answer(request.UserMessage);
            await WriteAsync(sse, "delta", new { text }, cancellationToken).ConfigureAwait(false);
            await WriteAsync(sse, "done", new { conversationId = request.ConversationId }, cancellationToken).ConfigureAwait(false);
        }

        private static List<OllamaChatMessage> BuildMessages(AssistantTurnRequest request)
        {
            var list = new List<OllamaChatMessage>();
            if (request.History != null)
            {
                foreach (var item in request.History)
                {
                    list.Add(new OllamaChatMessage
                    {
                        Role = item.Role,
                        Content = item.Content
                    });
                }
            }

            list.Add(new OllamaChatMessage { Role = "user", Content = request.UserMessage ?? string.Empty });
            return list;
        }

        private static IReadOnlyList<object> BuildOllamaTools(IReadOnlyList<IAssistantTool> tools)
        {
            var list = new List<object>();
            foreach (var tool in tools)
            {
                list.Add(new
                {
                    type = "function",
                    function = new
                    {
                        name = tool.Name,
                        description = tool.Description,
                        parameters = JsonConvert.DeserializeObject(tool.ParametersJsonSchema ?? "{}")
                    }
                });
            }

            return list;
        }

        private static Task WriteAsync(IAssistantSseWriter sse, string name, object payload, CancellationToken cancellationToken)
        {
            return sse.WriteAsync(new AssistantSseEvent
            {
                Event = name,
                DataJson = AssistantSseJson.Serialize(payload)
            }, cancellationToken);
        }
    }
}