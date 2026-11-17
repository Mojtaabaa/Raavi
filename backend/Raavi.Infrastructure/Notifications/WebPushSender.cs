using System.Buffers.Binary;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Raavi.Application.Abstractions.Notifications;

namespace Raavi.Infrastructure.Notifications;

/// <summary>
/// Sends Web Push notifications using VAPID authentication (RFC 8292) and aes128gcm message encryption (RFC 8291).
/// No external NuGet dependencies — uses only .NET 10 built-in cryptography primitives.
///
/// Configuration:
///   Raavi:Notifications:WebPush:VapidSubject   (required, mailto: or https:)
///   Raavi:Notifications:WebPush:VapidPublicKey  (required, base64url uncompressed P-256 point, 65 bytes)
///   Raavi:Notifications:WebPush:VapidPrivateKey (required, base64url raw private scalar, 32 bytes)
///
/// Generate keys with <c>VapidKeyGenerator.Generate()</c> and store in secrets.
/// </summary>
public sealed class WebPushSender : IWebPushSender, IDisposable
{
    private readonly IHttpClientFactory _http;
    private readonly string? _subject;
    private readonly ECDsa? _signingKey;
    private readonly string? _publicKey;

    public bool IsEnabled => _signingKey is not null;
    public string PublicKey => _publicKey ?? string.Empty;

    public WebPushSender(IHttpClientFactory http, IConfiguration cfg)
    {
        _http = http;
        var sec = cfg.GetSection("Raavi:Notifications:WebPush");
        _subject = sec["VapidSubject"];
        var pub64 = sec["VapidPublicKey"];
        var priv64 = sec["VapidPrivateKey"];
        if (_subject is { Length: > 0 } && pub64 is { Length: > 0 } && priv64 is { Length: > 0 })
        {
            try
            {
                var pubBytes = Base64UrlDecode(pub64);  // 65 bytes: 04 || X || Y
                var privBytes = Base64UrlDecode(priv64); // 32 bytes
                var ecp = new ECParameters
                {
                    Curve = ECCurve.NamedCurves.nistP256,
                    D = privBytes,
                    Q = new ECPoint { X = pubBytes[1..33], Y = pubBytes[33..65] },
                };
                _signingKey = ECDsa.Create(ecp);
                _publicKey = pub64;
            }
            catch (CryptographicException)
            {
                // malformed config — push stays disabled
            }
        }
    }

    public async Task<bool> SendAsync(string endpoint, string p256dh, string auth, string title, string body, string url, CancellationToken ct)
    {
        if (!IsEnabled || _signingKey is null || _subject is null || _publicKey is null)
        {
            return false;
        }

        var payload = JsonSerializer.SerializeToUtf8Bytes(new { title, body, url, icon = "/favicon.svg" });
        var (encBody, salt, serverPublic) = Encrypt(payload, Base64UrlDecode(p256dh), Base64UrlDecode(auth));

        var origin = new Uri(endpoint).GetLeftPart(UriPartial.Authority);
        var jwt = BuildVapidJwt(origin, _subject, _signingKey);

        var client = _http.CreateClient("webpush");
        var req = new HttpRequestMessage(HttpMethod.Post, endpoint);
        req.Content = new ByteArrayContent(BuildBody(encBody, salt, serverPublic));
        req.Content.Headers.ContentType = MediaTypeHeaderValue.Parse("application/octet-stream");
        req.Content.Headers.ContentEncoding.Add("aes128gcm");
        req.Headers.Authorization = AuthenticationHeaderValue.Parse($"vapid t={jwt},k={_publicKey}");
        req.Headers.TryAddWithoutValidation("TTL", "86400");
        req.Headers.TryAddWithoutValidation("Urgency", "normal");

        var resp = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        resp.Dispose();
        if (resp.StatusCode == System.Net.HttpStatusCode.Gone)
        {
            return false; // subscription expired; caller should delete it
        }

        return true;
    }

    public void Dispose() => _signingKey?.Dispose();

    // ── VAPID JWT (RFC 8292) ───────────────────────────────────────────────────────────────────

