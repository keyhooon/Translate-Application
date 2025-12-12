namespace Translate_Application.Options;

public sealed class TranslateOptions
{
    /// <summary>
    /// Name of translation strategy: "JsonBatch" or "SingleValue".
    /// </summary>
    public string Strategy { get; set; } = "JsonBatch";

    /// <summary>
    /// Max strings sent per JSON batch.
    /// </summary>
    public int BatchSize { get; set; } = 25;

    /// <summary>
    /// A list of folder paths where .resx files are scanned.
    /// </summary>
    public List<string> Folders { get; set; } = new();

    /// <summary>
    /// Output culture code such as "fa-IR".
    /// </summary>
    public string OutputCulture { get; set; } = "fa-IR";

    /// <summary>
    /// Whether to create .bak backup files before rewriting .resx.
    /// </summary>
    public bool RewriteBackup { get; set; } = true;
}
