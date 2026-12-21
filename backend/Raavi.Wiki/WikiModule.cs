using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Raavi.Application.Abstractions.Agents;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Calendar;
using Raavi.Application.Abstractions.Content;
using Raavi.Application.Abstractions.Integrations;
using Raavi.Application.Abstractions.Notifications;
using Raavi.Application.Abstractions.Search;
using Raavi.Application.Abstractions.Migration;
using Raavi.Application.Abstractions.Storage;
using Raavi.Infrastructure.Messaging;
using Raavi.Infrastructure.Notifications;
using Raavi.Infrastructure.Persistence;
using Raavi.Infrastructure.Storage;
using Raavi.Wiki.Application;
using Raavi.Wiki.ContentTypes;
using Raavi.Wiki.Editor;
using Raavi.Wiki.Persistence;
using Raavi.Wiki.Configuration;
using Raavi.Wiki.Security;

namespace Raavi.Wiki;

public static class WikiModule
{
    /// <summary>
    /// Wiki core: spaces, content tree, permissions, templates, activity and its outbox. Requires an
    /// <c>IPrincipalDirectory</c> and <c>ICurrentUser</c> (Identity). <paramref name="runOutboxPoller"/> only in the worker host.
    /// </summary>
    public static IServiceCollection AddWikiModule(this IServiceCollection services, IConfiguration configuration, bool runOutboxPoller = false)
    {
        Raavi.Wiki.Editor.LinkPathRewrites.Configure(configuration);
        services.AddOptions<PublicDocumentationOptions>().Bind(configuration.GetSection(PublicDocumentationOptions.Section));
        services.AddRaaviDbContext<WikiDbContext>(configuration, WikiDbContext.HistorySchema);
        services.AddRaaviOutbox<WikiDbContext>(runOutboxPoller);

        services.AddScoped<IContentProvider, PageContentProvider>();
        services.AddScoped<IContentProvider, BlogPostContentProvider>();
        services.AddScoped<IContentProvider, LiveDocContentProvider>();
        services.AddScoped<IContentProvider, FolderContentProvider>();
        services.AddScoped<ContentProviderRegistry>();
        services.AddScoped<IContentProviderRegistry>(sp => sp.GetRequiredService<ContentProviderRegistry>());

        services.AddScoped<WikiActor>();
        services.AddScoped<WikiAuthorizer>();
        services.AddScoped<IPermissionEvaluator>(sp => sp.GetRequiredService<WikiAuthorizer>());
        services.AddScoped<Raavi.Application.Abstractions.Authorization.IPublicReadAuthorizer, PublicReadAuthorizer>();
        services.AddScoped<PublicAttachmentTokenService>();
        services.AddScoped<PublicPreviewTokenService>();
        services.AddScoped<PublicDocumentationService>();
        services.AddScoped<PublicDocumentationHtmlService>();
        services.AddScoped<PublicDocumentationAdminService>();
        services.AddScoped<PublicSearchService>();
        services.AddScoped<SpaceService>();
        services.AddScoped<SpaceShortcutService>();
        services.AddScoped<BlogService>();
        services.AddScoped<UnfurlService>();
        services.AddHttpClient("unfurl").ConfigureHttpClient(c =>
        {
            c.Timeout = TimeSpan.FromSeconds(6);
            c.DefaultRequestHeaders.Add("User-Agent", "Raavi/1.0 (+unfurl)");
        });
        services.AddScoped<ShareLinkService>();
        services.AddScoped<PageService>();
        services.AddScoped<IAgentOperationHandler, Application.AgentOperations.WikiPageCreateAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, Application.AgentOperations.WikiPageUpdateAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, Application.AgentOperations.WikiPageMoveAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, Application.AgentOperations.WikiPageLabelAddAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, Application.AgentOperations.WikiPageCustomFieldsSetAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, Application.AgentOperations.WikiPageCommentAddAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, Application.AgentOperations.WikiPageAppendAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, Application.AgentOperations.WikiPagePublishAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, Application.AgentOperations.WikiPageRestrictionsSetAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, Application.AgentOperations.TaskCreateAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, Application.AgentOperations.TaskUpdateAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, Application.AgentOperations.TaskAssignAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, Application.AgentOperations.TaskTransitionAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, Application.AgentOperations.TaskCommentAddAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, Application.AgentOperations.TaskTimeLogAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, Application.AgentOperations.CalendarEventCreateAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, Application.AgentOperations.CalendarEventUpdateAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, Application.AgentOperations.CalendarEventCancelAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, Application.AgentOperations.ContentRelationshipCreateAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, Application.AgentOperations.ContentRelationshipRemoveAgentOperationHandler>();
        services.AddScoped<IAgentOperationHandler, Application.AgentOperations.ContentGovernanceUpdateAgentOperationHandler>();
        services.Replace(ServiceDescriptor.Scoped<IAgentOperationNotifier, Application.AgentOperations.WikiAgentOperationNotifier>());
        services.AddScoped<ConfluencePageImportService>();
        services.AddScoped<ConfluencePageSyncService>();
        services.AddScoped<FilePageImportService>();
        services.Configure<WebImport.WebImportOptions>(configuration.GetSection(WebImport.WebImportOptions.Section));
        WebImport.PublicWebFetcherHttpClient.Configure(services, configuration);
        services.AddScoped<WebImport.PublicWebFetcher>();
        services.AddScoped<WebImport.WebImportArticleExtractor>();
        services.AddScoped<WebImport.HtmlToRaaviDocumentConverter>();
        services.AddScoped<WebImportService>();
        services.AddScoped<KnowledgeRelationshipService>();
        services.AddScoped<KnowledgeRecordRegisterService>();
        services.AddScoped<Raavi.Application.Abstractions.Content.IKnowledgeRelationshipProjection, KnowledgeRelationshipProjection>();
        services.AddScoped<Raavi.Application.Abstractions.Integrations.ITaskJiraLinkScope, TaskJiraLinkScope>();
        services.AddScoped<Raavi.Application.Abstractions.Ai.IPageTextReader, PageTextReader>();
        services.AddScoped<Raavi.Application.Abstractions.Ai.ITaskAiContextReader, TaskAiContextReader>();
        services.AddScoped<Raavi.Application.Abstractions.Ai.IDailyBriefingContextReader, DailyBriefingContextReader>();
        services.AddScoped<Raavi.Application.Abstractions.Ai.ITaskAiWriter, TaskAiWriter>();
        services.AddScoped<Raavi.Application.Abstractions.Ai.ICalendarEventNotesReader, CalendarEventNotesReader>();
        services.AddScoped<Raavi.Application.Abstractions.Ai.IPageEditGate, PageEditGate>();
        services.AddScoped<Raavi.Application.Abstractions.Ai.ISpaceInfoReader, SpaceInfoReader>();
        services.AddScoped<Raavi.Application.Abstractions.Ai.IContentIndexSource, ContentIndexSource>();
        services.AddScoped<Raavi.Application.Abstractions.Ai.ITaskSmartSearchSource, TaskSmartSearchSource>();
        services.AddScoped<Raavi.Application.Abstractions.Ai.ITaskIndexSource, TaskIndexSource>();
        services.AddScoped<Raavi.Application.Abstractions.Ai.IViewableTaskFilter, ViewableTaskFilter>();
        services.AddScoped<Raavi.Application.Abstractions.Ai.IViewableContentFilter, ViewableContentFilter>();
        services.AddScoped<Raavi.Application.Abstractions.Ai.IDiscoveryContentFilter, DiscoveryContentFilterService>();
        services.AddScoped<DiscoveryService>();
        services.AddScoped<LabelService>();
        services.AddScoped<HeuristicLabelSuggestionProvider>();
        services.AddScoped<Raavi.Application.Abstractions.Content.ILabelSuggestionProvider>(sp => sp.GetRequiredService<HeuristicLabelSuggestionProvider>());
        services.AddScoped<Raavi.Application.Abstractions.Content.ILabelCatalog>(sp => sp.GetRequiredService<HeuristicLabelSuggestionProvider>());
        services.AddOptions<KnowledgeMaintenanceOptions>().Bind(configuration.GetSection(KnowledgeMaintenanceOptions.Section));
        services.AddScoped<KnowledgeMaintenanceService>();
        services.AddScoped<Raavi.Application.Abstractions.Content.IKnowledgeMaintenanceScanner>(sp => sp.GetRequiredService<KnowledgeMaintenanceService>());
        services.AddScoped<SpaceQualityTrendService>();
        services.AddScoped<TemplateService>();
        // Object storage: S3 when Raavi:Attachments:S3:BucketName is set, local disk otherwise.
        if (!string.IsNullOrWhiteSpace(configuration["Raavi:Attachments:S3:BucketName"]))
        {
            services.AddSingleton<IObjectStorage, S3ObjectStorage>();
        }
        else
        {
            services.AddSingleton<IObjectStorage, LocalObjectStorage>();
        }

        services.AddScoped<AttachmentService>();
        services.AddScoped<WikiSearchService>();
        services.AddScoped<WikiPageSearchIndexService>();
        services.AddScoped<AnalyticsService>();
        services.AddScoped<PageExportService>();
        services.AddScoped<EditorService>();
        services.AddScoped<PublishingService>();
        services.AddScoped<ScheduledPublishJob>();
        services.AddScoped<Raavi.Wiki.Editor.LinkPathRewriteCatalog>();
        services.AddScoped<Raavi.Application.Abstractions.Content.ILinkHrefRewriter, Raavi.Wiki.Editor.LinkHrefRewriter>();
        services.AddScoped<Raavi.Wiki.Editor.DocumentHtmlRenderer>();
        services.AddScoped<TenantPathLinkRewriteService>();
        services.AddScoped<IMigrationImportedContentLookup, MigrationImportedContentLookup>();
        services.AddScoped<IOutboxHandler, ActivityProjection>();
        services.AddScoped<Raavi.Application.Abstractions.Content.IContentImporter, ContentImporter>();
        services.AddScoped<IMigratedPageResolver, MigratedPageResolver>();
        services.AddScoped<IPageIssueMigrationPageLookup, PageIssueMigrationPageLookup>();

        // Web Push sender (optional — push is disabled when VAPID keys are not configured).
        services.AddHttpClient("webpush").ConfigureHttpClient(c =>
        {
            c.Timeout = TimeSpan.FromSeconds(15);
            c.DefaultRequestHeaders.Add("User-Agent", "Raavi/1.0 (+webpush)");
        });
        services.AddSingleton<WebPushSender>();
        services.AddSingleton<IWebPushSender>(sp => sp.GetRequiredService<WebPushSender>());

        // Comments, watching and notifications (Phase 7a). Push delivery (SignalR) is added by the API host: AddWikiRealtime().
        services.AddScoped<CommentService>();
        services.AddScoped<TaskCompletionGuards>();
        services.AddScoped<TaskWorkflowService>();
        services.AddScoped<TaskWorkflowAdminService>();
        services.AddScoped<TaskTransitionService>();
        services.AddScoped<TaskService>();
        services.AddScoped<TaskPrincipalGrantsResolver>();
        services.AddScoped<TaskPermissionService>();
        services.AddScoped<ITaskCategoryAuthorization, TaskCategoryAuthorization>();
        services.AddScoped<TaskNumberService>();
        services.AddScoped<TaskVisibilityService>();
        services.AddScoped<TaskSecurityAdminService>();
        services.AddScoped<TaskCategoryService>();
        services.AddScoped<TaskCategoryAssignmentService>();
        services.AddScoped<TaskInboxService>();
        services.AddScoped<TaskChecklistService>();
        services.AddScoped<TaskCollaborationService>();
        services.AddScoped<TaskTimeService>();
        services.AddScoped<TaskTimelineService>();
        services.AddScoped<TaskDependencyService>();
        services.AddScoped<TaskReminderService>();
        services.AddScoped<TaskRecurrenceService>();
        services.AddScoped<TaskTemplateService>();
        services.AddScoped<TaskBulkService>();
        services.AddScoped<TaskSlaSweepJob>();
        services.AddScoped<TaskExternalTodoSyncJob>();
        services.AddScoped<TaskContentLinkService>();
        services.AddScoped<TaskAllocationService>();
        services.AddScoped<TaskWorkloadService>();
        services.AddScoped<TaskAnalyticsService>();
        services.AddOptions<TaskWorkloadOptions>().Bind(configuration.GetSection(TaskWorkloadOptions.Section));
        services.AddScoped<Raavi.Application.Abstractions.Calendar.ICalendarOverlaySource, TaskCalendarOverlay>();
        services.AddOptions<TemplarCalendarOptions>().Bind(configuration.GetSection(TemplarCalendarOptions.Section));
        services.AddSingleton<ITemplarCalendarProvider, DisabledTemplarCalendarProvider>();
        services.AddOptions<OutlookCalendarOptions>().Bind(configuration.GetSection(OutlookCalendarOptions.Section));
        services.AddOptions<GoogleCalendarOptions>().Bind(configuration.GetSection(GoogleCalendarOptions.Section));
        services.AddScoped<PersonalCalendarService>();
        services.AddScoped<GoogleCalendarPushService>();
        services.AddScoped<GoogleTasksService>();
        services.AddScoped<MicrosoftTodoService>();
        services.AddScoped<TaskExternalTodoSyncService>();
        services.AddScoped<Raavi.Application.Abstractions.Calendar.ICalendarOverlaySource, OutlookCalendarOverlay>();
        services.AddScoped<Raavi.Application.Abstractions.Calendar.ICalendarOverlaySource, GoogleCalendarOverlay>();
        services.AddScoped<CalendarService>();
        services.AddScoped<SchedulingAssistant>();
        services.AddScoped<CalendarSubscriptionJob>();
        services.AddScoped<MeetingActionService>();
        services.AddScoped<CalendarReminderJob>();
        services.AddScoped<TaskReminderJob>();
        services.AddScoped<TaskRecurrenceMaterializeJob>();
        services.AddScoped<DatabaseService>();
        services.AddScoped<PageCustomFieldService>();
        services.AddScoped<RequestPlaybookService>();
        services.AddScoped<PageRequestFollowUpService>();
        services.AddScoped<CronSweep>();
        services.AddScoped<SlideService>();
        services.AddScoped<WhiteboardService>();
        services.AddScoped<WorkflowService>();
        services.AddScoped<ExportService>();
        services.AddScoped<SpaceImportService>();
        services.AddOptions<ApprovalOptions>().Bind(configuration.GetSection(ApprovalOptions.Section));
        services.AddScoped<ApprovalService>();
        services.AddScoped<IOutboxHandler, ApprovalNotifier>();
        services.AddScoped<WorkflowEngine>();
        services.AddScoped<IOutboxHandler>(sp => sp.GetRequiredService<WorkflowEngine>());
        services.AddScoped<StaleSweep>();
        services.AddScoped<SpaceQualitySnapshotSweep>();
        services.AddScoped<NotificationService>();
        services.AddScoped<InboxDispositionService>();
        services.AddScoped<PageFavoriteService>();
        services.AddScoped<PageHighlightService>();
        services.AddScoped<UserFavoritesService>();
        services.AddScoped<HomeLayoutService>();
        services.AddScoped<QuickCaptureService>();
        services.AddScoped<RecentPageService>();
        services.AddScoped<InboxViewPreferenceService>();
        services.AddScoped<TaskFilterPresetService>();
        services.AddScoped<SavedSearchService>();
        services.AddScoped<LabelKnowledgeRelationshipSync>();
        services.AddScoped<UserCollectionService>();
        services.AddScoped<IOutboxHandler, NotificationFanOut>();
        services.AddScoped<IOutboxHandler, NotificationEmailer>();

        // Real-time collaboration (Phase 6): tickets, internal persistence, revocation.
        services.AddHttpClient(Raavi.Wiki.Collaboration.CollaborationClient.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(10));
        services.AddSingleton<Raavi.Wiki.Collaboration.TicketSigner>();
        services.AddScoped<Raavi.Wiki.Collaboration.CollaborationClient>();
        services.AddScoped<Raavi.Application.Abstractions.Collaboration.ICollaborationRevocation>(sp => sp.GetRequiredService<Raavi.Wiki.Collaboration.CollaborationClient>());
        services.AddScoped<Raavi.Wiki.Collaboration.CollaborationService>();
        services.AddScoped<Raavi.Wiki.Collaboration.BoardCollaborationService>();
        services.AddScoped<IOutboxHandler, Raavi.Wiki.Api.CollaborationRevocationHandler>();
        return services;
    }
}
