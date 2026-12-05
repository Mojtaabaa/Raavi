using Raavi.Application.Abstractions.Content;
using Raavi.Application.Abstractions.Jobs;

namespace Raavi.AI;

public sealed class AiContentSearchReindexScheduler(ITenantJobScheduler jobs) : IContentSearchReindexScheduler
{
    public void ScheduleTenantReindex() => jobs.Enqueue<AiIndexJob, AiIndexArgs>(new AiIndexArgs(1));
}