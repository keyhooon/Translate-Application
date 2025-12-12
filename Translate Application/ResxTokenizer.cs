using System.Xml;

public static class ResxTokenizer
{
    public static async IAsyncEnumerable<ResxEntry> TokenizeAsync(
        string resxFilePath,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (!File.Exists(resxFilePath))
            yield break;

        var settings = new XmlReaderSettings
        {
            Async = true,
            IgnoreWhitespace = true,
            IgnoreComments = true
        };

        await using var stream = File.OpenRead(resxFilePath);
        using var reader = XmlReader.Create(stream, settings);

        string? currentName = null;
        string? currentValue = null;

        while (await reader.ReadAsync())
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (reader.NodeType == XmlNodeType.Element && reader.Name == "data")
            {
                currentName = reader.GetAttribute("name");
                currentValue = null;
                continue;
            }

            if (reader.NodeType == XmlNodeType.Element && reader.Name == "value")
            {
                currentValue = await reader.ReadElementContentAsStringAsync();
                continue;
            }

            if (reader.NodeType == XmlNodeType.EndElement && reader.Name == "data")
            {
                if (currentName != null)
                    yield return new ResxEntry(currentName, currentValue);

                currentName = null;
                currentValue = null;
            }
        }
    }
}

public static class ResxBatcher
{
    public static async IAsyncEnumerable<List<ResxEntry>> CreateBatchesAsync(
        IAsyncEnumerable<ResxEntry> entries,
        int batchSize,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        if (batchSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(batchSize));

        var batch = new List<ResxEntry>(batchSize);

        await foreach (var entry in entries.WithCancellation(ct))
        {
            batch.Add(entry);

            if (batch.Count >= batchSize)
            {
                yield return batch;
                batch = new List<ResxEntry>(batchSize);
            }
        }

        if (batch.Count > 0)
            yield return batch;
    }
}
