using Microsoft.Extensions.Options;
using OpenAI;
using OpenAI.Chat;
using System.Text.Json;
using Translate_Application;
using Translate_Application.Options;

namespace Translate_Application
{
    public interface ITranslationStrategy
    {
        string Name { get; }

        Task<string> TranslateValueAsync(string value, CancellationToken ct = default);

        Task<IReadOnlyList<string>> TranslateBatchAsync(
            IReadOnlyList<string> values,
            CancellationToken ct = default);
    }
}

public abstract class OpenAiStrategyBase : ITranslationStrategy
{
    protected readonly OpenAIClient Client;
    protected readonly IOptionsMonitor<OpenAIOptions> Options;

    public abstract string Name { get; }

    protected OpenAiStrategyBase(OpenAIClient client, IOptionsMonitor<OpenAIOptions> options)
    {
        Client = client;
        Options = options;
    }

    public abstract Task<string> TranslateValueAsync(string value, CancellationToken ct = default);

    public abstract Task<IReadOnlyList<string>> TranslateBatchAsync(
        IReadOnlyList<string> values,
        CancellationToken ct = default);
}

// =======================================================================
// JSON BATCH TRANSLATION STRATEGY
// =======================================================================
public sealed class JsonBatchTranslationStrategy : OpenAiStrategyBase
{
    public override string Name => "JsonBatch";

    public JsonBatchTranslationStrategy(
        OpenAIClient client,
        IOptionsMonitor<OpenAIOptions> options)
        : base(client, options) { }


    public override Task<string> TranslateValueAsync(string value, CancellationToken ct = default)
    {
        throw new NotSupportedException("JsonBatch strategy supports only batch translation.");
    }

    public override async Task<IReadOnlyList<string>> TranslateBatchAsync(
        IReadOnlyList<string> values,
        CancellationToken ct = default)
    {
        var payload = JsonSerializer.Serialize(values);
        var model = Options.CurrentValue.Model;

        var prompt = $@"
Translate the following JSON array of UI values into Persian (Farsi).
Return ONLY valid JSON. Do NOT change array order. Do NOT modify placeholders.

JSON:
{payload}
";

        var chat = Client.GetChatClient(model);

        ChatCompletion completion = await chat.CompleteChatAsync(
            new[] { new UserChatMessage(prompt) },
            cancellationToken: ct
        );

        var json = completion.Content.Count > 0
            ? completion.Content[0].Text
            : string.Empty;

        return JsonSerializer.Deserialize<IReadOnlyList<string>>(json)!;
    }
}

// =======================================================================
// SINGLE VALUE TRANSLATION STRATEGY
// =======================================================================
public sealed class SingleValueTranslationStrategy : OpenAiStrategyBase
{
    public override string Name => "SingleValue";

    public SingleValueTranslationStrategy(
        OpenAIClient client,
        IOptionsMonitor<OpenAIOptions> options)
        : base(client, options) { }


    public override async Task<string> TranslateValueAsync(string value, CancellationToken ct = default)
    {
        var model = Options.CurrentValue.Model;

        var prompt = $@"
Translate the following UI text into Persian (Farsi).
Do NOT change or reorder placeholders such as {{0}}, {{1}}, {{Name}}, %s, etc.
Keep the meaning EXACTLY the same.

Text:
{value}
";

        var chat = Client.GetChatClient(model);

        ChatCompletion completion = await chat.CompleteChatAsync(
            new[] { new UserChatMessage(prompt) },
            cancellationToken: ct
        );

        var text = completion.Content.Count > 0
            ? completion.Content[0].Text
            : string.Empty;

        return text.Trim();
    }


    public override Task<IReadOnlyList<string>> TranslateBatchAsync(
        IReadOnlyList<string> values, CancellationToken ct = default)
    {
        throw new NotSupportedException("SingleValueStrategy does not support batch translation.");
    }
}

// =======================================================================
// TRANSLATION CONTEXT — Strategy Selector
// =======================================================================
public sealed class TranslationContext
{
    private readonly Dictionary<string, ITranslationStrategy> _strategies;

    public TranslationContext(IEnumerable<ITranslationStrategy> strategies)
    {
        _strategies = strategies.ToDictionary(s => s.Name, s => s);
    }

    public ITranslationStrategy GetStrategy(string name)
    {
        if (!_strategies.TryGetValue(name, out var strategy))
            throw new InvalidOperationException($"Strategy '{name}' not found.");

        return strategy;
    }
}

// =======================================================================
// TRANSLATION SERVICE — High-level API
// =======================================================================
public sealed class TranslationService
{
    private readonly TranslationContext _context;

    public TranslationService(TranslationContext context)
    {
        _context = context;
    }

    public Task<string> TranslateSingleAsync(
        string value, string strategyName, CancellationToken ct = default)
    {
        var strategy = _context.GetStrategy(strategyName);
        return strategy.TranslateValueAsync(value, ct);
    }

    public Task<IReadOnlyList<string>> TranslateBatchAsync(
        IReadOnlyList<string> values, string strategyName, CancellationToken ct = default)
    {
        var strategy = _context.GetStrategy(strategyName);
        return strategy.TranslateBatchAsync(values, ct);
    }
}