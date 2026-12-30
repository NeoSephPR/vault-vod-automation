namespace VaultVod.Core;

/// <summary>
/// The ids of the VODs already downloaded to a folder, kept in a text file there. The files alone can't tell,
/// because they get renamed, moved and deleted after they are used.
/// </summary>
public sealed class DownloadRecord(string folder)
{
    public const string FileName = "downloaded-vods.txt";

    private readonly string _path = Path.Combine(folder, FileName);

    public IReadOnlySet<string> ReadIds() => File.Exists(_path)
        ? File.ReadLines(_path).Select(line => line.Split('\t')[0].Trim()).Where(id => id.Length > 0).ToHashSet()
        : new HashSet<string>();

    /// <param name="savedAs">Only for people who read the file.</param>
    public void Add(string vodId, string savedAs)
    {
        if (!ReadIds().Contains(vodId))
        {
            File.AppendAllLines(_path, [$"{vodId}\t{savedAs}"]);
        }
    }
}
