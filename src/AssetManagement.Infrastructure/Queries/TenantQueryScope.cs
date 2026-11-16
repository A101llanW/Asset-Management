using System;
using System.Data;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Security;

namespace AssetManagement.Infrastructure.Queries
{
    public sealed class TenantQueryScope
    {
        public int OrganizationId { get; private set; }

        public int? DepartmentId { get; private set; }

        public bool BypassesDepartmentScope { get; private set; }

        public bool DenyDepartmentScope { get; private set; }

        public bool IncludeClassDepartmentAssets { get; private set; }

        /// <summary>Migration 116: the user id when they see whole sections (head / deputy with the switch on); else null.</summary>
        public string SectionScopeUserId { get; private set; }

        public static TenantQueryScope Resolve(IOrganizationScopeService organizationScope, IDepartmentScopeService departmentScope)
        {
            if (organizationScope == null)
            {
                throw new InvalidOperationException("Organization scope is required for SQL queries.");
            }

            var organizationId = organizationScope.GetCurrentOrganizationId();
            if (!organizationId.HasValue)
            {
                throw new InvalidOperationException("Organization context is required for SQL queries.");
            }

            var bypassesDepartmentScope = departmentScope != null && departmentScope.BypassesDepartmentScope;
            int? departmentId = null;
            var denyDepartmentScope = false;
            if (departmentScope != null && !bypassesDepartmentScope)
            {
                departmentId = departmentScope.ScopedDepartmentId;
                denyDepartmentScope = !departmentId.HasValue;
            }

            var includeClassDepartmentAssets = departmentScope != null
                && !bypassesDepartmentScope
                && departmentScope.IncludesClassDepartmentAssets;

            var sectionScope = departmentScope as ISectionVisibilityScope;
            return new TenantQueryScope
            {
                OrganizationId = organizationId.Value,
                DepartmentId = departmentId,
                BypassesDepartmentScope = bypassesDepartmentScope,
                DenyDepartmentScope = denyDepartmentScope,
                IncludeClassDepartmentAssets = includeClassDepartmentAssets,
                SectionScopeUserId = sectionScope != null && !bypassesDepartmentScope ? sectionScope.SectionScopeUserId : null
            };
        }

        public static TenantQueryScope ForOrganizationOnly(IOrganizationScopeService organizationScope)
        {
            if (organizationScope == null)
            {
                throw new InvalidOperationException("Organization scope is required for SQL queries.");
            }

            var organizationId = organizationScope.GetCurrentOrganizationId();
            if (!organizationId.HasValue)
            {
                throw new InvalidOperationException("Organization context is required for SQL queries.");
            }

            return new TenantQueryScope
            {
                OrganizationId = organizationId.Value,
                BypassesDepartmentScope = true,
                DenyDepartmentScope = false,
                DepartmentId = null
            };
        }

        public void AddScopeParameters(IDbCommand command)
        {
            SqlQueryHelper.AddParameter(command, "@OrganizationId", OrganizationId);
            SqlQueryHelper.AddDepartmentScopeParameters(
                command,
                BypassesDepartmentScope,
                DenyDepartmentScope,
                DepartmentId,
                IncludeClassDepartmentAssets,
                SectionScopeUserId);
        }
    }
}
