using System;
using System.Collections.Generic;
using System.Globalization;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Services.Assistant.SlotFilling
{
    public sealed class AssetCreatePlanExecutor
    {
        private readonly IAssetService _assetService;
        private readonly IDepartmentScopeService _departmentScope;
        private readonly IDepartmentService _departmentService;

        public AssetCreatePlanExecutor(
            IAssetService assetService,
            IDepartmentScopeService departmentScope,
            IDepartmentService departmentService)
        {
            _assetService = assetService;
            _departmentScope = departmentScope;
            _departmentService = departmentService;
        }

        public int ExecuteItem(AssistantExecutionContext context, IDictionary<string, string> payload)
        {
            var tag = Get(payload, "AssetTag");
            if (string.IsNullOrWhiteSpace(tag))
            {
                throw new BusinessException("Asset tag is required. The assistant cannot auto-allocate tag numbers.");
            }

            var departmentId = ParseInt(Get(payload, "DepartmentId"));
            if (!departmentId.HasValue)
            {
                throw new BusinessException("Department is required.");
            }

            EnsureDepartmentScope(departmentId.Value);

            var purchaseDate = ParseDate(Get(payload, "PurchaseDate"));

            var model = new AssetCreateVm
            {
                AssetName = Get(payload, "AssetName"),
                AssetTag = tag.Trim(),
                CategoryId = ParseInt(Get(payload, "CategoryId")) ?? 0,
                AssetTypeId = ParseInt(Get(payload, "AssetTypeId")) ?? 0,
                DepartmentId = departmentId,
                PurchaseDate = purchaseDate ?? DateTime.UtcNow.Date,
                DepreciationStartDate = purchaseDate ?? DateTime.UtcNow.Date,
                DepreciationMethod = DepreciationMethod.StraightLine
            };

            var check = _assetService.CheckAssetTag(model.AssetTag, null);
            if (!check.IsAvailable)
            {
                throw new BusinessException(check.Message ?? "Asset tag is not available.");
            }

            return _assetService.Create(model);
        }

        public string BuildPreviewLine(IDictionary<string, string> payload)
        {
            return "Create asset \"" + Get(payload, "AssetName") + "\" with tag " + Get(payload, "AssetTag")
                + " in " + (Get(payload, "DepartmentLabel") ?? Get(payload, "DepartmentId")) + ".";
        }

        public void ValidateTagAvailable(string assetTag)
        {
            if (string.IsNullOrWhiteSpace(assetTag))
            {
                throw new BusinessException("Asset tag is required.");
            }

            var check = _assetService.CheckAssetTag(assetTag.Trim(), null);
            if (!check.IsAvailable)
            {
                throw new BusinessException(check.Message ?? "Asset tag is not available.");
            }
        }

        private void EnsureDepartmentScope(int departmentId)
        {
            var departmentVm = _departmentService.GetById(departmentId);
            if (departmentVm == null || !departmentVm.IsActive)
            {
                throw new BusinessException("Department was not found.");
            }

            if (departmentVm.DepartmentKind != DepartmentKind.Room
                && departmentVm.DepartmentKind != DepartmentKind.Class)
            {
                throw new BusinessException("Assets must be registered to a room or class department.");
            }

            _departmentScope.EnsureCanAccessDepartmentId(departmentId);
        }

        private static string Get(IDictionary<string, string> payload, string key)
        {
            string value;
            return payload != null && payload.TryGetValue(key, out value) ? value : null;
        }

        private static int? ParseInt(string raw)
        {
            int value;
            return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? (int?)value : null;
        }

        private static DateTime? ParseDate(string raw)
        {
            DateTime value;
            if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out value))
            {
                return value.Date;
            }

            return null;
        }
    }
}