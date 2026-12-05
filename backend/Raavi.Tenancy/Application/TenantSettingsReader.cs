using Microsoft.EntityFrameworkCore;
using Raavi.Application.Abstractions.Tenancy;
using Raavi.Tenancy.Persistence;

namespace Raavi.Tenancy.Application;

public sealed class TenantSettingsReader(TenancyDbContext db) : ITenantSettingsReader
{
    public async ValueTask<bool> AllowShareLinksAsync(CancellationToken cancellationToken = default)
    {
        var s = await db.TenantSettings.AsNoTracking().Select(x => (bool?)x.AllowShareLinks).FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false);
        return s ?? true;
    }
}