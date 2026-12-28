using System.Reflection;
using System.Web.Mvc;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Contracts.Platform;
using AssetManagement.Application.Contracts.Security;
using AssetManagement.Application.Contracts.Organizations;
using AssetManagement.Application.Contracts.Queries;
using AssetManagement.Application.Helpers;
using AssetManagement.Application.Services;
using AssetManagement.Application.Services.Platform;
using AssetManagement.Application.Services.Organizations;
using AssetManagement.Infrastructure.Identity;
using AssetManagement.Infrastructure.Persistence;
using AssetManagement.Infrastructure.Queries;
using AssetManagement.Infrastructure.Repositories;
using AssetManagement.Infrastructure.Security;
using AssetManagement.Infrastructure.Services;
using AssetManagement.Web.Services;
using Autofac;
using Autofac.Integration.Mvc;

namespace AssetManagement.Web.App_Start
{
    public static class AutofacConfig
    {
        public static void Register()
        {
            var builder = new ContainerBuilder();
            builder.RegisterControllers(Assembly.GetExecutingAssembly());

            // Dashboard/Reports depreciation refresh runs off the request path (see DepreciationCalculator).
            DepreciationCalculator.BackgroundOrganizationRefresh = (organizationId, asOfUtc) =>
                DepreciationRefreshRunner.Run(new SqlConnectionFactory(), organizationId, asOfUtc);

            builder.RegisterType<SqlConnectionFactory>().As<ISqlConnectionFactory>().InstancePerHttpRequest();
            builder.RegisterType<UnitOfWork>().As<IUnitOfWork>().As<IUnitOfWorkEnlistment>().InstancePerHttpRequest();
            builder.RegisterType<AssetScanLookupRepository>().As<IAssetScanLookupRepository>().InstancePerHttpRequest();
            // 2026-12-08 asset photo column: company-scoped list photos (AssetPhotosController).
            builder.RegisterType<AssetPhotoRepository>().As<IAssetPhotoRepository>().InstancePerHttpRequest();
            builder.RegisterType<AssetPhotoService>().As<IAssetPhotoService>().InstancePerHttpRequest();
            builder.RegisterType<HttpCurrentUserContext>().As<ICurrentUserContext>().InstancePerHttpRequest();
            builder.RegisterType<AuditWriter>().As<IAuditWriter>().InstancePerHttpRequest();
            builder.RegisterType<OutboxWriter>().As<IOutboxWriter>().InstancePerHttpRequest();
            builder.RegisterType<OutboxDispatcher>().As<IOutboxDispatcher>().InstancePerHttpRequest();
            builder.RegisterType<AuthorizationService>().As<IAuthorizationService>().InstancePerHttpRequest();
            builder.RegisterType<DepartmentScopeService>().As<IDepartmentScopeService>().InstancePerHttpRequest();
            builder.RegisterType<OrganizationScopeService>().As<IOrganizationScopeService>().InstancePerHttpRequest();
            builder.RegisterType<OrganizationService>().As<IOrganizationService>().InstancePerHttpRequest();
            builder.RegisterType<SchoolOrganizationBootstrapService>().As<ISchoolOrganizationBootstrapService>().InstancePerHttpRequest();
            builder.RegisterType<OrganizationPurgeService>().As<IOrganizationPurgeService>().InstancePerHttpRequest();
            builder.RegisterType<DatabaseConsoleService>().InstancePerHttpRequest();
            builder.RegisterType<OrganizationLicenseService>().As<IOrganizationLicenseService>().InstancePerHttpRequest();
            builder.RegisterType<OrganizationLicenseQueryRepository>().As<IOrganizationLicenseQueryRepository>().InstancePerHttpRequest();
            builder.RegisterType<AssetQueryService>().As<IAssetQueryService>().InstancePerHttpRequest();
            builder.RegisterType<AssetRoomGroupQueryService>().As<IAssetRoomGroupQueryService>().InstancePerHttpRequest();
            builder.RegisterType<NotificationQueryService>().As<INotificationQueryService>().InstancePerHttpRequest();
            builder.RegisterType<NotificationScheduleQueryService>().As<INotificationScheduleQueryService>().InstancePerHttpRequest();
            builder.RegisterType<DashboardQueryService>().As<IDashboardQueryService>().InstancePerHttpRequest();
            builder.RegisterType<DepartmentKindCountQuery>().As<IDepartmentKindCountQuery>().InstancePerHttpRequest();
            builder.RegisterType<SearchQueryService>().As<ISearchQueryService>().InstancePerHttpRequest();
            builder.RegisterType<PendingApprovalQueryRepository>().As<IPendingApprovalQueryRepository>().InstancePerHttpRequest();
            builder.RegisterType<ReferenceDataCache>().As<IReferenceDataCache>().InstancePerHttpRequest();
            builder.RegisterType<UserAccountQueryRepository>().As<IUserAccountQueryRepository>().InstancePerHttpRequest();
            builder.RegisterType<OperationsQueryRepository>().As<IOperationsQueryRepository>().InstancePerHttpRequest();
            builder.RegisterType<AssetTagSequenceStore>().As<IAssetTagSequenceStore>().InstancePerHttpRequest();
            builder.RegisterType<AssetTagRenameStore>().As<IAssetTagRenameStore>().InstancePerHttpRequest();
            builder.RegisterType<AssetTagReplaceStore>().As<IAssetTagReplaceStore>().InstancePerHttpRequest();
            builder.RegisterType<AssetTagHistoryStore>().As<IAssetTagHistoryStore>().InstancePerHttpRequest();
            builder.RegisterType<FeedbackStore>().As<IFeedbackStore>().InstancePerHttpRequest();
            // rel1022a: label print log. The dispatcher never contacts a printer (the browser prints via Zebra Browser Print).
            builder.RegisterType<LabelPrintBatchStore>().As<ILabelPrintBatchStore>().InstancePerHttpRequest();
            builder.RegisterType<HelpVideoStore>().As<IHelpVideoStore>().InstancePerHttpRequest();
            builder.RegisterType<AssetManagement.Application.Services.LabelPrint.ClientBrowserPrintDispatcher>().As<ILabelPrintDispatcher>().SingleInstance();
            builder.RegisterType<LabelPrintLogService>().As<ILabelPrintLogService>().InstancePerHttpRequest();
            builder.RegisterType<LabelPrintReportStore>().As<ILabelPrintReportStore>().InstancePerHttpRequest();
            builder.RegisterType<AssetManagement.Application.Services.LabelPrintReportService>().As<ILabelPrintReportService>().InstancePerHttpRequest();
            builder.RegisterType<ApprovalReminderSentLogStore>().As<IApprovalReminderSentLogStore>().InstancePerHttpRequest();
            builder.RegisterType<ApprovalReminderSource>().As<IApprovalReminderSource>().InstancePerHttpRequest();
            builder.Register(c => new AssetManagement.Application.Services.Approvals.ApprovalReminderService(
                c.Resolve<IApprovalReminderSource>(),
                c.Resolve<IApprovalReminderSentLogStore>(),
                c.Resolve<IEmailService>(),
                null,
                AssetManagement.Web.Helpers.ExternalUrlHelper.GetConfiguredBaseUrl())).As<IApprovalReminderService>().InstancePerHttpRequest();
            builder.RegisterType<CatalogQueryRepository>().As<ICatalogQueryRepository>().InstancePerHttpRequest();
            builder.RegisterType<AuditLogQueryRepository>().As<IAuditLogQueryRepository>().InstancePerHttpRequest();
            builder.RegisterType<AssetMovementQueryRepository>().As<IAssetMovementQueryRepository>().InstancePerHttpRequest();
            builder.RegisterType<PlatformUsageQueryRepository>().As<IPlatformUsageQueryRepository>().InstancePerHttpRequest();
            builder.RegisterType<PlatformUsageService>().As<IPlatformUsageService>().InstancePerHttpRequest();
            builder.RegisterType<MembershipService>().As<IUserAccountService>().InstancePerHttpRequest();
            builder.RegisterType<UserInvitationService>().As<IUserInvitationService>().InstancePerHttpRequest();
            builder.RegisterType<AccountSecurityService>().As<IAccountSecurityService>().InstancePerHttpRequest();
            builder.RegisterType<AuthFlowRateLimiterService>().As<IAuthFlowRateLimiter>().InstancePerHttpRequest();
            builder.RegisterType<SqlDistributedRateLimiter>().As<IDistributedRateLimiter>().InstancePerHttpRequest();
            builder.RegisterType<EmailService>().As<IEmailService>().InstancePerHttpRequest();
            // Per-company SMTP (094): EmailService.ForOrganization resolves through these; password via EncryptionHelper v2.
            builder.RegisterType<AssetManagement.Infrastructure.Security.EncryptionHelperSecretProtector>().As<ISecretProtector>().SingleInstance();
            builder.RegisterType<OrganizationSmtpSettingsRepository>().As<IOrganizationSmtpSettingsStore>().InstancePerHttpRequest();
            builder.RegisterType<OrganizationSmtpSettingsResolver>().As<ISmtpSettingsResolver>().InstancePerHttpRequest();
            builder.RegisterType<PlatformSettingsService>().As<IPlatformSettingsService>().InstancePerHttpRequest();
            builder.RegisterType<SecurityLogQueryRepository>().As<ISecurityLogQueryRepository>().InstancePerHttpRequest();
            builder.RegisterType<SecurityLogService>().As<ISecurityLogService>().InstancePerHttpRequest();
            builder.RegisterType<ModulePermissionService>().As<IModulePermissionService>().InstancePerHttpRequest();
            builder.RegisterType<SecurityReportExportService>().As<ISecurityReportExportService>().InstancePerHttpRequest();

            builder.RegisterType<AssetStockService>().As<IAssetStockService>().InstancePerHttpRequest();
            builder.RegisterType<AssetSubTypeService>().As<IAssetSubTypeService>().InstancePerHttpRequest();
            // Migration 114: linked items (sub-types of one type counted together). Availability probes the tables.
            builder.RegisterType<AssetSubTypeLinkAvailability>().As<IAssetSubTypeLinkAvailability>().InstancePerHttpRequest();
            builder.RegisterType<AssetSubTypeLinkService>().As<IAssetSubTypeLinkService>().InstancePerHttpRequest();
            builder.RegisterType<AssetClassificationCreateService>().As<IAssetClassificationCreateService>().InstancePerHttpRequest();
            builder.RegisterType<AssetSubTypeResolver>().InstancePerHttpRequest();
            builder.RegisterType<AssetService>().As<IAssetService>().InstancePerHttpRequest();
            builder.RegisterType<SearchService>().As<ISearchService>().InstancePerHttpRequest();
            builder.RegisterType<AssetBulkService>().As<IAssetBulkService>().InstancePerHttpRequest();
            builder.RegisterType<AssetImportService>().As<IAssetImportService>().InstancePerHttpRequest();
            builder.RegisterType<CustodianService>().As<ICustodianService>().InstancePerHttpRequest();
            builder.RegisterType<AssetRequestService>().As<IAssetRequestService>().InstancePerHttpRequest();
            builder.RegisterType<RoleService>().As<IRoleService>().InstancePerHttpRequest();
            builder.RegisterType<RoleTemplateService>().As<IRoleTemplateService>().InstancePerHttpRequest();
            builder.RegisterType<PermissionService>().As<IPermissionService>().InstancePerHttpRequest();
            builder.RegisterType<DepartmentService>().As<IDepartmentService>().InstancePerHttpRequest();
            builder.RegisterType<OrganizationSectionService>().As<IOrganizationSectionService>().InstancePerHttpRequest(); // migration 116
            builder.RegisterType<SupplierService>().As<ISupplierService>().InstancePerHttpRequest();
            builder.RegisterType<SupplierCatalogService>().As<ISupplierCatalogService>().InstancePerHttpRequest();
            builder.RegisterType<AssignmentService>().As<IAssignmentService>().InstancePerHttpRequest();
            builder.RegisterType<TransferService>().As<ITransferService>().InstancePerHttpRequest();
            builder.RegisterType<ReturnService>().As<IReturnService>().InstancePerHttpRequest();
            builder.RegisterType<MaintenanceService>().As<IMaintenanceService>().InstancePerHttpRequest();
            builder.RegisterType<IncidentService>().As<IIncidentService>().InstancePerHttpRequest();
            builder.RegisterType<ClaimService>().As<IClaimService>().InstancePerHttpRequest();
            builder.RegisterType<PurchaseService>().As<IPurchaseService>().InstancePerHttpRequest();
            builder.RegisterType<ReceivingService>().As<IReceivingService>().InstancePerHttpRequest();
            builder.RegisterType<PurchaseRequestService>().As<IPurchaseRequestService>().InstancePerHttpRequest();
            builder.RegisterType<CatalogRequisitionFlowService>().As<ICatalogRequisitionFlowService>().InstancePerHttpRequest();
            builder.RegisterType<AuditLogService>().As<IAuditLogService>().InstancePerHttpRequest();
            builder.RegisterType<AssetMovementService>().As<IAssetMovementService>().InstancePerHttpRequest();
            builder.RegisterType<ReportService>().As<IReportService>().InstancePerHttpRequest();
            builder.RegisterType<MetricsService>().As<IMetricsService>().InstancePerHttpRequest();
            builder.RegisterType<PendingApprovalQueryService>().As<IPendingApprovalQueryService>().InstancePerHttpRequest();
            builder.RegisterType<NotificationService>().As<INotificationService>().InstancePerHttpRequest();
            builder.RegisterType<AssetManagement.Infrastructure.Identity.UserLifecycleRepository>().As<IUserLifecycleStore>().InstancePerHttpRequest();
            builder.RegisterType<UserService>().As<IUserService>().InstancePerHttpRequest();
            builder.RegisterType<ApprovalWorkflowService>().As<IApprovalWorkflowService>().InstancePerHttpRequest();
            builder.RegisterType<ApprovalWorkflowEngine>().As<IApprovalWorkflowEngine>().InstancePerHttpRequest();
            builder.RegisterType<AssetWorkflowGuard>().As<IAssetWorkflowGuard>().InstancePerHttpRequest();
            builder.RegisterType<SegregationOfDutiesService>().As<ISegregationOfDutiesService>().InstancePerHttpRequest();
            builder.RegisterType<InsurancePolicyService>().As<IInsurancePolicyService>().InstancePerHttpRequest();
            builder.RegisterType<WebhookService>().As<IWebhookService>().InstancePerHttpRequest();
            AttachmentStorageRegistration.Register(builder);

            var container = builder.Build();
            DependencyResolver.SetResolver(new AutofacDependencyResolver(container));
        }
    }
}
