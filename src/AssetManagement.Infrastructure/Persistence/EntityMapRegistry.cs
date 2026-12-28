using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AssetManagement.Domain.Common;
using AssetManagement.Domain.Entities;
using AssetManagement.Infrastructure.Identity;

namespace AssetManagement.Infrastructure.Persistence
{
    public static class EntityMapRegistry
    {
        private static readonly Dictionary<Type, EntityMap> Maps = new Dictionary<Type, EntityMap>();

        static EntityMapRegistry()
        {
            Register(typeof(Role), "Roles");
            Register(typeof(Permission));
            Register(typeof(RolePermission));
            Register(typeof(RoleTemplate));
            Register(typeof(Department));
            Register(typeof(DepartmentApprovalStage));
            Register(typeof(Supplier));
            Register(typeof(SupplierCatalogItem));
            Register(typeof(AssetCategory)); // migration 110: CreatedById, CreatedVia
            Register(typeof(AssetType)); // migration 110: CreatedById, CreatedVia
            Register(typeof(AssetSubType)); // migration 110: CreatedById, CreatedVia
            Register(typeof(AssetSubTypeLinkGroup)); // migration 114: linked items
            Register(typeof(AssetSubTypeLinkMember)); // migration 114: linked items
            Register(typeof(Asset));
            Register(typeof(AssetRequest));
            Register(typeof(AssetDocument));
            Register(typeof(AssetDocumentRequirement));
            Register(typeof(PurchaseRequest)); // RequisitionTargetKind, TargetUserId, TargetPlacement, TargetDepartmentId: migration 110
            Register(typeof(PurchaseRequestLine)); // ItemName, TargetAssetId: migration 108
            Register(typeof(PurchaseRequestGroup)); // migration 100
            Register(typeof(CatalogRequisitionFlow)); // migration 100
            Register(typeof(PurchaseApprovalAction));
            Register(typeof(PurchaseRecord));
            Register(typeof(AssetReceiving));
            Register(typeof(PurchaseOrderLine)); // migration 098 (rel1009i); ItemName: migration 108
            Register(typeof(PurchaseOrderLineReceipt)); // migration 098 (rel1009i)
            Register(typeof(AssetAssignment));
            Register(typeof(AssetTransfer));
            Register(typeof(TransferApprovalAction));
            Register(typeof(AssetReturn));
            Register(typeof(AssetCustodyEvent));
            Register(typeof(AssetMovement));
            Maps[typeof(AssetMovement)].SkipWritesWhenTableMissing = true; // migration 093
            Register(typeof(AssetMaintenanceRecord));
            Register(typeof(AssetIncident));
            Register(typeof(InsurancePolicy));
            Register(typeof(InsuranceClaim));
            Register(typeof(DepreciationRecord));
            Register(typeof(DisposalRecord));
            Register(typeof(DisposalApprovalAction));
            Register(typeof(Notification));
            Register(typeof(OutboxMessage));
            Register(typeof(AuditLog));
            Register(typeof(WebhookSubscription));
            Register(typeof(WebhookDelivery));
            Register(typeof(Organization));
            Register(typeof(OrganizationSection)); // migration 116
            Register(typeof(OrganizationLicense));
            Register(typeof(OrganizationLicenseHistory));
            Register(typeof(TemporaryCredential), "TemporaryCredentials");
            Register(typeof(ImpersonationRequest));
            Register(typeof(SystemSetting));
            Register(typeof(ApplicationUser), "Users", "Id", false);
            RegisterAssistantEntities();
        }

        private static void RegisterAssistantEntities()
        {
            Maps[typeof(TenantAssistantSettings)] = CreateMap(typeof(TenantAssistantSettings), "TenantAssistantSettings", "OrganizationId", false, true);
            Maps[typeof(AssistantConversation)] = CreateMap(typeof(AssistantConversation), "AssistantConversation", "Id", false, true);
            Maps[typeof(AssistantMessage)] = CreateMap(typeof(AssistantMessage), "AssistantMessage", "Id", true, true);
            Maps[typeof(AssistantPendingAction)] = CreateMap(typeof(AssistantPendingAction), "AssistantPendingAction", "Id", false, true);
            Maps[typeof(AssistantAuditLog)] = CreateMap(typeof(AssistantAuditLog), "AssistantAuditLog", "Id", true, true);
        }