    private static string BuildVapidJwt(string audience, string subject, ECDsa key)
    {
        var header = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(new { alg = "ES256", typ = "JWT" }));
        var payload = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(new
        {
            aud = audience,
            exp = DateTimeOffset.UtcNow.AddHours(12).ToUnixTimeSeconds(),
            sub = subject,
        }));
        var sigInput = Encoding.ASCII.GetBytes($"{header}.{payload}");
        var sig = key.SignData(sigInput, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return $"{header}.{payload}.{Base64UrlEncode(sig)}";
    }

    // ── aes128gcm encryption (RFC 8291) ──────────────────────────────────────────────────────

    private static (byte[] CipherWithTag, byte[] Salt, byte[] ServerPublic) Encrypt(byte[] plaintext, byte[] browserP256dh, byte[] authSecret)
    {
        // 1 — Ephemeral server key pair
        using var serverKey = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        // ECDiffieHellman does not inherit ECAlgorithm, so ExportECPublicKey is unavailable; build uncompressed point manually.
        var sp = serverKey.ExportParameters(false);
        var serverPublicBytes = new byte[65];
        serverPublicBytes[0] = 0x04;
        sp.Q.X!.CopyTo(serverPublicBytes, 1);
        sp.Q.Y!.CopyTo(serverPublicBytes, 33);

        // 2 — Import browser's public key
        using var browserKey = ECDiffieHellman.Create();
        browserKey.ImportParameters(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = { X = browserP256dh[1..33].ToArray(), Y = browserP256dh[33..65].ToArray() },
        });

        // 3 — Raw ECDH shared secret (x-coordinate)
        var sharedSecret = serverKey.DeriveRawSecretAgreement(browserKey.PublicKey);

        // 4 — Context = "WebPush: info\0" + receiver_public + sender_public (RFC 8291 §3.4)
        var info = Concat("WebPush: info\0"u8.ToArray(), browserP256dh, serverPublicBytes);

        // 5 — Key material: HKDF_SHA256(salt=auth, ikm=sharedSecret, info, 32)
        var ikm = HKDF.Expand(HashAlgorithmName.SHA256,
            prk: HKDF.Extract(HashAlgorithmName.SHA256, ikm: sharedSecret, salt: authSecret),
            outputLength: 32,
            info: info);

        // 6 — Salt (16 random bytes)
        var salt = RandomNumberGenerator.GetBytes(16);

        // 7 — Content-encryption key (16 bytes) + nonce (12 bytes)
        var prk = HKDF.Extract(HashAlgorithmName.SHA256, ikm: ikm, salt: salt);
        var cek = HKDF.Expand(HashAlgorithmName.SHA256, prk, 16, "Content-Encoding: aes128gcm\0"u8.ToArray());
        var nonce = HKDF.Expand(HashAlgorithmName.SHA256, prk, 12, "Content-Encoding: nonce\0"u8.ToArray());

        // 8 — Pad with \x02 delimiter (single-record, no extra padding)
        var padded = new byte[plaintext.Length + 1];
        plaintext.CopyTo(padded, 0);
        padded[^1] = 0x02;

        // 9 — AES-128-GCM encrypt
        var tag = new byte[16];
        var ciphertext = new byte[padded.Length];
        using var aesGcm = new AesGcm(cek, tagSizeInBytes: 16);
        aesGcm.Encrypt(nonce, padded, ciphertext, tag);

        return (Concat(ciphertext, tag), salt, serverPublicBytes);
    }

    private static byte[] BuildBody(byte[] cipherWithTag, byte[] salt, byte[] serverPublic)
    {
        // RFC 8291 §4: salt(16) + rs_be32(4) + keyid_len(1) + keyid(65) + ciphertext+tag
        const int recordSize = 4096;
        var body = new byte[16 + 4 + 1 + 65 + cipherWithTag.Length];
        salt.CopyTo(body, 0);
        BinaryPrimitives.WriteUInt32BigEndian(body.AsSpan(16), recordSize);
        body[20] = 65;
        serverPublic.CopyTo(body, 21);
        cipherWithTag.CopyTo(body, 86);
        return body;
    }

    // ── Utilities ─────────────────────────────────────────────────────────────────────────────

    private static byte[] Concat(params byte[][] parts)
    {
        var total = parts.Sum(p => p.Length);
        var result = new byte[total];
        var offset = 0;
        foreach (var p in parts)
        {
            p.CopyTo(result, offset);
            offset += p.Length;
        }

        return result;
    }

    private static byte[] Base64UrlDecode(string s)
    {
        var padded = s.Replace('-', '+').Replace('_', '/')
            + (s.Length % 4) switch { 2 => "==", 3 => "=", _ => "" };
        return Convert.FromBase64String(padded);
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

/// <summary>Generates a new VAPID key pair. Run once and store in secrets.</summary>
public static class VapidKeyGenerator
{
    public static (string PublicKey, string PrivateKey) Generate()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var p = key.ExportParameters(includePrivateParameters: true);
        var pub = new byte[65];
        pub[0] = 0x04;
        p.Q.X!.CopyTo(pub, 1);
        p.Q.Y!.CopyTo(pub, 33);
        return (Base64UrlEncode(pub), Base64UrlEncode(p.D!));
    }

    private static string Base64UrlEncode(byte[] b) =>
        Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
