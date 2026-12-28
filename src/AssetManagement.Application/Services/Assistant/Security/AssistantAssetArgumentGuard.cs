using System;
using AssetManagement.Application.Contracts;
using AssetManagement.Domain.Entities;
using Newtonsoft.Json.Linq;

namespace AssetManagement.Application.Services.Assistant.Security
{
    public static class AssistantAssetArgumentGuard
    {
        public static bool TryValidateScopedAsset(
            IUnitOfWork unitOfWork,
            int organizationId,
            string argumentsJson,
            out string errorCode,
            out string summary)
        {
            errorCode = null;
            summary = null;
            if (unitOfWork == null || organizationId <= 0)
            {
                return true;
            }

            int assetId;
            if (!TryExtractAssetId(argumentsJson, out assetId))
            {
                return true;
            }

            var asset = unitOfWork.Repository<Asset>().GetById(assetId);
            if (asset == null || !asset.IsActive)
            {
                errorCode = "not_found";
                summary = "Asset was not found.";
                return false;
            }

            if (!asset.OrganizationId.HasValue || asset.OrganizationId.Value != organizationId)
            {
                errorCode = "not_found";
                summary = "Asset was not found.";
                return false;
            }

            return true;
        }

        private static bool TryExtractAssetId(string argumentsJson, out int assetId)
        {
            assetId = 0;
            if (string.IsNullOrWhiteSpace(argumentsJson))
            {
                return false;
            }

            try
            {
                var obj = JToken.Parse(argumentsJson) as JObject;
                if (obj == null)
                {
                    return false;
                }

                var token = obj["assetId"] ?? obj["AssetId"];
                if (token == null || token.Type != JTokenType.Integer)
                {
                    return false;
                }

                assetId = token.Value<int>();
                return assetId > 0;
            }
            catch
            {
                return false;
            }
        }
    }
}