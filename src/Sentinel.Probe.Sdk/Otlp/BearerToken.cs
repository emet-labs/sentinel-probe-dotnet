using System;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;

namespace Sentinel.Probe.Sdk.Otlp;

/// <summary>
/// The <c>Authorization: Bearer</c> header a Probe presents to Sentinel (#457, #705). Absent, no
/// header is sent: a loopback Sentinel without <c>SENTINEL_API_TOKENS_FILE</c> accepts
/// unauthenticated exports.
/// </summary>
internal static class BearerToken
{
    // RFC 6750 b64token: 1*( ALPHA / DIGIT / "-" / "." / "_" / "~" / "+" / "/" ) *"=",
    // the same check Sentinel applies.
    private static readonly Regex B64Token = new(@"\A[A-Za-z0-9\-._~+/]+=*\z", RegexOptions.CultureInvariant);

    /// <summary>
    /// The header for <paramref name="token"/>, or null when it is null. A blank or non-b64token
    /// value throws <see cref="ArgumentException"/> whose message never carries the token.
    /// </summary>
    internal static AuthenticationHeaderValue? Header(string? token, string paramName)
    {
        if (token == null)
        {
            return null;
        }
        var trimmed = token.Trim();
        if (trimmed.Length == 0)
        {
            throw new ArgumentException("bearer token must not be blank", paramName);
        }
        if (!B64Token.IsMatch(trimmed))
        {
            throw new ArgumentException("bearer token must be an RFC 6750 b64token", paramName);
        }
        return new AuthenticationHeaderValue("Bearer", trimmed);
    }
}
