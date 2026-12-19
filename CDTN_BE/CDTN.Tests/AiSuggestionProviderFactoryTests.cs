using CDTN.API.Infrastructure.AI;
using CDTN.BLL.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CDTN.Tests;

public sealed class AiSuggestionProviderFactoryTests
{
    [Theory]
    [InlineData("GEMINI")]
    [InlineData("gemini")]
    [InlineData("GeMiNi")]
    public void Gemini_is_selected_case_insensitively(string provider)
    {
        var services = CreateServices();

        var selected = AiSuggestionProviderFactory.Create(services, provider);

        Assert.IsType<GeminiTopicSuggestionProvider>(selected);
    }

    [Theory]
    [InlineData("OPENAI")]
    [InlineData("openai")]
    public void OpenAi_is_selected_case_insensitively(string provider)
    {
        var selected = AiSuggestionProviderFactory.Create(CreateServices(), provider);

        Assert.IsType<OpenAiTopicSuggestionProvider>(selected);
    }

    [Fact]
    public void Unsupported_provider_has_clear_error()
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => AiSuggestionProviderFactory.Create(CreateServices(), "UNKNOWN"));

        Assert.Contains("UNKNOWN", exception.Message);
    }

    private static IServiceProvider CreateServices()
    {
        var options = Options.Create(new AiOptions { ApiKey = "test", Model = "test-model" });
        var services = new ServiceCollection();
        services.AddSingleton<GeminiTopicSuggestionProvider>(_ => new(
            new HttpClient { BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/") },
            options,
            NullLogger<GeminiTopicSuggestionProvider>.Instance));
        services.AddSingleton<OpenAiTopicSuggestionProvider>(_ => new(
            new HttpClient { BaseAddress = new Uri("https://api.openai.com/v1/") },
            options,
            NullLogger<OpenAiTopicSuggestionProvider>.Instance));
        services.AddSingleton<MockTopicSuggestionProvider>();
        return services.BuildServiceProvider();
    }
}
