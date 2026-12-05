using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Tenancy.Persistence;

namespace Raavi.Tenancy.Application;

public sealed class AclRevisionService(TenancyDbContext db) : IAclRevisionService
{
    public async Task BumpAsync(CancellationToken cancellationToken = default)
    {
        var settings = await db.TenantSettings.FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        if (settings is null)
        {
            return;
        }

        settings.BumpAclRevision();
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}