using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;

namespace AssetManagement.Application.Services
{
    /// <summary>
    /// 2026-11-13 (Allan, approved 12:56 EAT; design docs/design/tag-to-register.md section 5): "Create similar".
    /// One source asset, 1-100 copies, each row with its own room, purchase date, cost and optional serial. Copies the
    /// classification (type can be changed; the sub-type is then re-picked and depreciation switches to the new sub-type's
    /// defaults, Q20), name, description, depreciation method/rate/life, salvage value and the warranty LENGTH (each row's
    /// warranty starts on its own purchase date; end = start + length - 1 day). Brand/model come from the sub-type (Q21, in
    /// Create). Everything is created in ONE transaction through Create (retired-tag check, reference guard, serial check,
    /// tag numbers allocated on save), with one Asset.CreatedSimilar audit row per new asset naming the source.
    /// </summary>
    public partial class AssetService
    {
        public const string CreatedSimilarAuditAction = "Asset.CreatedSimilar";
        public const string SourceNotFoundMessage = "That asset can't be found.";
        public const string BatchAlreadySavedMessage = "These assets were already created (this form was saved before). Open the asset list to see them.";

        private static readonly ConcurrentDictionary<string, DateTime> CreateSimilarBatches = new ConcurrentDictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        public CreateSimilarVm GetCreateSimilarForm(int sourceAssetId)
        {
            var source = LoadCreateSimilarSource(sourceAssetId);
            if (source == null)
            {
                throw new BusinessException(SourceNotFoundMessage);
            }

            var assetType = _unitOfWork.Repository<AssetType>().GetById(source.AssetTypeId);
            var subType = source.AssetSubTypeId.HasValue ? _unitOfWork.Repository<AssetSubType>().GetById(source.AssetSubTypeId.Value) : null;
            var activeSubType = subType != null && subType.IsActive && subType.AssetTypeId == source.AssetTypeId ? subType : null;
            var department = source.DepartmentId.HasValue ? _unitOfWork.Repository<Department>().GetById(source.DepartmentId.Value) : null;
            var activeDepartment = department != null && department.IsActive ? department : null;
            var today = KenyaTimeHelper.FromUtc(DateTime.UtcNow).Date;
            var term = WarrantyTermRules.Derive(source.WarrantyStartDate, source.WarrantyEndDate, source.PurchaseDate);

            var model = new CreateSimilarVm
            {
                SourceAssetId = source.Id,
                BatchId = Guid.NewGuid().ToString("N"),
                CategoryId = assetType != null ? assetType.AssetCategoryId : source.CategoryId,
                AssetTypeId = source.AssetTypeId,
                AssetSubTypeId = activeSubType == null ? (int?)null : activeSubType.Id,
                AssetSubTypeName = activeSubType == null ? null : AssetSubTypeNormalizer.NormalizeName(activeSubType.Name),
                AssetName = source.AssetName,
                Description = source.Description,
                Quantity = 1,
                DefaultPurchaseDate = today,
                // 2026-12-10: cost starts blank ("Not set"), like Create/Edit; a blank cost is saved as NULL, never 0.
                DefaultAcquisitionCost = null,
                Condition = AssetCondition.New,
                SupplierId = null,
                DepreciationMethod = source.DepreciationMethod == 0 ? DepreciationMethod.StraightLine : source.DepreciationMethod,
                UseCustomDepreciationLife = source.DepreciationLifeMonths.HasValue && source.DepreciationLifeMonths.Value > 0,
                DepreciationLifeMonths = source.DepreciationLifeMonths.HasValue && source.DepreciationLifeMonths.Value > 0 ? source.DepreciationLifeMonths : null,
                UseCustomDepreciationRate = source.DepreciationRatePercent.HasValue && source.DepreciationRatePercent.Value > 0,
                DepreciationRatePercent = source.DepreciationRatePercent.HasValue && source.DepreciationRatePercent.Value > 0 ? source.DepreciationRatePercent : null,
                SalvageValue = source.SalvageValue < 0 ? 0 : source.SalvageValue,
                DepreciationSubTypeId = activeSubType == null ? (int?)null : activeSubType.Id,
                WarrantyLength = term == null ? (int?)null : term.Length,
                WarrantyUnit = term == null ? WarrantyTermRules.Months : term.Unit,
                SourceAssetTag = source.AssetTag,
                SourceAssetName = source.AssetName,
                SourceIsRetired = AssetTagReuseRules.IsRetired(source),
                SourceDepartmentId = activeDepartment == null ? (int?)null : activeDepartment.Id,
                SourceDepartmentName = activeDepartment == null ? null : activeDepartment.Name,
                SourceAssetSubTypeId = source.AssetSubTypeId,
                SourceWarrantyNote = term == null ? null : WarrantyTermRules.Describe(term)
            };
            model.Rows.Add(new CreateSimilarRowVm
            {
                DepartmentId = model.SourceDepartmentId,
                PurchaseDate = today,
                AcquisitionCost = null
            });
            return model;
        }

