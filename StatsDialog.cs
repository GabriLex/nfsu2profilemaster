using System.Text;

namespace NFSU2ProfileMaster;

/// <summary>Statistiche per stage (reputazione, gare, sponsor) e copertine vinte.</summary>
public sealed class StatsDialog : Form
{
    private const int Records = 0x9962, RecordSize = 0x101, Rep = 0xE0, Races = 0xE4, Sponsor = 0xE8;

    private static readonly string[] Sponsors = ("- STREETGLOW EUROLITE EDELBROCK TOYO YOKOHAMA BRIDE PIAA ALPINE OZ_WHEELS NITROUS_EXPRESS " +
        "KENWOOD SPARCO NOS ENKEI BREMBO KONIG BILSTEIN STILLEN NEUSPEED GREDDY").Split(' ');

    // Hash del gioco: h = h*33 + c, partendo da 0xFFFFFFFF
    private static uint Hash(string s) => Encoding.ASCII.GetBytes(s).Aggregate(uint.MaxValue, (h, c) => unchecked(h * 33 + c));

    private static string T(string it, string en) => Strings.Current == "IT" ? it : en;

    public StatsDialog(string path, string profile)
    {
        var save = File.ReadAllBytes(path);
        if (CareerSave.Check(save) != null || save.Length < CareerLayout.ProfileSize) throw new InvalidDataException("save");
        Text = T("Statistiche", "Statistics") + " - " + profile;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Bg; ForeColor = Theme.TxtWhite; Font = Theme.Impact(10);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(520, 444);

        void Label(string text, int x, int y) => Controls.Add(new Label { Text = text, Left = x, Top = y, AutoSize = true });
        NumericUpDown Number(int x, int y, decimal value, decimal max)
        {
            var n = new NumericUpDown { Left = x, Top = y, Width = 100, Maximum = max, Value = Math.Clamp(value, 0, max) };
            Controls.Add(n);
            return n;
        }

        Label(T("Reputazione", "Reputation"), 90, 12);
        Label(T("Gare vinte", "Races won"), 200, 12);
        Label(T("Sponsor firmato", "Signed sponsor"), 312, 12);
        var rows = new List<(int Rec, NumericUpDown Rep, NumericUpDown Races, ComboBox Sponsor, decimal OldRep, decimal OldRaces, int OldSponsor)>();
        for (int stage = 1; stage <= 5; stage++)
        {
            int rec = Records + stage * RecordSize, y = 8 + stage * 34;
            Label($"Stage {stage}", 12, y + 3);
            float rep = BitConverter.ToSingle(save, rec + Rep);
            var r = Number(90, y, float.IsFinite(rep) && rep is >= 0 and < 1e7f ? (decimal)rep : 0, 9999999);
            var n = Number(200, y, BitConverter.ToUInt32(save, rec + Races), 999);
            var c = new ComboBox { Left = 312, Top = y, Width = 196, DropDownStyle = ComboBoxStyle.DropDownList };
            c.Items.AddRange(Sponsors);
            uint signed = BitConverter.ToUInt32(save, rec + Sponsor);
            int index = signed == 0 ? 0 : Array.FindIndex(Sponsors, s => Hash(s) == signed);
            c.SelectedIndex = index;              // -1: valore sconosciuto, resta com'e'
            Controls.Add(c);
            rows.Add((rec, r, n, c, r.Value, n.Value, index));
        }

        // Bank, gare disputate e spesa per ciascuna delle 5 auto della carriera
        var general = new List<(int Off, NumericUpDown Box, decimal Old)>();
        void Field(string text, int off, int x, int y)
        {
            Label(text, x, y + 3);
            var box = Number(x + 120, y, BitConverter.ToUInt32(save, off), int.MaxValue);
            general.Add((off, box, box.Value));
        }
        Field("Bank", 0xA16A, 12, 214);
        Field(T("Gare disputate", "Races entered"), 0xA16F, 270, 214);
        for (int car = 0; car < 5; car++)
            Field(T($"Speso auto {car + 1}", $"Spent car {car + 1}"), 0x5870 + car * 0x7F2 + 0x6BE,
                  car % 2 == 0 ? 12 : 270, 248 + car / 2 * 34);

        var shops = Theme.MakeButton("", Theme.TxtWhite, Theme.BtnNorm, Theme.Border, Theme.BtnHov, Theme.BorderLt, 10);
        shops.SetBounds(12, 356, 496, 32);
        void ShopText() => shops.Text = T("SCOPRI I NEGOZI NASCOSTI", "DISCOVER HIDDEN SHOPS") +
            $"  ({ShopService.Discovered(save)}/{ShopService.Total})";
        ShopText();
        shops.Click += (_, _) =>
        {
            try { ShopService.DiscoverAll(save); ShopText(); }   // si scrive con SALVA
            catch (Exception ex) { ThemedDialog.Show(this, Strings.Get("t_error"), ex.Message, DialogKind.Error); }
        };
        Controls.Add(shops);

        var ok = Theme.MakeButton(T("SALVA", "SAVE"), Theme.TxtWhite, Theme.BtnNorm, Theme.Border, Theme.BtnHov, Theme.BorderLt, 11);
        ok.SetBounds(12, 396, 496, 36);
        ok.Click += (_, _) =>
        {
            try
            {
                foreach (var x in rows)      // scrivo solo i campi cambiati
                {
                    if (x.Rep.Value != x.OldRep) BitConverter.GetBytes((float)x.Rep.Value).CopyTo(save, x.Rec + Rep);
                    if (x.Races.Value != x.OldRaces) BitConverter.GetBytes((uint)x.Races.Value).CopyTo(save, x.Rec + Races);
                    int i = x.Sponsor.SelectedIndex;
                    if (i != x.OldSponsor && i >= 0) BitConverter.GetBytes(i == 0 ? 0u : Hash(Sponsors[i])).CopyTo(save, x.Rec + Sponsor);
                }
                foreach (var g in general)
                    if (g.Box.Value != g.Old) BitConverter.GetBytes((uint)g.Box.Value).CopyTo(save, g.Off);
                CareerSave.RecalculateChecksums(save);
                SaveService.BackupToDesktop(path, $"{profile}_statistiche_{DateTime.Now:yyyyMMdd_HHmmss}");
                File.WriteAllBytes(path, save);
                Close();
            }
            catch (Exception ex) { ThemedDialog.Show(this, Strings.Get("t_error"), ex.Message, DialogKind.Error); }
        };
        Controls.Add(ok);
    }
}
