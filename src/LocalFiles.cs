namespace PhoneBox.Wow;

internal static class LocalFiles
{
    internal static string Directory
    {
        get
        {
            var root = Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory));
            var installed = Path.Combine(root ?? AppContext.BaseDirectory, "data");
            return Path.GetFileName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory)) == "app" &&
                System.IO.Directory.Exists(installed) ? installed : AppContext.BaseDirectory;
        }
    }
}
