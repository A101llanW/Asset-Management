using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Domain.Entities;

namespace AssetManagement.Application.Services.Assistant.Security
{
    public sealed class TenantAssistantSettingsReader : ITenantAssistantSettingsReader
    {
        private readonly IUnitOfWork _unitOfWork;

        public TenantAssistantSettingsReader(IUnitOfWork unitOfWork)
        {
            _unitOfWork = unitOfWork;
        }

        public TenantAssistantSettings GetOrOff(int organizationId)
        {
            var row = _unitOfWork.Repository<TenantAssistantSettings>()
                .Find(x => x.OrganizationId == organizationId)
                .FirstOrDefault();
            if (row == null)
            {
                return new TenantAssistantSettings
                {
                    OrganizationId = organizationId,
                    Mode = AssistantTenantModes.Off,
                    AllowedRoleIdsJson = "[]",
                    ModelTier = "FastOnly",
                    MaxTurnsPerHour = 30,
                    MaxWritesPerDay = 10,
                    MaxTurnsPerDay = 200,
                    ConversationRetentionDays = 30,
                    PendingActionMinutes = 10
                };
            }

            return row;
        }
    }
}