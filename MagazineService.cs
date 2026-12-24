// Copertine di NFSU2: <base>\<PROFILO> Magazine N\<PROFILO> Magazine N (512x512 BGRA dopo 36 byte).
// La foto (auto e posa) e' gia' dentro l'immagine: per cambiare auto si cambia immagine.
using System.Buffers.Binary;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace NFSU2ProfileMaster;

public static class MagazineService
{
    public const int Count = 30, Side = 512;
    private const int DataOff = 0x24, FileLen = DataOff + Side * Side * 4;
    private const int EventCount = 0xA179, Events = 0xA17D, MaxEvents = 384;

    // Hash dei 30 servizi fotografici. Ordine: Magazine 1-20 poi DVD 1-10 (tabella 0x34A16 di GLOBALB.BUN).
    private static readonly uint[] Goals = Array.ConvertAll(
        "b0dedbef 255b4cf0 bd1401d0 319072d1 a60ce3d2 1a8954d3 c94927b1 3dc598b2 b24209b3 26be7ab4 9b3aebb5 0fb75cb6 d57e4d92 49fabe93 be772f94 32f3a095 a7701196 1bec8297 9068f398 04e56499 89540371 d64e4032 d64e4033 23487cf3 23487cf4 23487cf5 7042b9b4 7042b9b5 7042b9b6 7042b9b7".Split(' '), h => Convert.ToUInt32(h, 16));

    public static string Label(int i) => i < 20 ? $"Magazine {i + 1}" : $"DVD {i - 19}";

    public static string CoverFile(string baseDir, string profile, int i)
    {
        string dir = i < 20 ? Label(i) : $"Dvd {i - 19}";
        return Path.Combine(baseDir, $"{profile} {dir}", $"{profile} {Label(i)}");
    }

    public static bool IsCover(byte[] d) => d.Length == FileLen && CareerSave.Check(d) == null;

    /// <summary>Profili (prefissi) che hanno copertine dentro una cartella.</summary>
    public static List<string> SetsIn(string dir) =>
        !Directory.Exists(dir) ? new() : Directory.GetDirectories(dir)
            .Select(d => Path.GetFileName(d))
            .Select(n => (n, at: Math.Max(n.LastIndexOf(" Magazine ", StringComparison.OrdinalIgnoreCase),
                                          n.LastIndexOf(" Dvd ", StringComparison.OrdinalIgnoreCase))))
            .Where(x => x.at > 0).Select(x => x.n[..x.at]).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    private static string UndoDir(string baseDir, string profile) =>
        Path.Combine(ProfileTools.BackupRoot, $"annulla_{profile}_{Nfsu2Crc.Compute(System.Text.Encoding.UTF8.GetBytes(baseDir), 0, System.Text.Encoding.UTF8.GetByteCount(baseDir)):x8}");

    /// <summary>Rimette copertine e servizi com'erano prima delle modifiche. False se non c'e' nulla da annullare.</summary>
    public static bool Undo(string baseDir, string profile, string savePath)
    {
        string undo = UndoDir(baseDir, profile);
        if (!Directory.Exists(undo)) return false;
        string goals = Path.Combine(undo, "goals.txt");
        if (File.Exists(goals))
        {
            var save = File.ReadAllBytes(savePath);
            SetGoals(save, File.ReadAllLines(goals).Select(l => l.Split(' '))
                .Select(p => (Convert.ToUInt32(p[0], 16), Convert.FromHexString(p[1]))));
            File.WriteAllBytes(savePath, save);
        }
        for (int i = 0; i < Count; i++)
        {
            string file = CoverFile(baseDir, profile, i), old = Path.Combine(undo, $"{i}.old");
            if (File.Exists(old)) File.Copy(old, file, overwrite: true);
            else if (File.Exists(Path.Combine(undo, $"{i}.new"))) File.Delete(file);
        }
        Directory.Delete(undo, recursive: true);
        return true;
    }

    /// <summary>Scrive i tre byte di stato dei servizi indicati (le voci assenti vengono saltate).</summary>
    private static void SetGoals(byte[] save, IEnumerable<(uint Hash, byte[] State)> goals)
    {
        int n = Math.Clamp(BinaryPrimitives.ReadInt32LittleEndian(save.AsSpan(EventCount)), 0, MaxEvents);
        foreach (var (hash, state) in goals)
            for (int i = 0; i < n; i++)
                if (BinaryPrimitives.ReadUInt32LittleEndian(save.AsSpan(Events + 8 * i)) == hash)
                    state.CopyTo(save, Events + 8 * i + 4);
        CareerSave.RecalculateChecksums(save);
    }

