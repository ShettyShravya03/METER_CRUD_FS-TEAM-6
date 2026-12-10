using System.Net.Http.Headers;

namespace MDMS.Web.Services.ApiClient;

public class JwtHandler(
    IHttpContextAccessor accessor)
    : DelegatingHandler
{
    protected override async Task<HttpResponseMessage>
        SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
    {
        var context = accessor.HttpContext;

        if (context != null)
        {
            var token = await ApiAccessToken.ReadAsync(context, cancellationToken);

            if (!string.IsNullOrWhiteSpace(token))
            {
                request.Headers.Authorization =
                    new AuthenticationHeaderValue(
                        "Bearer", token);
            }
        }

        return await base.SendAsync(
            request,
            cancellationToken);
    }
}