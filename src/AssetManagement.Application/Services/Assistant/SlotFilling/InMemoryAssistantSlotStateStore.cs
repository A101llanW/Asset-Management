using System;
using System.Collections.Concurrent;
using System.Globalization;
using AssetManagement.Application.Contracts.Assistant;

namespace AssetManagement.Application.Services.Assistant.SlotFilling
{
    public sealed class InMemoryAssistantSlotStateStore : IAssistantSlotStateStore
    {
        private static readonly TimeSpan SlidingTtl = TimeSpan.FromMinutes(15);
        private readonly ConcurrentDictionary<string, AssistantSlotState> _states = new ConcurrentDictionary<string, AssistantSlotState>(StringComparer.Ordinal);

        public AssistantSlotState Get(int organizationId, string userId, Guid conversationId)
        {
            if (organizationId <= 0 || string.IsNullOrWhiteSpace(userId))
            {
                return null;
            }

            AssistantSlotState state;
            if (!_states.TryGetValue(BuildKey(organizationId, userId, conversationId), out state))
            {
                return null;
            }

            if (state.ExpiresAtUtc <= DateTime.UtcNow)
            {
                Delete(organizationId, userId, conversationId);
                return null;
            }

            return Clone(state);
        }

        public void Save(AssistantSlotState state)
        {
            if (state == null || state.OrganizationId <= 0 || string.IsNullOrWhiteSpace(state.UserId))
            {
                return;
            }

            var now = DateTime.UtcNow;
            state.LastUpdatedUtc = now;
            state.ExpiresAtUtc = now.Add(SlidingTtl);
            _states[BuildKey(state.OrganizationId, state.UserId, state.ConversationId)] = Clone(state);
        }

        public void Delete(int organizationId, string userId, Guid conversationId)
        {
            if (organizationId <= 0 || string.IsNullOrWhiteSpace(userId))
            {
                return;
            }

            AssistantSlotState removed;
            _states.TryRemove(BuildKey(organizationId, userId, conversationId), out removed);
        }

        private static string BuildKey(int organizationId, string userId, Guid conversationId)
        {
            return organizationId.ToString(CultureInfo.InvariantCulture) + ":" + userId.Trim() + ":" + conversationId.ToString("D");
        }

        private static AssistantSlotState Clone(AssistantSlotState source)
        {
            var copy = new AssistantSlotState
            {
                ConversationId = source.ConversationId,
                OrganizationId = source.OrganizationId,
                UserId = source.UserId,
                ToolName = source.ToolName,
                ItemCount = source.ItemCount,
                Status = source.Status,
                PendingSlotName = source.PendingSlotName,
                ExpiresAtUtc = source.ExpiresAtUtc,
                LastUpdatedUtc = source.LastUpdatedUtc
            };

            foreach (var pair in source.SharedValues)
            {
                copy.SharedValues[pair.Key] = pair.Value;
            }

            foreach (var item in source.ItemValues)
            {
                var itemCopy = new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var pair in item)
                {
                    itemCopy[pair.Key] = pair.Value;
                }

                copy.ItemValues.Add(itemCopy);
            }

            if (source.PendingCandidates != null)
            {
                copy.PendingCandidates = new System.Collections.Generic.List<SlotLookupCandidate>();
                foreach (var candidate in source.PendingCandidates)
                {
                    copy.PendingCandidates.Add(new SlotLookupCandidate { Id = candidate.Id, Label = candidate.Label });
                }
            }

            return copy;
        }
    }
}