        private static EntityMap CreateMap(Type entityType, string tableName, string primaryKey, bool primaryKeyIsIdentity, bool skipWhenMissing)
        {
            Register(entityType, tableName, primaryKey, primaryKeyIsIdentity);
            var map = Maps[entityType];
            map.SkipWritesWhenTableMissing = skipWhenMissing;
            return map;
        }

        public static EntityMap GetMap(Type entityType)
        {
            EntityMap map;
            if (!Maps.TryGetValue(entityType, out map))
            {
                throw new InvalidOperationException("No entity map registered for " + entityType.Name + ".");
            }

            return map;
        }

        public static EntityMap GetMap<T>()
        {
            return GetMap(typeof(T));
        }

        private static void Register(Type entityType, string tableName = null, string primaryKey = "Id", bool primaryKeyIsIdentity = true)
        {
            var resolvedTableName = tableName ?? entityType.Name;
            var scalarProperties = GetScalarProperties(entityType);

            var navigations = entityType.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.FlattenHierarchy)
                .Where(IsNavigationProperty)
                .Select(property => CreateNavigationBinding(entityType, property))
                .Where(binding => binding != null)
                .ToList();

            Maps[entityType] = new EntityMap
            {
                EntityType = entityType,
                TableName = resolvedTableName,
                PrimaryKey = primaryKey,
                PrimaryKeyIsIdentity = primaryKeyIsIdentity,
                ScalarProperties = scalarProperties,
                Navigations = navigations
            };
        }

        private static IList<PropertyInfo> GetScalarProperties(Type entityType)
        {
            var properties = new List<PropertyInfo>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (var current = entityType; current != null && current != typeof(object); current = current.BaseType)
            {
                foreach (var property in current.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    if (!seen.Add(property.Name) || !IsScalarProperty(property))
                    {
                        continue;
                    }

                    properties.Add(property);
                }
            }

            return properties;
        }

        private static bool IsScalarProperty(PropertyInfo property)
        {
            if (!property.CanWrite || !property.CanRead)
            {
                return false;
            }

            if (IsNavigationProperty(property))
            {
                return false;
            }

            return IsScalarType(property.PropertyType);
        }

        private static bool IsNavigationProperty(PropertyInfo property)
        {
            if (property.Name == "FullName")
            {
                return false;
            }

            var propertyType = property.PropertyType;
            if (propertyType == typeof(string) || propertyType == typeof(byte[]))
            {
                return false;
            }

            if (typeof(IEnumerable).IsAssignableFrom(propertyType) && propertyType != typeof(string))
            {
                return true;
            }

            return propertyType.IsClass;
        }

        private static bool IsScalarType(Type type)
        {
            var underlying = Nullable.GetUnderlyingType(type) ?? type;
            return underlying.IsPrimitive
                || underlying.IsEnum
                || underlying == typeof(string)
                || underlying == typeof(decimal)
                || underlying == typeof(DateTime)
                || underlying == typeof(byte[]);
        }

        private static NavigationBinding CreateNavigationBinding(Type entityType, PropertyInfo navigationProperty)
        {
            if (typeof(IEnumerable).IsAssignableFrom(navigationProperty.PropertyType))
            {
                return null;
            }

            var foreignKeyName = navigationProperty.Name + "Id";
            var foreignKeyProperty = entityType.GetProperty(foreignKeyName);
            if (foreignKeyProperty == null)
            {
                return null;
            }

            return new NavigationBinding
            {
                NavigationProperty = navigationProperty,
                ForeignKeyProperty = foreignKeyName,
                RelatedEntityType = navigationProperty.PropertyType
            };
        }
    }
}
