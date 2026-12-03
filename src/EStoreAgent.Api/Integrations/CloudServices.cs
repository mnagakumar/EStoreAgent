using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using EStoreAgent.Api.Models;

namespace EStoreAgent.Api.Integrations;

public sealed class AzureOpenAIClient(HttpClient http, IConfiguration configuration)
{
    public async Task<string?> GenerateAsync(string userMessage, string context, CancellationToken ct)
    {
        var endpoint = configuration["AzureOpenAI:Endpoint"]?.TrimEnd('/');
        var key = configuration["AzureOpenAI:ApiKey"];
        var deployment = configuration["AzureOpenAI:Deployment"];
        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(deployment)) return null;

        var version = configuration["AzureOpenAI:ApiVersion"] ?? "2024-10-21";
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{endpoint}/openai/deployments/{Uri.EscapeDataString(deployment)}/chat/completions?api-version={Uri.EscapeDataString(version)}");
        request.Headers.Add("api-key", key);
        request.Content = JsonContent.Create(new
        {
            messages = new object[]
            {
                new { role = "system", content = "You are a helpful eStore assistant. Answer using the supplied agent results. If the results do not contain the answer, say so; do not invent product, stock, or order facts.\n\nAgent results:\n" + context },
                new { role = "user", content = userMessage }
            },
            temperature = 0.2
        });
        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) return null;
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        return json.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
    }
}

public sealed record SearchDocument(string Title, string Content);

public sealed class AzureSearchClient(HttpClient http, IConfiguration configuration)
{
    public async Task<IReadOnlyList<SearchDocument>> SearchAsync(string query, CancellationToken ct)
    {
        var endpoint = configuration["AzureSearch:Endpoint"]?.TrimEnd('/');
        var key = configuration["AzureSearch:ApiKey"];
        var index = configuration["AzureSearch:Index"];
        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(index)) return [];

        var version = configuration["AzureSearch:ApiVersion"] ?? "2024-07-01";
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{endpoint}/indexes/{Uri.EscapeDataString(index)}/docs/search?api-version={Uri.EscapeDataString(version)}");
        request.Headers.Add("api-key", key);
        request.Content = JsonContent.Create(new { search = query, top = 5 });
        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) return [];
        using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        var results = new List<SearchDocument>();
        if (json.RootElement.TryGetProperty("value", out var values))
        foreach (var item in values.EnumerateArray())
        {
            var title = item.TryGetProperty("title", out var t) ? t.GetString() ?? "Knowledge document" : "Knowledge document";
            var content = item.TryGetProperty("content", out var c) ? c.GetString() ?? "" : "";
            results.Add(new SearchDocument(title, content));
        }
        return results;
    }
}

public sealed class BlobDocumentStore(IConfiguration configuration)
{
    public async Task<KnowledgeDocumentResponse> UploadAsync(string fileName, Stream content, string? contentType, CancellationToken ct)
    {
        var connectionString = configuration["AzureBlob:ConnectionString"];
        if (string.IsNullOrWhiteSpace(connectionString)) throw new InvalidOperationException("Azure Blob Storage is not configured.");
        var containerName = configuration["AzureBlob:Container"] ?? "knowledge-documents";
        var container = new Azure.Storage.Blobs.BlobContainerClient(connectionString, containerName);
        await container.CreateIfNotExistsAsync(cancellationToken: ct);
        var safeName = $"{Guid.NewGuid():N}-{Path.GetFileName(fileName)}";
        var blob = container.GetBlobClient(safeName);
        await blob.UploadAsync(content, new Azure.Storage.Blobs.Models.BlobHttpHeaders { ContentType = contentType ?? "application/octet-stream" }, cancellationToken: ct);
        return new KnowledgeDocumentResponse(safeName, blob.Uri.ToString());
    }
}
