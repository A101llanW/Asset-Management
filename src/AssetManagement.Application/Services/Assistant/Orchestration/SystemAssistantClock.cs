using System;

namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    public sealed class SystemAssistantClock : IAssistantClock
    {
        public DateTime UtcNow
        {
            get { return DateTime.UtcNow; }
        }
    }
}