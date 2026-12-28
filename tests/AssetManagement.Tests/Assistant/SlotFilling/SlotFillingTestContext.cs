using System;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Assistant;
using AssetManagement.Application.Contracts.Queries;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Services;
using AssetManagement.Application.Services.Assistant.SlotFilling;
using AssetManagement.Application.ViewModels;
using AssetManagement.Domain.Entities;
using AssetManagement.Domain.Enums;
using AssetManagement.Tests.Helpers;

namespace AssetManagement.Tests.Assistant.SlotFilling
{
    internal sealed class SlotFillingTestContext
    {
        public SlotFillingTestContext(
            FakeUnitOfWork unitOfWork = null,
            IDepartmentScopeService departmentScope = null,
            FakeAuthorizationService authorization = null)
        {
            UnitOfWork = unitOfWork ?? new FakeUnitOfWork();
            OrganizationScope = new FakeOrganizationScopeService(1);
            DepartmentScope = departmentScope ?? new PermissiveDepartmentScopeService();
            Authorization = authorization ?? new FakeAuthorizationService("Departments.Create", "Assets.Create");
            ReferenceCache = new FakeReferenceDataCache();
            UserService = new FakeUserService();
            Context = AssistantExecutionContext.FromServer(
                "user-a",
                1,
                null,
                true,
                false,
                false,
                "corr-1",
                false,
                null,
                DateTime.UtcNow,
                "test");
            DepartmentService = new DepartmentService(
                UnitOfWork,
                DepartmentScope,
                ReferenceCache,
                OrganizationScope,
                currentUser: new FakeCurrentUserContext(Context.UserId),
                authorizationService: Authorization);
            AssetService = TestServiceFactory.CreateAssetService(UnitOfWork, DepartmentScope, UserService);
            SchemaRegistry = new ToolSlotSchemaRegistry();
            Store = new InMemoryAssistantSlotStateStore();
            RebuildServices();
            ConversationId = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        }

        public FakeUnitOfWork UnitOfWork { get; private set; }

        public FakeOrganizationScopeService OrganizationScope { get; private set; }

        public IDepartmentScopeService DepartmentScope { get; internal set; }

        public FakeAuthorizationService Authorization { get; internal set; }

        public IReferenceDataCache ReferenceCache { get; internal set; }

        public FakeUserService UserService { get; private set; }

        public IDepartmentService DepartmentService { get; internal set; }

        public IAssetService AssetService { get; private set; }

        public ToolSlotSchemaRegistry SchemaRegistry { get; private set; }

        public InMemoryAssistantSlotStateStore Store { get; private set; }

        public SlotLookupResolvers Resolvers { get; private set; }

        public AssistantExecutionPlanService PlanService { get; private set; }

        public IAssistantSlotFillingEngine Engine { get; private set; }

        public AssistantExecutionContext Context { get; private set; }

        public Guid ConversationId { get; private set; }

        public void RebuildServices()
        {
            Resolvers = new SlotLookupResolvers(
                DepartmentService,
                UserService,
                ReferenceCache,
                UnitOfWork,
                OrganizationScope);
            var departmentExecutor = new DepartmentCreatePlanExecutor(DepartmentService, DepartmentScope, OrganizationScope, UnitOfWork, Resolvers);
            var assetExecutor = new AssetCreatePlanExecutor(AssetService, DepartmentScope, DepartmentService, UnitOfWork, Resolvers);
            PlanService = new AssistantExecutionPlanService(
                Authorization,
                DepartmentService,
                DepartmentScope,
                UnitOfWork,
                Resolvers,
                departmentExecutor,
                assetExecutor,
                SchemaRegistry);
            Engine = new AssistantSlotFillingEngine(Store, SchemaRegistry, PlanService, Resolvers, Authorization, UnitOfWork);
        }

        public static SlotFillingTestContext CreateStandardDepartmentFixture()
        {
            var ctx = new SlotFillingTestContext();
            ctx.UnitOfWork.Seed(new Department
            {
                Id = 5,
                OrganizationId = 1,
                Name = "Facilities",
                Code = "FAC",
                IsActive = true,
                DepartmentKind = DepartmentKind.Administrative
            });
            ctx.UnitOfWork.Seed(new Department
            {
                Id = 6,
                OrganizationId = 1,
                Name = "Facilities East",
                Code = "FACEAST",
                IsActive = true,
                DepartmentKind = DepartmentKind.Administrative
            });
            ctx.UnitOfWork.Seed(new Department
            {
                Id = 9,
                OrganizationId = 1,
                Name = "Art room",
                Code = "ART",
                AssetTagPrefix = "ENT-ART",
                IsActive = true,
                DepartmentKind = DepartmentKind.Room
            });
            return ctx;
        }

