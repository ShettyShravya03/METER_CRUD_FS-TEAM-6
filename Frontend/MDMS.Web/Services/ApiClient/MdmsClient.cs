using System.Net.Http.Json;
using System.Net;
using System.Net.Http.Headers;
using MDMS.Web.ViewModels;

namespace MDMS.Web.Services.ApiClient;

public class MdmsClient(HttpClient http)
{
    public async Task<(HttpStatusCode Status, string Body)> UploadCsvAsync(
        string endpoint,
        IFormFile file,
        CancellationToken cancellationToken = default)
    {
        await using var stream = file.OpenReadStream();
        using var form = new MultipartFormDataContent();
        using var fileContent = new StreamContent(stream);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        form.Add(fileContent, "file", Path.GetFileName(file.FileName));
        using var response = await http.PostAsync(endpoint, form, cancellationToken);
        return (response.StatusCode,
            await response.Content.ReadAsStringAsync(cancellationToken));
    }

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
        string endpoint,
        CancellationToken cancellationToken = default)
    {
        using var response = await http.GetAsync(
            endpoint, cancellationToken);

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadAsByteArrayAsync(
            cancellationToken);
    }

    public record DownloadedFile(
        byte[] Content, string ContentType, string FileName);

    // Download a file and keep the filename/content type chosen by the Backend.
    public async Task<DownloadedFile> DownloadFileAsync(
        string endpoint,
        CancellationToken cancellationToken = default)
    {
        using var response = await http.GetAsync(
            endpoint, cancellationToken);

        response.EnsureSuccessStatusCode();

        var contentType = response.Content.Headers.ContentType?.ToString()
            ?? "application/octet-stream";

        var fileName = response.Content.Headers.ContentDisposition?.FileNameStar
            ?? response.Content.Headers.ContentDisposition?.FileName?.Trim('"')
            ?? "download";

        return new DownloadedFile(
            await response.Content.ReadAsByteArrayAsync(cancellationToken),
            contentType,
            fileName);
    }

    // POST/PUT/... a JSON body and return the typed response body together
    // with the status code and the Backend's { message } on failure.
    public async Task<ApiResult<T>> SendJsonAsync<T>(
        HttpMethod method,
        string endpoint,
        object? body = null,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(method, endpoint);

        if (body != null)
            request.Content = JsonContent.Create(body);

        using var response = await http.SendAsync(
            request, cancellationToken);

        if (response.IsSuccessStatusCode)
        {
            T? data = default;

            try
            {
                data = await response.Content.ReadFromJsonAsync<T>(
                    cancellationToken: cancellationToken);
            }
            catch (System.Text.Json.JsonException)
            {
                // Success without a readable body.
            }

            return new ApiResult<T>(true, response.StatusCode, data, "");
        }

        var message = response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Your session has expired.",
            HttpStatusCode.Forbidden => "You are not allowed to do that.",
            HttpStatusCode.BadRequest => "Please check the values you entered.",
            _ => "The request could not be completed."
        };

        try
        {
            var error = await response.Content.ReadFromJsonAsync<ApiMessage>(
                cancellationToken: cancellationToken);

            if (!string.IsNullOrWhiteSpace(error?.Message))
                message = error.Message;
        }
        catch (System.Text.Json.JsonException)
        {
            // Keep the default message.
        }

        return new ApiResult<T>(false, response.StatusCode, default, message);
    }
}
