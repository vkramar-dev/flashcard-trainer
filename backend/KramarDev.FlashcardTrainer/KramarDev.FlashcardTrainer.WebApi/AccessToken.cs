using KramarDev.FlashcardTrainer.IBIZ.Core;

namespace KramarDev.FlashcardTrainer.WebApi;

public static class AccessToken
{
    public const string IssuedAtItemKey = "AccessTokenIssuedAt";

    // With the __Host- prefix browsers accept the cookie only over HTTPS and never share it with other hosts.
    public const string CookieName = "__Host-fc-token";

    public static void SetCookie(HttpResponse response, string token)
    {
        CookieOptions options = CreateCookieOptions();
        options.MaxAge = AccessTokenDefaults.Lifetime;

        response.Cookies.Append(CookieName, token, options);
    }

    public static void DeleteCookie(HttpResponse response)
    {
        response.Cookies.Delete(CookieName, CreateCookieOptions());
    }

    private static CookieOptions CreateCookieOptions()
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = "/"
        };
    }
}
