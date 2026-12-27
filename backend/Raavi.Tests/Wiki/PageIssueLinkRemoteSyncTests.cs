using Raavi.Integrations.Connectors;
using Raavi.Integrations.Persistence;

namespace Raavi.Tests.Wiki;

public sealed class PageIssueLinkRemoteSyncTests
{
    [Fact]
    public void Permission_denied_with_metadata_marks_synced_without_remote_id()
    {
        var link = PageIssueLink.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "10001",
            "LMS-9",
            PageIssueLinkSource.Imported,
            "raavi:page:test",
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            "Imported title",
            "Open",
            "Task",
            null,
            null,
            "LMS",
            null);
        link.MarkSyncFailure("issue.upstream_denied: denied", DateTimeOffset.UtcNow);

        var ok = PageIssueLinkRemoteSync.TryCompleteWithoutRemoteLink(
            link,
            IssueLookupService.Denied,
            DateTimeOffset.UtcNow);

        Assert.True(ok);
        Assert.Equal(PageIssueSyncState.Synced, link.SyncState);
        Assert.Null(link.RemoteLinkId);
        Assert.Null(link.LastSyncError);
    }
}