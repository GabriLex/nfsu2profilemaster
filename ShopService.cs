using System.Buffers.Binary;

namespace NFSU2ProfileMaster;

/// <summary>I 18 negozi nascosti (tabella 0x34A12 di GLOBALB.BUN). Scoperto = byte +4 dell'evento a 1.</summary>
public static class ShopService
{
    private const int CountOff = 0xA179, Events = 0xA17D;
    private static readonly uint[] Hidden = Array.ConvertAll(
        "98900619 af106d9e b88bd8c1 bcd35c47 bf965ddc cb1b31d5 d5b35b4f d5b35b50 2033ae7c 2033ae7d 2b9ff067 351b5b8a 3785af31 3785af32 4e79cd0a 5fe3504c 5fe3504d 611b814a".Split(' '), h => Convert.ToUInt32(h, 16));

    public static int Total => Hidden.Length;

    private static int Find(byte[] save, uint hash)
    {
        int n = (int)Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(save.AsSpan(CountOff)), 384u);
        for (int i = 0; i < n; i++)
            if (BinaryPrimitives.ReadUInt32LittleEndian(save.AsSpan(Events + 8 * i)) == hash) return Events + 8 * i;
        return -1;
    }

    public static int Discovered(byte[] save) => Hidden.Count(h => Find(save, h) is var o && o >= 0 && save[o + 4] == 1);

    public static void DiscoverAll(byte[] save)
    {
        foreach (uint h in Hidden)
        {
            int o = Find(save, h);
            if (o < 0)
            {
                int n = (int)BinaryPrimitives.ReadUInt32LittleEndian(save.AsSpan(CountOff));
                if (n >= 384) throw new InvalidDataException("Tabella eventi piena / event table full.");
                o = Events + 8 * n;
                save.AsSpan(o, 8).Clear();
                BinaryPrimitives.WriteUInt32LittleEndian(save.AsSpan(o), h);
                BinaryPrimitives.WriteInt32LittleEndian(save.AsSpan(CountOff), n + 1);
            }
            save[o + 4] = 1;
        }
        CareerSave.RecalculateChecksums(save);
    }
}