        public IList<CreateSimilarErrorVm> ValidateCreateSimilar(CreateSimilarVm model)
        {
            var errors = new List<CreateSimilarErrorVm>();
            Action<int?, string, string> add = (row, field, message) => errors.Add(new CreateSimilarErrorVm { Row = row, Field = field, Message = message });
            if (model == null)
            {
                add(null, null, "Create similar details are required.");
                return errors;
            }

            var source = LoadCreateSimilarSource(model.SourceAssetId);
            if (source == null)
            {
                add(null, "SourceAssetId", SourceNotFoundMessage);
                return errors;
            }

            if (string.IsNullOrWhiteSpace(model.BatchId))
            {
                add(null, "BatchId", "This form has expired. Open Create similar again.");
            }
            else if (CreateSimilarBatches.ContainsKey(BatchKey(model.BatchId)))
            {
                add(null, "BatchId", BatchAlreadySavedMessage);
            }

            var organizationId = CurrentOrganizationId();
            var assetType = model.AssetTypeId > 0 ? _unitOfWork.Repository<AssetType>().GetById(model.AssetTypeId) : null;
            if (assetType == null || !assetType.IsActive || !SameOrganization(assetType.OrganizationId, organizationId))
            {
                add(null, "AssetTypeId", "Pick an active type.");
                assetType = null;
            }

            var subType = model.AssetSubTypeId.HasValue && model.AssetSubTypeId.Value > 0
                ? _unitOfWork.Repository<AssetSubType>().GetById(model.AssetSubTypeId.Value)
                : null;
            var typeName = assetType == null ? null : assetType.Name;
            if (subType == null || !SameOrganization(subType.OrganizationId, organizationId) || (assetType != null && subType.AssetTypeId != assetType.Id))
            {
                add(null, "AssetSubTypeId", typeName == null ? "Pick a sub-type." : "Pick a sub-type of " + typeName + ".");
            }
            else if (!subType.IsActive)
            {
                add(null, "AssetSubTypeId", "Pick a sub-type of " + (typeName ?? "this type") + "; " + AssetSubTypeNormalizer.NormalizeName(subType.Name) + " is no longer active.");
            }

            try
            {
                AssetNameRules.EnsureValid(model.AssetName);
            }
            catch (BusinessException ex)
            {
                add(null, "AssetName", ex.Message);
            }

            var rows = model.Rows ?? new List<CreateSimilarRowVm>();
            if (!CreateSimilarRules.IsValidQuantity(model.Quantity))
            {
                add(null, "Quantity", CreateSimilarRules.QuantityMessage);
            }
            else if (rows.Count != model.Quantity)
            {
                add(null, "Quantity", "The table has " + rows.Count + " rows but the quantity is " + model.Quantity + ". Set the quantity again.");
            }

            if (rows.Count > CreateSimilarRules.MaxQuantity)
            {
                return errors;
            }

            if (!model.WarrantyPerRow)
            {
                var warrantyProblem = WarrantyTermRules.Validate(model.WarrantyLength, model.WarrantyUnit);
                if (warrantyProblem != null)
                {
                    add(null, "WarrantyLength", warrantyProblem);
                }
            }

            if (model.CanManageDepreciationSettings)
            {
                if (model.SalvageValue < 0)
                {
                    add(null, "SalvageValue", "Salvage value can't be negative.");
                }

                if (model.UseCustomDepreciationRate && model.DepreciationRatePercent.HasValue
                    && (model.DepreciationRatePercent.Value <= 0 || model.DepreciationRatePercent.Value > 100))
                {
                    add(null, "DepreciationRatePercent", "Annual depreciation rate must be between 0.01 and 100.");
                }

                if (model.UseCustomDepreciationLife && model.DepreciationLifeMonths.HasValue && model.DepreciationLifeMonths.Value <= 0)
                {
                    add(null, "DepreciationLifeMonths", "Useful life must be at least 1 month.");
                }
            }

            var departments = _unitOfWork.Repository<Department>().GetAll().ToDictionary(x => x.Id);
            for (var i = 0; i < rows.Count; i++)
            {
                var number = i + 1;
                var row = rows[i] ?? new CreateSimilarRowVm();
                Department department;
                if (!row.DepartmentId.HasValue || row.DepartmentId.Value <= 0)
                {
                    add(number, "DepartmentId", "Row " + number + ": pick a department/room.");
                }
                else if (!departments.TryGetValue(row.DepartmentId.Value, out department) || !department.IsActive
                    || !SameOrganization(department.OrganizationId, organizationId))
                {
                    add(number, "DepartmentId", "Row " + number + ": that department/room is not available. Pick another.");
                }
                else if (!CanUseDepartment(department))
                {
                    add(number, "DepartmentId", "Row " + number + ": you can't add assets to " + DepartmentPath(department, departments) + ".");
                }

                var purchaseDate = row.PurchaseDate ?? model.DefaultPurchaseDate;
                if (!purchaseDate.HasValue || purchaseDate.Value.Year < 1900)
                {
                    add(number, "PurchaseDate", "Row " + number + ": enter a purchase date.");
                }

                var cost = row.AcquisitionCost ?? model.DefaultAcquisitionCost;
                if (cost.HasValue && cost.Value < 0)
                {
                    add(number, "AcquisitionCost", "Row " + number + ": cost can't be negative.");
                }
                else if (cost.HasValue && cost.Value > AssetPriceRules.MaxPrice)
                {
                    add(number, "AcquisitionCost", "Row " + number + ": cost is too large.");
                }

                if (model.WarrantyPerRow)
                {
                    var rowWarranty = WarrantyTermRules.Validate(row.WarrantyLength, row.WarrantyUnit);
                    if (rowWarranty != null)
                    {
                        add(number, "WarrantyLength", "Row " + number + ": " + rowWarranty);
                    }
                }
            }

            var serials = rows.Select(x => x == null ? null : x.SerialNumber).ToList();
            foreach (var duplicate in CreateSimilarRules.FindDuplicateSerials(serials))
            {
                add(duplicate.Value[0], "SerialNumber", CreateSimilarRules.DuplicateSerialMessage(duplicate));
            }

            if (organizationId.HasValue && _operationsQueryRepository != null)
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < serials.Count; i++)
                {
                    var serial = CreateSimilarRules.NormalizeSerial(serials[i]);
                    if (serial == null || !seen.Add(serial))
                    {
                        continue;
                    }

                    if (_operationsQueryRepository.ExistsActiveSerialNumber(organizationId.Value, serial, null))
                    {
                        add(i + 1, "SerialNumber", "Row " + (i + 1) + ": serial " + serial + " is already on another asset.");
                    }
                }
            }

