namespace NFSU2ProfileMaster;

/// <summary>Trova GLOBAL\GLOBALB.BUN nella cartella del gioco e ricorda il percorso.</summary>
public static class BunFinder
{
    private static string Memo => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NFSU2ProfileMaster_bun.txt");

    public static void Remember(string path)
    {
        try { File.WriteAllText(Memo, path); } catch (Exception) { /* si richiedera' di nuovo */ }
    }

    public static string? Find()
    {
        try { if (File.Exists(Memo) && File.ReadAllText(Memo) is var saved && File.Exists(saved)) return saved; }
        catch (Exception) { /* cerco da capo */ }
        var roots = new List<string>
        {
            AppContext.BaseDirectory,
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        };
        try { roots.AddRange(DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType == DriveType.Fixed).Select(d => d.RootDirectory.FullName)); }
        catch (Exception) { }
        return roots.Select(r => Search(r, 3)).FirstOrDefault(p => p != null);
    }

    private static string? Search(string dir, int depth)
    {
        try
        {
            string bun = Path.Combine(dir, "GLOBAL", "GLOBALB.BUN");
            // SPEED2.EXE distingue NFSU2 dagli altri giochi con lo stesso file
            if (File.Exists(bun) && File.Exists(Path.Combine(dir, "SPEED2.EXE"))) return bun;
            if (depth == 0) return null;
            return Directory.EnumerateDirectories(dir).Select(d => Search(d, depth - 1)).FirstOrDefault(p => p != null);
        }
        catch (Exception) { return null; }     // cartella non accessibile
    }
}
