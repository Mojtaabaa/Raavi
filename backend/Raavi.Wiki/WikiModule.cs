using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Raavi.Application.Abstractions.Authorization;
using Raavi.Application.Abstractions.Calendar;
using Raavi.Application.Abstractions.Content;
using Raavi.Application.Abstractions.Notifications;
using Raavi.Application.Abstractions.Search;
using Raavi.Application.Abstractions.Storage;
using Raavi.Infrastructure.Messaging;
using Raavi.Infrastructure.Notifications;
using Raavi.Infrastructure.Persistence;
using Raavi.Infrastructure.Storage;
using Raavi.Wiki.Application;
using Raavi.Wiki.ContentTypes;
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
        services.AddScoped<PageService>();
        services.AddScoped<ConfluencePageImportService>();
        services.AddScoped<KnowledgeRelationshipService>();
        services.AddScoped<Raavi.Application.Abstractions.Content.IKnowledgeRelationshipProjection, KnowledgeRelationshipProjection>();
        services.AddScoped<Raavi.Application.Abstractions.Integrations.ITaskJiraLinkScope, TaskJiraLinkScope>();
        services.AddScoped<Raavi.Application.Abstractions.Ai.IPageTextReader, PageTextReader>();
        services.AddScoped<Raavi.Application.Abstractions.Ai.ITaskAiContextReader, TaskAiContextReader>();
        services.AddScoped<Raavi.Application.Abstractions.Ai.ITaskAiWriter, TaskAiWriter>();
        services.AddScoped<Raavi.Application.Abstractions.Ai.ICalendarEventNotesReader, CalendarEventNotesReader>();
        services.AddScoped<Raavi.Application.Abstractions.Ai.IPageEditGate, PageEditGate>();
        services.AddScoped<Raavi.Application.Abstractions.Ai.ISpaceInfoReader, SpaceInfoReader>();
        services.AddScoped<Raavi.Application.Abstractions.Ai.IContentIndexSource, ContentIndexSource>();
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
        services.AddScoped<AnalyticsService>();
        services.AddScoped<PageExportService>();
        services.AddScoped<EditorService>();
        services.AddScoped<PublishingService>();
        services.AddScoped<ScheduledPublishJob>();
        services.AddSingleton<Raavi.Wiki.Editor.DocumentHtmlRenderer>();
        services.AddScoped<IOutboxHandler, ActivityProjection>();
        services.AddScoped<Raavi.Application.Abstractions.Content.IContentImporter, ContentImporter>();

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
        services.AddScoped<SlideService>();
        services.AddScoped<WhiteboardService>();
        services.AddScoped<WorkflowService>();
        services.AddScoped<ExportService>();
        services.AddScoped<SpaceImportService>();
        services.AddScoped<ApprovalService>();
        services.AddScoped<IOutboxHandler, ApprovalNotifier>();
        services.AddScoped<AiPromptService>();
        services.AddScoped<WorkflowEngine>();
        services.AddScoped<IOutboxHandler>(sp => sp.GetRequiredService<WorkflowEngine>());
        services.AddScoped<StaleSweep>();
        services.AddScoped<NotificationService>();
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
