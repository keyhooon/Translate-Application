using Microsoft.Extensions.Logging;
using System.Text;
using System.Threading;
using System.Xml;


public interface IResxScannerFactory
{
    ResxScannerApp Create(string path);
}



public sealed class ResxScannerFactory : IResxScannerFactory
{
    private readonly ILoggerFactory _loggerFactory;
    private readonly ResxFinder _finder;
    private readonly TranslationService _translationService;

    public ResxScannerFactory(
        ILoggerFactory loggerFactory,
        ResxFinder finder,
        TranslationService translationService)
    {
        _loggerFactory = loggerFactory ?? throw new ArgumentNullException(nameof(loggerFactory));
        _finder = finder ?? throw new ArgumentNullException(nameof(finder));
        _translationService = translationService ?? throw new ArgumentNullException(nameof(translationService));
    }

    public ResxScannerApp Create(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Path cannot be empty.", nameof(path));

        var logger = _loggerFactory.CreateLogger<ResxScannerApp>();
        return new ResxScannerApp(logger, _finder, _translationService, path);
    }
}

public sealed class ResxScannerApp
{
    private readonly ILogger<ResxScannerApp> _logger;
    private readonly ResxFinder _finder;
    private readonly TranslationService _translationService;
    private readonly string _rootFolder;

    public ResxScannerApp(
        ILogger<ResxScannerApp> logger,
        ResxFinder finder,
        TranslationService translationService,
        string rootFolder)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _finder = finder ?? throw new ArgumentNullException(nameof(finder));
        _translationService = translationService ?? throw new ArgumentNullException(nameof(translationService));
        _rootFolder = rootFolder ?? throw new ArgumentNullException(nameof(rootFolder));
    }

    public async Task<int> RunAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Starting scan: {Folder}", _rootFolder);

        if (!Directory.Exists(_rootFolder))
        {
            _logger.LogError("Directory does not exist: {Folder}", _rootFolder);
            return 2;
        }

        try
        {
            await foreach (var file in _finder.FindResxFilesAsync(_rootFolder))
            {
                _logger.LogInformation("Processing RESX: {File}", file);

                // 1. Tokenize
                var entries = new List<ResxEntry>();

                await foreach (var entry in ResxTokenizer.TokenizeAsync(file, cancellationToken))
                {
                    entries.Add(entry);
                }

                if (entries.Count == 0)
                {
                    _logger.LogWarning("No entries found in {File}", file);
                    continue;
                }

                // 2. Translate values
                // Choose strategy: "SingleValue" or "JsonBatch"
                const string strategy = "JsonBatch";

                var originalValues = entries.Select(e => e.Value ?? string.Empty).ToList();

                var translatedValues =
                    await _translationService.TranslateBatchAsync(originalValues, strategy, cancellationToken);

                if (translatedValues.Count != entries.Count)
                    throw new InvalidOperationException("Translation count mismatch.");

                // Update entries
                for (int i = 0; i < entries.Count; i++)
                {
                    entries[i] = entries[i] with { Value = translatedValues[i] };
                }

                // 3. Rewrite the RESX file
                await ResxWriter.WriteAsync(file, entries, cancellationToken);

                _logger.LogInformation("Translated & saved: {File}", file);
            }

            _logger.LogInformation("Scan completed successfully.");
            return 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fatal error during RESX scan");
            return 3;
        }
    }
}
public static class ResxWriter
{
    public static async Task WriteAsync(
        string filePath,
        IReadOnlyList<ResxEntry> entries,
        CancellationToken ct = default)
    {
        string tempFile = filePath + ".tmp";

        var settings = new XmlWriterSettings
        {
            Async = true,
            Indent = true,
            IndentChars = "  ",
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
        };

        await using (var stream = File.Create(tempFile))
        await using (var writer = XmlWriter.Create(stream, settings))
        {
            writer.WriteStartDocument();
            writer.WriteStartElement("root");

            foreach (var entry in entries)
            {
                ct.ThrowIfCancellationRequested();

                writer.WriteStartElement("data");
                writer.WriteAttributeString("name", entry.Name);
                writer.WriteAttributeString("xml", "space", null, "preserve");

                writer.WriteStartElement("value");
                writer.WriteString(entry.Value ?? string.Empty);
                writer.WriteEndElement(); // </value>

                writer.WriteEndElement(); // </data>
            }

            writer.WriteEndElement(); // </root>
            writer.WriteEndDocument();

            await writer.FlushAsync();
        }

        // Replace original securely
        File.Delete(filePath);
        File.Move(tempFile, filePath);
    }
}