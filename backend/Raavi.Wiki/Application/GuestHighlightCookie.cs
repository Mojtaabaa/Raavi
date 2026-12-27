using Microsoft.AspNetCore.Http;

namespace Raavi.Wiki.Application;

public static class GuestHighlightCookie
{
    public const string Name = "raavi_hl_guest";

    public static bool TryRead(HttpContext http, out Guid guestId)
    {
        guestId = default;
        return http.Request.Cookies.TryGetValue(Name, out var raw) && Guid.TryParse(raw, out guestId);
    }

    public static Guid Ensure(HttpContext http)
    {
        if (TryRead(http, out var existing))
        {
            return existing;
        }

        var guestId = Guid.NewGuid();
        http.Response.Cookies.Append(
            Name,
            guestId.ToString("D"),
            new CookieOptions
            {
                HttpOnly = true,
                Secure = http.Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                MaxAge = TimeSpan.FromDays(400),
                Path = "/",
                IsEssential = true,
            });
        return guestId;
    }
}