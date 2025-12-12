public class ResxFinder
{
    public async IAsyncEnumerable<string> FindResxFilesAsync(
        string rootDirectory,
        [System.Runtime.CompilerServices.EnumeratorCancellation]
        CancellationToken cancellationToken = default)
    {
        // Validate input
        if (string.IsNullOrWhiteSpace(rootDirectory))
            yield break;

        var directories = new Stack<string>();
        directories.Push(rootDirectory);

        // Non-recursive stack-based directory traversal
        while (directories.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var currentDirectory = directories.Pop();

            string[]? files = null;
            string[]? subDirs = null;

            try
            {
                files = Directory.GetFiles(currentDirectory, "*.resx", SearchOption.TopDirectoryOnly);
                subDirs = Directory.GetDirectories(currentDirectory);
            }
            catch
            {
                // Ignore folders we cannot access (permissions, etc.)
                continue;
            }

            // Yield .resx files
            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Simulate async behavior (important for I/O bound patterns)
                await Task.Yield();
                yield return file;
            }

            // Queue subdirectories
            foreach (var dir in subDirs)
            {
                directories.Push(dir);
            }
        }
    }
}
