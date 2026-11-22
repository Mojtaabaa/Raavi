namespace Raavi.Application.Abstractions.Notifications;

/// <summary>
/// Sends a Web Push notification (RFC 8030/8292) to a browser subscription.
/// Inject as optional (<c>IWebPushSender?</c>); null = no VAPID keys configured.
/// </summary>
public interface IWebPushSender
{
    bool IsEnabled { get; }

    /// <summary>VAPID application-server public key (base64url, 65-byte uncompressed P-256 point) — served to the frontend so it can subscribe.</summary>
    string PublicKey { get; }

    /// <summary>
    /// Sends a push notification. Returns <c>false</c> when the endpoint is gone (410) and the subscription should be deleted.
    /// Throws on unexpected errors.
    /// </summary>
    Task<bool> SendAsync(string endpoint, string p256dh, string auth, string title, string body, string url, CancellationToken ct);
}
