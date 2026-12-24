namespace MachineWidget.Platform;

/// <summary>Small files that another program may be reading or replacing at the same moment.</summary>
public static class SafeFile
{
    /// <summary>Opens a file without standing in the way of whoever replaces it.</summary>
    public static FileStream OpenRead(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    /// <summary>
    /// Writes beside the file and swaps, so nobody ever sees half a file. When the disk is full or the file is locked
    /// the old content stays: these files are written again soon, and losing one update must not stop the caller.
    /// </summary>
    public static void Replace(string path, byte[] content)
    {
        var draft = $"{path}.{Guid.NewGuid():N}.new";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(draft, content);
            File.Move(draft, path, overwrite: true);
        }
        catch (Exception e) when (IsUnavailable(e))
        {
            Discard(draft);
        }
    }

    /// <summary>Whether an error only means that the file cannot be used right now.</summary>
    public static bool IsUnavailable(Exception error) => error is IOException or UnauthorizedAccessException;

    private static void Discard(string draft)
    {
        try
        {
            File.Delete(draft);
        }
        catch (Exception e) when (IsUnavailable(e))
        {
            // Nothing was written, or the disk is gone.
        }
    }
}
