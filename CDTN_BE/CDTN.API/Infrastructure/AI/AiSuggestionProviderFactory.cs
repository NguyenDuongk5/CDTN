using CDTN.BLL.AI;
using Microsoft.Extensions.DependencyInjection;

namespace CDTN.API.Infrastructure.AI;

public static class AiSuggestionProviderFactory
{
    public static IAiSuggestionProvider Create(IServiceProvider services, string? provider)
    {
        if (string.Equals(provider, "MOCK", StringComparison.OrdinalIgnoreCase))
            return services.GetRequiredService<MockTopicSuggestionProvider>();
        if (string.Equals(provider, "GEMINI", StringComparison.OrdinalIgnoreCase))
            return services.GetRequiredService<GeminiTopicSuggestionProvider>();
        if (string.Equals(provider, "OPENAI", StringComparison.OrdinalIgnoreCase))
            return services.GetRequiredService<OpenAiTopicSuggestionProvider>();

        throw new InvalidOperationException($"AI provider không ???c h? tr?: {provider ?? "(tr?ng)"}.");
    }
}
