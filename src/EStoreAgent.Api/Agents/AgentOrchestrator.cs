using EStoreAgent.Api.Integrations;
using EStoreAgent.Api.Models;

namespace EStoreAgent.Api.Agents;

public sealed class RagAgent(AzureSearchClient search) : IRagAgent
{
    public string Name => "RAG Support Agent";
    public async Task<string> ExecuteAsync(string input, CancellationToken cancellationToken)
    {
        var documents = await search.SearchAsync(input, cancellationToken);
        return documents.Count == 0 ? "No relevant knowledge documents were found (or Azure AI Search is not configured)."
            : string.Join("\n", documents.Select(d => $"{d.Title}: {d.Content}"));
    }
}

public sealed class AgentOrchestrator(
    IProductAgent products,
    IInventoryAgent inventory,
    IOrderAgent orders,
    IRagAgent rag,
    AzureOpenAIClient openAi) : IAgentOrchestrator
{
    public async Task<ChatResponse> RunAsync(string message, CancellationToken ct)
    {
        var results = new List<string>();
        var agentsUsed = new List<string>();
        var lower = message.ToLowerInvariant();
        if (ContainsAny(lower, "product", "price", "find", "search", "buy", "catalog"))
        { results.Add($"Products: {await products.ExecuteAsync(message, ct)}"); agentsUsed.Add(products.Name); }
        if (ContainsAny(lower, "stock", "inventory", "available", "quantity"))
        { results.Add($"Inventory: {await inventory.ExecuteAsync(message, ct)}"); agentsUsed.Add(inventory.Name); }
        if (ContainsAny(lower, "order", "purchase", "shipment", "status"))
        { results.Add($"Orders: {await orders.ExecuteAsync(message, ct)}"); agentsUsed.Add(orders.Name); }
        if (ContainsAny(lower, "help", "policy", "return", "shipping", "support", "document", "how" ) || results.Count == 0)
        { results.Add($"Knowledge: {await rag.ExecuteAsync(message, ct)}"); agentsUsed.Add(rag.Name); }

        var context = string.Join("\n\n", results);
        var answer = await openAi.GenerateAsync(message, context, ct)
            ?? $"Here is what I found:\n{context}";
        return new ChatResponse(answer, agentsUsed);
    }

    private static bool ContainsAny(string text, params string[] terms) => terms.Any(text.Contains);
}