        public AssistantSlotState FillDepartmentRoomsState(int count, string unitKind, string parentId, params string[][] itemFields)
        {
            var state = new AssistantSlotState
            {
                ConversationId = ConversationId,
                OrganizationId = 1,
                UserId = Context.UserId,
                ToolName = AssistantSlotToolNames.DepartmentCreateUnits,
                ItemCount = count,
                Status = AssistantSlotFillStatus.Collecting
            };
            state.SharedValues["ItemCount"] = count.ToString();
            state.SharedValues["UnitKind"] = unitKind;
            state.SharedValues["IndependentRoom"] = "false";
            if (!string.IsNullOrWhiteSpace(parentId))
            {
                state.SharedValues["ParentDepartment"] = parentId;
                state.SharedValues["ParentDepartmentLabel"] = "Facilities";
            }
            for (var i = 0; i < count; i++)
            {
                AssistantSlotValueParser.EnsureItemRows(state, i + 1);
                if (itemFields != null && i < itemFields.Length)
                {
                    foreach (var pair in itemFields[i])
                    {
                        var idx = pair.IndexOf('=');
                        if (idx > 0)
                        {
                            state.ItemValues[i][pair.Substring(0, idx)] = pair.Substring(idx + 1);
                        }
                    }
                }
            }

            return state;
        }
    }

    internal sealed class FakeAuthorizationService : IAuthorizationService
    {
        private readonly HashSet<string> _permissions;

        public FakeAuthorizationService(params string[] permissions)
        {
            _permissions = new HashSet<string>(permissions ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        }

        public bool HasPermission(string userId, string permissionCode)
        {
            return _permissions.Contains(permissionCode);
        }
    }

    internal sealed class RestrictedDepartmentScopeService : IDepartmentScopeService
    {
        private readonly int _allowedId;

        public RestrictedDepartmentScopeService(int allowedId)
        {
            _allowedId = allowedId;
        }

        public bool BypassesDepartmentScope => false;

        public bool IncludesClassDepartmentAssets => false;

        public int? ScopedDepartmentId => _allowedId;

        public IQueryable<Asset> ApplyAssetScope(IQueryable<Asset> query) => query;

        public IQueryable<Department> ApplyDepartmentScope(IQueryable<Department> query) => query;

        public void EnsureCanAccessAsset(Asset asset)
        {
            if (asset != null && asset.DepartmentId.HasValue)
            {
                EnsureCanAccessDepartmentId(asset.DepartmentId.Value);
            }
        }

        public void EnsureCanAccessDepartment(Department department)
        {
            if (department == null)
            {
                return;
            }

            EnsureCanAccessDepartmentId(department.Id);
        }

        public void EnsureCanAccessDepartmentId(int departmentId)
        {
            if (departmentId != _allowedId)
            {
                throw new BusinessException("Department is outside your scope.");
            }
        }

        public void EnsureCanCreateForRequisitionTarget(Department department)
        {
        }

        public int CountVisibleDepartments(bool activeOnly = true) => 1;
    }

    internal sealed class RollbackCapturingUnitOfWork : IUnitOfWork
    {
        private readonly FakeUnitOfWork _inner;

        public RollbackCapturingUnitOfWork(FakeUnitOfWork inner)
        {
            _inner = inner;
        }

        public int DepartmentsRemovedOnRollback { get; private set; }

        public IRepository<T> Repository<T>() where T : class, new() => _inner.Repository<T>();

        public IEntityWriter<T> Writer<T>() where T : class, new() => _inner.Writer<T>();

        public int SaveChanges() => _inner.SaveChanges();

        public void BeginTransaction() => _inner.BeginTransaction();

        public void Commit() => _inner.Commit();

        public void Rollback() => _inner.Rollback();

        public void ExecuteInTransaction(Action action)
        {
            var before = new HashSet<int>(_inner.Repository<Department>().GetAll().Select(x => x.Id));
            try
            {
                action();
            }
            catch
            {
                foreach (var added in _inner.Repository<Department>().GetAll().Where(x => !before.Contains(x.Id)).ToList())
                {
                    _inner.Repository<Department>().Remove(added);
                    DepartmentsRemovedOnRollback++;
                }

                throw;
            }
        }

        public void TrackAdd(object entity) => _inner.TrackAdd(entity);

        public void PersistConditionalApprovalUpdate(object entity, int expectedStage) => _inner.PersistConditionalApprovalUpdate(entity, expectedStage);

        public int GetRemainingPurchaseQuantity(int purchaseRecordId) => _inner.GetRemainingPurchaseQuantity(purchaseRecordId);

        public void ClearTracking() => _inner.ClearTracking();

        public void Dispose() => _inner.Dispose();
    }
}