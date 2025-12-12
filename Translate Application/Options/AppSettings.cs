namespace Translate_Application.Options;

public sealed class AppSettings
{
    public OpenAIOptions OpenAI { get; set; } = new();
    public TranslateOptions Translate { get; set; } = new();
}