            return errors;
        }

        public CreateSimilarResultVm CreateSimilar(CreateSimilarVm model)
        {
            var errors = ValidateCreateSimilar(model);
            if (errors.Count > 0)
            {
                throw new BusinessException(string.Join(" ", errors.Select(x => x.Message)));
            }

            var batchKey = BatchKey(model.BatchId);
            if (!CreateSimilarBatches.TryAdd(batchKey, DateTime.UtcNow))
            {
                throw new BusinessException(BatchAlreadySavedMessage);
            }

            try
            {
                var result = CreateSimilarCore(model);
                PurgeOldBatches();
                return result;
            }
            catch
            {
                DateTime ignored;
                CreateSimilarBatches.TryRemove(batchKey, out ignored);
                throw;
            }
        }

        private CreateSimilarResultVm CreateSimilarCore(CreateSimilarVm model)
        {
            var source = LoadCreateSimilarSource(model.SourceAssetId);
            var assetType = _unitOfWork.Repository<AssetType>().GetById(model.AssetTypeId);
            var subType = _unitOfWork.Repository<AssetSubType>().GetById(model.AssetSubTypeId.Value);
            var sameSubTypeAsSource = source.AssetSubTypeId.HasValue && source.AssetSubTypeId.Value == subType.Id;
            var typeChanged = !sameSubTypeAsSource || source.AssetTypeId != assetType.Id;

            // Q20: values that belong to another sub-type (the type/sub-type was changed) fall back to the new sub-type's
            // defaults: straight line, life and rate inherited from the asset type / category. Salvage value stays as copied.
            DepreciationMethod method;
            int? life;
            decimal? rate;
            decimal salvage;
            if (model.CanManageDepreciationSettings)
            {
                var valuesMatchSubType = model.DepreciationSubTypeId.HasValue && model.DepreciationSubTypeId.Value == subType.Id;
                method = valuesMatchSubType && model.DepreciationMethod != 0 ? model.DepreciationMethod : DepreciationMethod.StraightLine;
                life = valuesMatchSubType && model.UseCustomDepreciationLife && model.DepreciationLifeMonths > 0 ? model.DepreciationLifeMonths : null;
                rate = valuesMatchSubType && model.UseCustomDepreciationRate && model.DepreciationRatePercent > 0 ? model.DepreciationRatePercent : null;
                salvage = model.SalvageValue < 0 ? 0 : model.SalvageValue;
            }
            else
            {
                // Without depreciation permission the posted values are ignored: the source's values, or the defaults (Q20).
                method = sameSubTypeAsSource && source.DepreciationMethod != 0 ? source.DepreciationMethod : DepreciationMethod.StraightLine;
                life = sameSubTypeAsSource && source.DepreciationLifeMonths > 0 ? source.DepreciationLifeMonths : null;
                rate = sameSubTypeAsSource && source.DepreciationRatePercent > 0 ? source.DepreciationRatePercent : null;
                salvage = source.SalvageValue < 0 ? 0 : source.SalvageValue;
            }

            var departments = _unitOfWork.Repository<Department>().GetAll().ToDictionary(x => x.Id);
            var condition = model.Condition == 0 ? AssetCondition.New : model.Condition;
            var supplierId = model.SupplierId.HasValue && model.SupplierId.Value > 0 ? model.SupplierId : null;
            var description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();
            var result = new CreateSimilarResultVm
            {
                BatchId = model.BatchId,
                SourceAssetId = source.Id,
                SourceAssetTag = source.AssetTag,
                SourceAssetName = source.AssetName
            };
            var rows = model.Rows;
            var sourceRetired = AssetTagReuseRules.IsRetired(source);

            _unitOfWork.ExecuteInTransaction(() =>
            {
                for (var i = 0; i < rows.Count; i++)
                {
                    var row = rows[i];
                    var purchaseDate = (row.PurchaseDate ?? model.DefaultPurchaseDate).Value.Date;
                    // Blank row cost falls back to the batch cost; both blank = NULL ("Not set"). An explicit 0 stays 0.
                    var cost = AssetPriceRules.Normalize(row.AcquisitionCost ?? model.DefaultAcquisitionCost);
                    var warrantyLength = model.WarrantyPerRow ? row.WarrantyLength : model.WarrantyLength;
                    var warrantyUnit = WarrantyTermRules.NormalizeUnit(model.WarrantyPerRow ? row.WarrantyUnit : model.WarrantyUnit);
                    var warrantyEnd = WarrantyTermRules.EndDate(purchaseDate, warrantyLength, warrantyUnit);
                    var serial = CreateSimilarRules.NormalizeSerial(row.SerialNumber);
                    var createModel = new AssetCreateVm
                    {
                        AssetName = model.AssetName,
                        AssetTag = null,
                        CategoryId = assetType.AssetCategoryId,
                        AssetTypeId = assetType.Id,
                        AssetSubTypeId = subType.Id,
                        SerialNumber = serial,
                        Description = description,
                        PurchaseDate = purchaseDate,
                        AcquisitionCost = cost,
                        Currency = model.Currency,
                        SupplierId = supplierId,
                        DepartmentId = row.DepartmentId,
                        CurrentStatus = AssetStatus.InStore,
                        Condition = condition,
                        CanManageDepreciationSettings = true,
                        DepreciationMethod = method,
                        UseCustomDepreciationLife = life.HasValue,
                        DepreciationLifeMonths = life,
                        UseCustomDepreciationRate = rate.HasValue,
                        DepreciationRatePercent = rate,
                        SalvageValue = salvage,
                        DepreciationStartDate = purchaseDate,
                        WarrantyStartDate = warrantyEnd.HasValue ? purchaseDate : (DateTime?)null,
                        WarrantyEndDate = warrantyEnd,
                        ApprovalProcesses = model.ApprovalProcesses ?? new List<ApprovalProcessSettingsVm>()
                    };

                    var assetId = Create(createModel);
                    var created = _unitOfWork.Repository<Asset>().GetById(assetId);
                    var tag = created == null ? createModel.AssetTag : created.AssetTag;
                    Department department;
                    departments.TryGetValue(row.DepartmentId.Value, out department);
                    _auditWriter.Write(
                        CreatedSimilarAuditAction,
                        nameof(Asset),
                        assetId.ToString(CultureInfo.InvariantCulture),
                        "source=" + source.Id.ToString(CultureInfo.InvariantCulture) + " " + source.AssetTag + (sourceRetired ? " (retired)" : string.Empty),
                        "batch=" + model.BatchId
                            + "; row=" + (i + 1) + "/" + rows.Count
                            + "; tag=" + tag
                            + "; department=" + row.DepartmentId.Value.ToString(CultureInfo.InvariantCulture)
                            + "; purchaseDate=" + purchaseDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                            + "; cost=" + (cost.HasValue ? cost.Value.ToString("0.00", CultureInfo.InvariantCulture) : "-")
                            + "; serial=" + (serial ?? "-")
                            + "; warranty=" + (warrantyEnd.HasValue ? warrantyLength + " " + warrantyUnit : "none")
                            + "; typeChanged=" + (typeChanged ? "yes" : "no"));
                    result.Created.Add(new CreatedAssetRowVm
                    {
                        Row = i + 1,
                        AssetId = assetId,
                        AssetTag = tag,
                        AssetName = createModel.AssetName,
                        DepartmentName = department == null ? null : department.Name,
                        PurchaseDate = purchaseDate,
                        AcquisitionCost = cost,
                        SerialNumber = serial,
                        WarrantyEndDate = warrantyEnd
                    });
                }
            });

            return result;
        }

        public IList<CreateSimilarTagPreviewVm> GetCreateSimilarTagPreview(IEnumerable<int> departmentIds)
        {
            var ids = (departmentIds ?? Enumerable.Empty<int>()).Where(x => x > 0).Distinct().Take(CreateSimilarRules.MaxQuantity).ToList();
            var previews = new List<CreateSimilarTagPreviewVm>();
            var organizationId = CurrentOrganizationId();
            if (ids.Count == 0 || !organizationId.HasValue)
            {
                return previews;
            }

            var settings = _unitOfWork.Repository<SystemSetting>().GetAll()
                .Where(x => x.SettingKey != null)
                .GroupBy(x => x.SettingKey, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().SettingValue, StringComparer.OrdinalIgnoreCase);
            var structured = AssetTagPrefixResolver.IsEnabled(settings);
            var departments = _unitOfWork.Repository<Department>().GetAll().ToDictionary(x => x.Id);
            var options = AssetTagPrefixResolver.GetOptions(settings, OrganizationSectionService.LoadCatalog(_unitOfWork));
            if (options.UseRenameHistoryFallback && _tagRenameStore != null)
            {
                options.RenameHistoryPrefixes = _tagRenameStore.GetLatestAppliedRoomPrefixes(organizationId.Value);
            }

            foreach (var id in ids)
            {
                Department department;
                if (!departments.TryGetValue(id, out department) || !SameOrganization(department.OrganizationId, organizationId))
                {
                    continue;
                }

                if (!structured)
                {
                    previews.Add(new CreateSimilarTagPreviewVm { DepartmentId = id, Structured = false });
                    continue;
                }

                var resolution = AssetTagPrefixResolver.ResolveWithOptions(id, departments, options);
                var next = _tagSequenceStore != null
                    ? _tagSequenceStore.PeekNext(organizationId.Value, resolution.Prefix)
                    : AssetTagHelper.GetNextSequence(_unitOfWork.Repository<Asset>().Query(), resolution.Prefix + "-");
                previews.Add(new CreateSimilarTagPreviewVm { DepartmentId = id, Structured = true, Prefix = resolution.Prefix, Next = next });
            }

            return previews;
        }

        /// <summary>The source asset when it exists in this company and the user can see it (retired/disposed allowed, Q16); else null.</summary>
        private Asset LoadCreateSimilarSource(int sourceAssetId)
        {
            if (sourceAssetId <= 0)
            {
                return null;
            }

            var source = _unitOfWork.Repository<Asset>().GetById(sourceAssetId);
            if (source == null || !SameOrganization(source.OrganizationId, CurrentOrganizationId()) || !CanCurrentUserSeeAsset(source))
            {
                return null;
            }

            return source;
        }

        private bool CanUseDepartment(Department department)
        {
            if (_departmentScope == null)
            {
                return true;
            }

            try
            {
                _departmentScope.EnsureCanAccessDepartment(department);
                return true;
            }
            catch (BusinessException)
            {
                return false;
            }
        }

        private int? CurrentOrganizationId()
        {
            return _organizationScope == null ? null : _organizationScope.GetCurrentOrganizationId();
        }

        private static bool SameOrganization(int? entityOrganizationId, int? currentOrganizationId)
        {
            return !entityOrganizationId.HasValue || !currentOrganizationId.HasValue || entityOrganizationId.Value == currentOrganizationId.Value;
        }

        private string BatchKey(string batchId)
        {
            var organizationId = CurrentOrganizationId();
            return (organizationId.HasValue ? organizationId.Value.ToString(CultureInfo.InvariantCulture) : "-") + ":" + (batchId ?? string.Empty).Trim();
        }

        private static void PurgeOldBatches()
        {
            if (CreateSimilarBatches.Count < 2000)
            {
                return;
            }

            var cutoff = DateTime.UtcNow.AddDays(-2);
            foreach (var stale in CreateSimilarBatches.Where(x => x.Value < cutoff).Select(x => x.Key).ToList())
            {
                DateTime ignored;
                CreateSimilarBatches.TryRemove(stale, out ignored);
            }
        }

        private static string DepartmentPath(Department department, IDictionary<int, Department> departments)
        {
            var names = new List<string>();
            var current = department;
            var guard = 0;
            while (current != null && guard++ < 8)
            {
                names.Insert(0, current.Name);
                Department parent = null;
                if (current.ParentDepartmentId.HasValue)
                {
                    departments.TryGetValue(current.ParentDepartmentId.Value, out parent);
                }

                current = parent;
            }

            return string.Join(" \u203A ", names);
        }
    }
}