    /// <summary>Rimette da fare tutti i 30 servizi, per rifarli in gioco con la propria auto.</summary>
    public static void ResetGoals(byte[] save)
    {
        if (CareerSave.Check(save) != null || save.Length < CareerLayout.ProfileSize) throw new InvalidDataException("save");
        SetGoals(save, Goals.Select(h => (h, new byte[3])));
    }

    /// <summary>Scrive una copertina; quella esistente viene copiata in BackupRoot.</summary>
    public static void Write(string baseDir, string profile, int i, byte[] cover)
    {
        if (!IsCover(cover)) throw new InvalidDataException(Label(i));
        string file = CoverFile(baseDir, profile, i);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string undo = UndoDir(baseDir, profile);
        Directory.CreateDirectory(undo);
        string old = Path.Combine(undo, $"{i}.old"), added = Path.Combine(undo, $"{i}.new");
        if (!File.Exists(old) && !File.Exists(added))     // conta solo lo stato originale
        {
            if (File.Exists(file)) File.Copy(file, old);
            else File.WriteAllText(added, "");
        }
        File.WriteAllBytes(file, cover);
    }

    /// <summary>Crea una copertina da un'immagine qualsiasi (ritaglio quadrato al centro).</summary>
    public static byte[] FromImage(string path)
    {
        using var src = Image.FromFile(path);
        using var bmp = new Bitmap(Side, Side, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            int s = Math.Min(src.Width, src.Height);
            g.DrawImage(src, new Rectangle(0, 0, Side, Side),
                new Rectangle((src.Width - s) / 2, (src.Height - s) / 2, s, s), GraphicsUnit.Pixel);
        }
        var d = new byte[FileLen];
        CareerLayout.Magic.CopyTo(d, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(d.AsSpan(4), FileLen);
        BinaryPrimitives.WriteUInt32LittleEndian(d.AsSpan(8), 8);
        BinaryPrimitives.WriteUInt32LittleEndian(d.AsSpan(12), Side * Side * 4);
        Convert.FromHexString("0d01000000001000").CopyTo(d, 0x1C);
        var bits = bmp.LockBits(new Rectangle(0, 0, Side, Side), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try { Marshal.Copy(bits.Scan0, d, DataOff, Side * Side * 4); }
        finally { bmp.UnlockBits(bits); }
        for (int p = DataOff + 3; p < d.Length; p += 4) d[p] = 255;
        CareerSave.RecalculateChecksums(d);
        return d;
    }

    public static Bitmap Preview(byte[] cover)
    {
        var bmp = new Bitmap(Side, Side, PixelFormat.Format32bppRgb);
        var bits = bmp.LockBits(new Rectangle(0, 0, Side, Side), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
        try { Marshal.Copy(cover, DataOff, bits.Scan0, Side * Side * 4); }
        finally { bmp.UnlockBits(bits); }
        return bmp;
    }

    /// <summary>Segna completati i servizi delle copertine indicate (non ne toglie mai).</summary>
    public static void CompleteGoals(byte[] save, IReadOnlyCollection<int> covers, string baseDir, string profile)
    {
        if (CareerSave.Check(save) != null || save.Length < CareerLayout.ProfileSize) throw new InvalidDataException("save");
        int n = BinaryPrimitives.ReadInt32LittleEndian(save.AsSpan(EventCount));
        if (n is < 0 or > MaxEvents) throw new InvalidDataException("events");
        int Find(uint hash)
        {
            for (int i = 0; i < n; i++)
                if (BinaryPrimitives.ReadUInt32LittleEndian(save.AsSpan(Events + 8 * i)) == hash) return Events + 8 * i;
            return -1;
        }
        foreach (uint h in covers.Select(c => Goals[c]))
        {
            int o = Find(h);
            if (o >= 0 && save[o + 4] == 2) continue;
            if (o < 0)
            {
                if (n >= MaxEvents) throw new InvalidDataException("events full");
                o = Events + 8 * n++;
                save.AsSpan(o, 8).Clear();
                BinaryPrimitives.WriteUInt32LittleEndian(save.AsSpan(o), h);
            }
            string undo = UndoDir(baseDir, profile);
            Directory.CreateDirectory(undo);
            File.AppendAllText(Path.Combine(undo, "goals.txt"), $"{h:x8} {Convert.ToHexString(save, o + 4, 3)}\n");
            save[o + 4] = 2; save[o + 5] = 1; save[o + 6] = 1;
        }
        BinaryPrimitives.WriteInt32LittleEndian(save.AsSpan(EventCount), n);
        CareerSave.RecalculateChecksums(save);
    }
}
