// Statistiche di carriera: gare definite in GLOBAL\GLOBALB.BUN, risultati nel salvataggio.
using System.Buffers.Binary;
using System.Text;

namespace NFSU2ProfileMaster;

public sealed record RaceEvent(uint Hash, string Name, int Stage, int Kind, bool InSet35, uint Prize,
    uint RecordKey, int Discipline)
{
    public bool IsScore => Discipline == 5;     // drift: punti, altrimenti tempo

    public string Type => Kind == 1 ? "URL" : Kind == 2 ? "SPONSOR" : "RACE";
}

public static class CareerService
{
    private const int StageOff = 0xA175, CountOff = 0xA179, Events = 0xA17D;
    private const int Records = 0x9962, RecordSize = 0x101, DoneRel = 0xFC;
    private static uint U32(byte[] d, int o) => BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(o));
    private static void SetU32(byte[] d, int o, uint v) => BinaryPrimitives.WriteUInt32LittleEndian(d.AsSpan(o), v);

    public static List<RaceEvent> LoadEvents(byte[] bun)
    {
        byte[]? events = null, names = null;
        void Walk(int a, int end)
        {
            while (a + 8 <= end)
            {
                uint id = U32(bun, a);
                int n = (int)U32(bun, a + 4);
                if (n < 0 || n > end - a - 8) return;
                if ((id & 0x80000000) != 0) Walk(a + 8, a + 8 + n);
                else if (id == 0x34A11) events ??= bun.AsSpan(a + 8, n).ToArray();   // il primo e' la carriera
                else if (id == 0x34A1D) names ??= bun.AsSpan(a + 8, n).ToArray();
                a += 8 + n;
            }
        }
        Walk(0, bun.Length);
        if (events == null || names == null) throw new InvalidDataException("GLOBALB.BUN");
        var list = new List<RaceEvent>();
        for (int o = events.Length % 136; o < events.Length; o += 136)
        {
            int s = BinaryPrimitives.ReadUInt16LittleEndian(events.AsSpan(o));
            int e = Array.IndexOf(names, (byte)0, s);
            list.Add(new RaceEvent(U32(events, o + 8), Encoding.ASCII.GetString(names, s, e - s),
                events[o + 0x37], events[o + 0x34], events[o + 0x34] == 3 && events[o + 0x0D] != 1, U32(events, o + 0x30),
                (uint)(BinaryPrimitives.ReadUInt16LittleEndian(events.AsSpan(o + 0x18)) | events[o + 0x1B] << 16), events[o + 0x0F]));
        }
        return list;
    }

    public static int CurrentStage(byte[] save) => (int)U32(save, StageOff);
    public static bool StageDone(byte[] save, int stage) => save[Records + stage * RecordSize + DoneRel] != 0;

    private static int Find(byte[] save, uint hash)
    {
        int n = (int)Math.Min(U32(save, CountOff), 384);
        for (int i = 0; i < n; i++)
            if (U32(save, Events + 8 * i) == hash) return Events + 8 * i;
        return -1;
    }

    public static bool Won(byte[] save, RaceEvent ev) => Find(save, ev.Hash) is var o && o >= 0 && save[o + 6] == 1;

    // Record: 330 coppie (pista, valore). Tempi in 1/4000 di secondo, drift in punti.
    private const int Best = 0xC755, BestEnd = 0xD1A5;

    private static int BestSlot(byte[] save, uint key)
    {
        for (int o = Best; o < BestEnd; o += 8)
            if (U32(save, o) == key) return o;
        return -1;
    }

    /// <summary>Record salvato (punti per il drift, altrimenti 1/4000 di secondo), o null.</summary>
    public static uint? Record(byte[] save, RaceEvent ev) =>
        BestSlot(save, ev.RecordKey) is var o && o >= 0 ? U32(save, o + 4) : null;

    /// <summary>Scrive il record, creando la voce se manca.</summary>
    public static void SetRecord(byte[] save, RaceEvent ev, uint value)
    {
        if (ev.RecordKey == 0) throw new InvalidDataException("Gara senza pista / race has no track.");
        int o = BestSlot(save, ev.RecordKey);
        if (o < 0) o = BestSlot(save, 0);
        if (o < 0) throw new InvalidDataException("Tabella record piena / record table full.");
        SetU32(save, o, ev.RecordKey);
        SetU32(save, o + 4, value);
        CareerSave.RecalculateChecksums(save);
    }

    /// <summary>Applica a una fase: gare vinte, raccolte URL/sponsor/gare, fase completata.</summary>
    public static void Apply(byte[] save, List<RaceEvent> all, int stage, ISet<uint> won, bool done, int current)
    {
        var mine = all.Where(e => e.Stage == stage).ToList();
        foreach (var ev in mine)
        {
            int o = Find(save, ev.Hash);
            bool want = won.Contains(ev.Hash);
            if (o < 0)
            {
                if (!want) continue;
                int n = (int)U32(save, CountOff);
                if (n >= 384) throw new InvalidDataException("events full");
                o = Events + 8 * n;
                save.AsSpan(o, 8).Clear();
                SetU32(save, o, ev.Hash);
                SetU32(save, CountOff, (uint)n + 1);
            }
            if (want) { save[o + 4] = Math.Max(save[o + 4], (byte)1); save[o + 6] = 1; }
            else if (save[o + 6] == 1) save[o + 6] = 0;
        }
        int rec = Records + stage * RecordSize;
        void Fill(int rel, int size, Func<RaceEvent, bool> kind)
        {
            var valid = mine.Where(e => kind(e) && won.Contains(e.Hash)).Select(e => e.Hash).ToList();
            var keep = Enumerable.Range(0, size).Select(i => U32(save, rec + rel + 4 * i)).Where(valid.Contains);
            var set = keep.Concat(valid).Distinct().Take(size).ToList();
            for (int i = 0; i < size; i++) SetU32(save, rec + rel + 4 * i, i < set.Count ? set[i] : 0);
        }
        Fill(0x00, 35, e => e.InSet35);
        Fill(0x8C, 4, e => e.Kind == 1);
        Fill(0x9C, 10, e => e.Kind == 2);
        save[rec + DoneRel] = (byte)(done ? 1 : 0);
        SetU32(save, StageOff, (uint)current);
        CareerSave.RecalculateChecksums(save);
    }
}
