using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenAI;
using Translate_Application;
using Translate_Application.Options;

return await Host
    .CreateDefaultBuilder(args)
    .ConfigureServices((context, services) =>
    {
        var config = context.Configuration;

        // ----------------------------------------------------
        // Bind options (OpenAI + Translate root folder)
        // ----------------------------------------------------
        services.Configure<OpenAIOptions>(config.GetSection("OpenAI"));
        services.Configure<TranslateOptions>(config.GetSection("Translate"));

        // ----------------------------------------------------
        // Translation strategies
        // Each strategy will create its own OpenAIClient from injected Options
        // ----------------------------------------------------
        services.AddSingleton<ITranslationStrategy, SingleValueTranslationStrategy>();
        services.AddSingleton<ITranslationStrategy, JsonBatchTranslationStrategy>();

        services.AddSingleton<TranslationContext>();
        services.AddSingleton<TranslationService>();

        // RESX infrastructure
        services.AddSingleton<ResxFinder>();

        // Factory to produce ResxScannerApp for dynamic folder paths
        services.AddSingleton<IResxScannerFactory, ResxScannerFactory>();
    })
    .RunConsoleAppAsync(args);


// ===================================================================
// Host extension to run console applications
// ===================================================================
public static class HostExtensions
{
    public static async Task<int> RunConsoleAppAsync(this IHostBuilder builder, string[] args)
    {
        using var host = builder.Build();

        var config = host.Services.GetRequiredService<IConfiguration>();
        var options = config.GetSection("Translate").Get<TranslateOptions>();

        if (options is null || !options.Folders.Any())
            throw new InvalidOperationException("Translate:RootFolder is not configured.");

        var factory = host.Services.GetRequiredService<IResxScannerFactory>();

        // Factory uses DI dependencies + dynamic folder path
        var app = factory.Create(options.RootFolder);

        return await app.RunAsync();
    }
}
