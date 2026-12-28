using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Platform;
using AssetManagement.Application.Contracts.Queries;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.Contracts.Organizations;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.Services;
using AssetManagement.Web.Core.Security;
using AssetManagement.Web.Services;
using AssetManagement.Application.Services.Platform;
using AssetManagement.Application.Services.Organizations;
using AssetManagement.Infrastructure.Identity;
using AssetManagement.Infrastructure.Persistence;
using AssetManagement.Infrastructure.Queries;
using AssetManagement.Infrastructure.Repositories;
using AssetManagement.Infrastructure.Security;
using AssetManagement.Infrastructure.Services;
using AssetManagement.Web.Core.Services;
using Microsoft.Extensions.DependencyInjection;

namespace AssetManagement.Web.Core.DependencyInjection
{
    public static class AssetManagementServiceCollectionExtensions
    {
        public static IServiceCollection AddAssetManagementApplicationServices(this IServiceCollection services)
        {
            services.AddScoped<ISqlConnectionFactory, ConfigurationSqlConnectionFactory>();
            services.AddScoped<IUnitOfWork, UnitOfWork>();
            services.AddScoped<IUnitOfWorkEnlistment>(sp => (IUnitOfWorkEnlistment)sp.GetRequiredService<IUnitOfWork>());
            services.AddScoped<IAssetScanLookupRepository, AssetScanLookupRepository>();
            services.AddScoped<IAssetPhotoRepository, AssetPhotoRepository>();
            services.AddScoped<IAssetPhotoService, AssetPhotoService>();
            services.AddScoped<ICurrentUserContext, HttpCurrentUserContext>();
            services.AddScoped<IAuditWriter, AuditWriter>();
            services.AddScoped<IOutboxWriter, OutboxWriter>();
            services.AddScoped<IOutboxDispatcher, OutboxDispatcher>();
            services.AddScoped<IAuthorizationService, AuthorizationService>();
            services.AddScoped<IDepartmentScopeService, DepartmentScopeService>();
            services.AddScoped<IOrganizationScopeService, OrganizationScopeService>();
            services.AddScoped<IOrganizationService, OrganizationService>();
            services.AddScoped<ISchoolOrganizationBootstrapService, SchoolOrganizationBootstrapService>();
            services.AddScoped<IOrganizationPurgeService, OrganizationPurgeService>();
            services.AddScoped<DatabaseConsoleService>();
            services.AddScoped<IOrganizationLicenseService, OrganizationLicenseService>();
            services.AddScoped<IOrganizationLicenseQueryRepository, OrganizationLicenseQueryRepository>();
            services.AddScoped<IAssetQueryService, AssetQueryService>();
            services.AddScoped<IAssetRoomGroupQueryService, AssetRoomGroupQueryService>();
            services.AddScoped<INotificationQueryService, NotificationQueryService>();
            services.AddScoped<INotificationScheduleQueryService, NotificationScheduleQueryService>();
            services.AddScoped<IDashboardQueryService, DashboardQueryService>();
            services.AddScoped<IDepartmentKindCountQuery, DepartmentKindCountQuery>();
            services.AddScoped<ISearchQueryService, SearchQueryService>();
            services.AddScoped<IPendingApprovalQueryRepository, PendingApprovalQueryRepository>();
            services.AddScoped<IReferenceDataCache, ReferenceDataCache>();
            services.AddScoped<IUserAccountQueryRepository, UserAccountQueryRepository>();
            services.AddScoped<IOperationsQueryRepository, OperationsQueryRepository>();
            services.AddScoped<IAssetTagSequenceStore, AssetTagSequenceStore>();
            services.AddScoped<IAssetTagRenameStore, AssetTagRenameStore>();
            services.AddScoped<ILabelPrintBatchStore, LabelPrintBatchStore>();
            services.AddScoped<IHelpVideoStore, HelpVideoStore>();
            services.AddSingleton<ILabelPrintDispatcher, AssetManagement.Application.Services.LabelPrint.ClientBrowserPrintDispatcher>();
            services.AddScoped<ILabelPrintLogService, LabelPrintLogService>();
            services.AddScoped<ILabelPrintReportStore, LabelPrintReportStore>();
            services.AddScoped<ILabelPrintReportService, AssetManagement.Application.Services.LabelPrintReportService>();
            services.AddScoped<IApprovalReminderSentLogStore, ApprovalReminderSentLogStore>();
            services.AddScoped<IApprovalReminderSource, ApprovalReminderSource>();
            services.AddScoped<IApprovalReminderService>(sp => new AssetManagement.Application.Services.Approvals.ApprovalReminderService(
                sp.GetRequiredService<IApprovalReminderSource>(),
                sp.GetRequiredService<IApprovalReminderSentLogStore>(),
                sp.GetRequiredService<IEmailService>(),
                null,
                sp.GetRequiredService<IExternalBaseUrlResolver>().GetConfiguredBaseUrl()));
            services.AddScoped<ICatalogQueryRepository, CatalogQueryRepository>();
            services.AddScoped<IAuditLogQueryRepository, AuditLogQueryRepository>();
            services.AddScoped<IAssetMovementQueryRepository, AssetMovementQueryRepository>();
            services.AddScoped<IPlatformUsageQueryRepository, PlatformUsageQueryRepository>();
            services.AddScoped<IPlatformUsageService, PlatformUsageService>();
            services.AddScoped<IUserAccountService, MembershipService>();
            services.AddScoped<IUserInvitationService, UserInvitationService>();
            services.AddScoped<IAccountSecurityService, AccountSecurityService>();
            services.AddScoped<IAuthFlowRateLimiter, AuthFlowRateLimiterService>();
            services.AddScoped<IDistributedRateLimiter, SqlDistributedRateLimiter>();
            services.AddScoped<IEmailService, EmailService>();
            services.AddSingleton<ISecretProtector, EncryptionHelperSecretProtector>();
            services.AddScoped<IOrganizationSmtpSettingsStore, OrganizationSmtpSettingsRepository>();
            services.AddScoped<ISmtpSettingsResolver, OrganizationSmtpSettingsResolver>();
            services.AddScoped<IPlatformSettingsService, PlatformSettingsService>();
            services.AddScoped<ISecurityLogQueryRepository, SecurityLogQueryRepository>();
            services.AddScoped<ISecurityLogService, SecurityLogService>();
            services.AddScoped<IModulePermissionService, ModulePermissionService>();
            services.AddScoped<ISecurityReportExportService, SecurityReportExportService>();
            services.AddScoped<IAssetStockService, AssetStockService>();
            services.AddScoped<IAssetSubTypeService, AssetSubTypeService>();
            services.AddScoped<IAssetSubTypeLinkAvailability, AssetSubTypeLinkAvailability>();
            services.AddScoped<IAssetSubTypeLinkService, AssetSubTypeLinkService>();
            services.AddScoped<IAssetClassificationCreateService, AssetClassificationCreateService>();
            services.AddScoped<AssetSubTypeResolver>();
            services.AddScoped<IAssetService, AssetService>();
            services.AddScoped<ISearchService, SearchService>();
            services.AddScoped<IAssetBulkService, AssetBulkService>();
            services.AddScoped<IAssetImportService, AssetImportService>();
            services.AddScoped<ICustodianService, CustodianService>();
            services.AddScoped<IAssetRequestService, AssetRequestService>();
            services.AddScoped<IRoleService, RoleService>();
            services.AddScoped<IRoleTemplateService, RoleTemplateService>();
            services.AddScoped<IPermissionService, PermissionService>();
            services.AddScoped<IDepartmentService, DepartmentService>();
            services.AddScoped<IOrganizationSectionService, OrganizationSectionService>();
            services.AddScoped<ISupplierService, SupplierService>();
            services.AddScoped<ISupplierCatalogService, SupplierCatalogService>();
            services.AddScoped<IAssignmentService, AssignmentService>();
            services.AddScoped<ITransferService, TransferService>();
            services.AddScoped<IReturnService, ReturnService>();
            services.AddScoped<IMaintenanceService, MaintenanceService>();
            services.AddScoped<IIncidentService, IncidentService>();
            services.AddScoped<IClaimService, ClaimService>();
            services.AddScoped<IPurchaseService, PurchaseService>();
            services.AddScoped<IReceivingService, ReceivingService>();
            services.AddScoped<IPurchaseRequestService, PurchaseRequestService>();
            services.AddScoped<ICatalogRequisitionFlowService, CatalogRequisitionFlowService>();
            services.AddScoped<IAuditLogService, AuditLogService>();
            services.AddScoped<IAssetMovementService, AssetMovementService>();
            services.AddScoped<IReportService, ReportService>();
            services.AddScoped<IMetricsService, MetricsService>();
            services.AddScoped<IPendingApprovalQueryService, PendingApprovalQueryService>();
            services.AddScoped<INotificationService, NotificationService>();
            services.AddScoped<IUserLifecycleStore, UserLifecycleRepository>();
            services.AddScoped<IUserService, UserService>();
            services.AddScoped<IApprovalWorkflowService, ApprovalWorkflowService>();
            services.AddScoped<IApprovalWorkflowEngine, ApprovalWorkflowEngine>();
            services.AddScoped<IAssetWorkflowGuard, AssetWorkflowGuard>();
            services.AddScoped<ISegregationOfDutiesService, SegregationOfDutiesService>();
            services.AddScoped<IInsurancePolicyService, InsurancePolicyService>();
            services.AddScoped<IWebhookService, WebhookService>();

            services.AddAttachmentStorageServices();
            services.AddScoped<IExternalBaseUrlResolver, ExternalBaseUrlResolver>();
            services.AddScoped<TenantRoleAccessGuard>();
            services.AddScoped<IAssetManagementAuthCookieIssuer, AssetManagementAuthCookieIssuer>();

            return services;
        }
    }
}