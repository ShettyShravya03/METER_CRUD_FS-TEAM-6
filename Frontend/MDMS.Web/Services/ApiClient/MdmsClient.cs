using System.Net.Http.Json;
using MDMS.Web.ViewModels;

namespace MDMS.Web.Services.ApiClient;

public class MdmsClient(HttpClient http)
{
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

    public async Task<LoginApiResponse?> LoginAsync(
        LoginFormModel model)
    {
        using var response = await http.PostAsJsonAsync(
            "api/auth/login",
            model);

        if (!response.IsSuccessStatusCode)
            return null;

        return await response.Content
            .ReadFromJsonAsync<LoginApiResponse>();
    }

    public async Task<(bool Success, string Message)>
        SendAsync(
            HttpMethod method,
            string endpoint,
            object? body = null)
    {
        using var request = new HttpRequestMessage(
            method, endpoint);

        if (body != null)
        {
            request.Content = JsonContent.Create(body);
        }

        using var response = await http.SendAsync(request);

        string message = response.IsSuccessStatusCode
            ? "Operation completed successfully."
            : "Operation failed.";

        try
        {
            var result = await response.Content
                .ReadFromJsonAsync<ApiMessage>();

            if (!string.IsNullOrWhiteSpace(result?.Message))
                message = result.Message;
        }
        catch (System.Text.Json.JsonException)
        {
            // Keep the safe default message.
        }

        return (response.IsSuccessStatusCode, message);
    }

    public async Task<T?> GetJsonAsync<T>(
        string endpoint)
    {
        using var response = await http.GetAsync(endpoint);

        response.EnsureSuccessStatusCode();

        return await response.Content
            .ReadFromJsonAsync<T>();
    }

    public async Task<byte[]> DownloadAsync(
        string endpoint)
    {
        using var response = await http.GetAsync(endpoint);

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadAsByteArrayAsync();
    }
}