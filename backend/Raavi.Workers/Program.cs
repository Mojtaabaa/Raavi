using Hangfire;
using Raavi.Infrastructure;
using Raavi.Infrastructure.Configuration;
using Raavi.Infrastructure.Jobs;
using Raavi.Infrastructure.Logging;
using Raavi.Infrastructure.Observability;
using Raavi.Tenancy;
using Raavi.Tenancy.Application;
using Raavi.Identity;
using Raavi.Migration;
using Raavi.AI;
using Raavi.Integrations;
using Raavi.Wiki;
using Raavi.Wiki.Application;

var builder = Host.CreateApplicationBuilder(args);

builder.Configuration.AddRaaviSandboxConfiguration(builder.Environment, args);
builder.AddRaaviLogging();
builder.AddRaaviObservability("raavi-workers");

builder.Services.AddRaaviInfrastructure(builder.Configuration);
builder.Services.AddRaaviJobs(builder.Configuration, runServer: true);
builder.Services.AddTenancyModule(builder.Configuration);
builder.Services.AddHttpContextAccessor();
builder.Services.AddIdentityCore(builder.Configuration);
builder.Services.AddWikiModule(builder.Configuration, runOutboxPoller: true);
builder.Services.AddScoped<TenantFanOut<StaleSweepJob, StaleSweepArgs>>();
builder.Services.AddScoped<TenantFanOut<CronSweepJob, CronSweepArgs>>();
builder.Services.AddScoped<TenantFanOut<SpaceQualitySnapshotJob, SpaceQualitySnapshotSweepArgs>>();
builder.Services.AddScoped<TenantFanOut<CalendarReminderJob, CalendarReminderSweepArgs>>();
builder.Services.AddScoped<TenantFanOut<TaskReminderJob, TaskReminderSweepArgs>>();
builder.Services.AddScoped<TenantFanOut<TaskRecurrenceMaterializeJob, TaskRecurrenceMaterializeArgs>>();
builder.Services.AddScoped<TenantFanOut<TaskSlaSweepJob, TaskSlaSweepArgs>>();
builder.Services.AddScoped<TenantFanOut<TaskExternalTodoSyncJob, TaskExternalTodoSyncArgs>>();
builder.Services.AddMigrationModule(builder.Configuration);
builder.Services.AddIntegrationsModule(builder.Configuration, runOutboxPoller: true);
builder.Services.AddScoped<DatabaseMaintenanceJob>();
builder.Services.AddAiModule(builder.Configuration);
builder.Services.AddScoped<TenantFanOut<Raavi.AI.AiIndexJob, Raavi.AI.AiIndexArgs>>();

var host = builder.Build();
SandboxCommand.WarnIfDrifted(builder.Environment.ContentRootPath, builder.Configuration["Raavi:SandboxPath"]!, host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Raavi.Sandbox"));

// Recurring system jobs. Tenant jobs are enqueued through ITenantJobScheduler and executed by TenantJobRunner.
var recurring = host.Services.GetRequiredService<IRecurringJobManager>();
recurring.AddOrUpdate<DatabaseMaintenanceJob>(DatabaseMaintenanceJob.RecurringJobId, "maintenance", j => j.RunAsync(CancellationToken.None), Cron.Daily(3, 30));
recurring.AddOrUpdate<DomainVerificationJob>(
    DomainVerificationJob.RecurringJobId,
    "maintenance",
    j => j.RunAsync(CancellationToken.None),
    Cron.Hourly());

// Workspace deletion (ADR-050): once a day the workspaces whose grace period has ended are purged.
recurring.AddOrUpdate<TenantPurgeJob>(TenantPurgeJob.RecurringJobId, "maintenance", j => j.RunAsync(CancellationToken.None), Cron.Daily(4));

// Time-based workflow trigger: once a day every active tenant gets a stale-page sweep (ADR-033).
recurring.AddOrUpdate<TenantFanOut<StaleSweepJob, StaleSweepArgs>>(
    StaleSweepJob.RecurringJobId,
    "maintenance",
    j => j.RunAsync(new StaleSweepArgs(1), CancellationToken.None),
    Cron.Daily(3));

recurring.AddOrUpdate<TenantFanOut<CronSweepJob, CronSweepArgs>>(
    CronSweepJob.RecurringJobId,
    "maintenance",
    j => j.RunAsync(new CronSweepArgs(1), CancellationToken.None),
    "*/15 * * * *");

recurring.AddOrUpdate<TenantFanOut<SpaceQualitySnapshotJob, SpaceQualitySnapshotSweepArgs>>(
    SpaceQualitySnapshotJob.RecurringJobId,
    "maintenance",
    j => j.RunAsync(new SpaceQualitySnapshotSweepArgs(1), CancellationToken.None),
    Cron.Daily(3, 15));

recurring.AddOrUpdate<TenantFanOut<CalendarReminderJob, CalendarReminderSweepArgs>>(
    CalendarReminderJob.RecurringJobId,
    "maintenance",
    j => j.RunAsync(new CalendarReminderSweepArgs(1), CancellationToken.None),
    "*/5 * * * *");

recurring.AddOrUpdate<TenantFanOut<CalendarSubscriptionJob, CalendarSubscriptionSweepArgs>>(
    CalendarSubscriptionJob.RecurringJobId,
    "maintenance",
    j => j.RunAsync(new CalendarSubscriptionSweepArgs(1), CancellationToken.None),
    "*/15 * * * *");

recurring.AddOrUpdate<TenantFanOut<TaskReminderJob, TaskReminderSweepArgs>>(
    TaskReminderJob.RecurringJobId,
    "maintenance",
    j => j.RunAsync(new TaskReminderSweepArgs(1), CancellationToken.None),
    "*/5 * * * *");

recurring.AddOrUpdate<TenantFanOut<TaskRecurrenceMaterializeJob, TaskRecurrenceMaterializeArgs>>(
    TaskRecurrenceMaterializeJob.RecurringJobId,
    "maintenance",
    j => j.RunAsync(new TaskRecurrenceMaterializeArgs(1), CancellationToken.None),
    "15 * * * *");

recurring.AddOrUpdate<TenantFanOut<TaskSlaSweepJob, TaskSlaSweepArgs>>(
    TaskSlaSweepJob.RecurringJobId,
    "maintenance",
    j => j.RunAsync(new TaskSlaSweepArgs(1), CancellationToken.None),
    "0 * * * *");

recurring.AddOrUpdate<TenantFanOut<TaskExternalTodoSyncJob, TaskExternalTodoSyncArgs>>(
    TaskExternalTodoSyncJob.RecurringJobId,
    "maintenance",
    j => j.RunAsync(new TaskExternalTodoSyncArgs(1), CancellationToken.None),
    "*/30 * * * *");

// Smart-search index (ADR-049): every 15 minutes each active tenant indexes what changed.
recurring.AddOrUpdate<TenantFanOut<Raavi.AI.AiIndexJob, Raavi.AI.AiIndexArgs>>(
    Raavi.AI.AiIndexJob.RecurringJobId,
    "maintenance",
    j => j.RunAsync(new Raavi.AI.AiIndexArgs(1), CancellationToken.None),
    "*/15 * * * *");

await host.RunAsync().ConfigureAwait(false);
