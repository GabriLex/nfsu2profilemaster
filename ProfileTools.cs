// Gestione dei profili di NFSU2 nella cartella del gioco: importa, clona, elimina, esporta.
// Idea delle funzioni (creare / clonare / eliminare un profilo) da "NFSU2 Profiles Manager" di Freenitial
// (https://github.com/Freenitial/NFSU2_Profiles_Manager). Codice scritto da zero: quel repository non ha licenza.
// Struttura: <cartella del gioco>\<NOME>\<NOME> (il file non ha estensione). Il nome e' anche scritto dentro il file (0xD225).
using System.Text;

namespace NFSU2ProfileMaster;

public static class ProfileTools
{
    public const string DefaultBaseName = "NFS Underground 2";
    private static readonly string[] BaseNames = { "NFS Underground 2", "Need for Speed Underground 2" };

    private static string Desktop => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

    /// <summary>Dove metto le copie di sicurezza prima di eliminare (Desktop\NFSU2_Backups). Si puo' cambiare nei test.</summary>
    public static string BackupRoot { get; set; } = Path.Combine(Desktop, "NFSU2_Backups");

    /// <summary>E' una cartella dei profili del gioco (chiamata come il gioco la chiama)?</summary>
    public static bool IsProfilesBase(string? dir) =>
        !string.IsNullOrEmpty(dir) && BaseNames.Any(n => string.Equals(Path.GetFileName(dir.TrimEnd('\\', '/')), n, StringComparison.OrdinalIgnoreCase));

    /// <summary>La cartella del gioco dove mettere i profili nuovi: quella dei profili gia' trovati, altrimenti %LOCALAPPDATA%\NFS Underground 2.</summary>
    public static string GameBaseFolder(IEnumerable<string> knownProfileFiles)
    {
        foreach (var f in knownProfileFiles)
        {
            string? dir = Path.GetDirectoryName(f);                       // <base>\<NOME>
            string? baseDir = dir == null ? null : Path.GetDirectoryName(dir);
            if (IsProfilesBase(baseDir) && baseDir != null) return baseDir;
        }
        string local = Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(local, DefaultBaseName);
    }

    public static string ProfileFile(string baseDir, string name) => Path.Combine(baseDir, name, name);

    /// <summary>Un profilo con questo nome c'e' gia'? (senza distinguere maiuscole e minuscole)</summary>
    public static bool NameTaken(string baseDir, string name)
    {
        if (!Directory.Exists(baseDir)) return false;
        return Directory.GetFileSystemEntries(baseDir).Any(p => string.Equals(Path.GetFileName(p), name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Crea il profilo <paramref name="name"/> con il contenuto di un salvataggio: scrive il nome dentro il file e ricalcola i checksum.
    /// Non sovrascrive mai nulla. Errori: InvalidDataException (non e' un salvataggio), ArgumentException (nome), IOException("exists").
    /// </summary>
    public static string Import(byte[] data, string baseDir, string name)
    {
        if (CareerSave.Check(data) is { } why) throw new InvalidDataException(why);
        if (!SaveService.IsValidProfileName(name)) throw new ArgumentException("name", nameof(name));
        if (NameTaken(baseDir, name)) throw new IOException("exists");

        var copy = (byte[])data.Clone();
        CareerSave.SetName(copy, name);
        CareerSave.RecalculateChecksums(copy);

        string dir = Path.Combine(baseDir, name);
        string file = Path.Combine(dir, name);
        Directory.CreateDirectory(dir);
        try
        {
            using var fs = new FileStream(file, FileMode.CreateNew, FileAccess.Write);
            fs.Write(copy, 0, copy.Length);
        }
        catch
        {
            try { if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); } catch { /* resta una cartella vuota */ }
            throw;
        }
        return file;
    }

    /// <summary>Crea un profilo nuovo e vuoto (nessun progresso, impostazioni grafiche al massimo) dal modello incorporato.</summary>
    public static string CreateBlank(string baseDir, string name) => Import(BlankProfile.Bytes(), baseDir, name);

    public static string Clone(string sourceFile, string baseDir, string newName) =>
        Import(File.ReadAllBytes(sourceFile), baseDir, newName);

    /// <summary>E' un profilo standard del gioco (<base>\<NOME>\<NOME>)? Solo questi si possono eliminare.</summary>
    public static bool IsStandardProfile(string file)
    {
        string? dir = Path.GetDirectoryName(file);
        if (dir == null) return false;
        return string.Equals(Path.GetFileName(dir), Path.GetFileName(file), StringComparison.OrdinalIgnoreCase)
            && IsProfilesBase(Path.GetDirectoryName(dir));
    }

    /// <summary>Elimina la cartella di un profilo dopo averla copiata in BackupRoot. Ritorna la cartella della copia.</summary>
    public static string Delete(string profileFile)
    {
        if (!IsStandardProfile(profileFile)) throw new InvalidOperationException("not standard");
        string dir = Path.GetDirectoryName(profileFile)!;
        string name = Path.GetFileName(dir);
        string backup = Path.Combine(BackupRoot, $"eliminato_{name}_{DateTime.Now:yyyyMMdd_HHmmss}");
        Directory.CreateDirectory(backup);
        foreach (var f in Directory.GetFiles(dir)) File.Copy(f, Path.Combine(backup, Path.GetFileName(f)), overwrite: true);
        Directory.Delete(dir, recursive: true);
        return backup;
    }

    public static void Export(string profileFile, string destination) => File.Copy(profileFile, destination, overwrite: true);

    /// <summary>Un nome proposto per l'importazione: quello scritto nel file, ripulito e accorciato a 7 caratteri.</summary>
    public static string SuggestName(string internalName, string fileName)
    {
        string Clean(string s) => new string(s.Where(c => c is >= ' ' and <= '~' && Path.GetInvalidFileNameChars().All(i => i != c)).ToArray()).Trim();
        string n = Clean(internalName);
        if (n.Length == 0) n = Clean(Path.GetFileNameWithoutExtension(fileName));
        if (n.Length == 0) n = "Profilo";
        return n.Length > 7 ? n[..7] : n;
    }
}
