using System.Net.Http.Json;
using MDMS.Web.ViewModels;

namespace MDMS.Web.Services.ApiClient;

public class MdmsClient(HttpClient http)
{
    // Fetch a preview response and deserialize the page payload.
    public async Task<ApiPage?> GetAsync(
        string endpoint,
        CancellationToken cancellationToken = default)
    {
        using var response = await http.GetAsync(
            endpoint,
            cancellationToken);

        response.EnsureSuccessStatusCode();

        return await response.Content
            .ReadFromJsonAsync<ApiPage>(
                cancellationToken: cancellationToken);
    }
}