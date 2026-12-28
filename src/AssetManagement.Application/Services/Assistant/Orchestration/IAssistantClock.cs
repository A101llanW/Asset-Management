using System;

namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    public interface IAssistantClock
    {
        DateTime UtcNow { get; }
    }
}