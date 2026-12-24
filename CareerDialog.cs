namespace NFSU2ProfileMaster;

public sealed class CareerDialog : Form
{
    private readonly string _path, _profile;
    private readonly byte[] _save;
    private readonly List<RaceEvent> _all;
    private readonly ComboBox _stage = new();
    private readonly NumericUpDown _current = new();
    private readonly CheckBox _done = new();
    private readonly Label _stats = new();
    private readonly CheckedListBox _list = new();
    private List<RaceEvent> _shown = new();

    private static string T(string it, string en) => Strings.Current == "IT" ? it : en;

    public CareerDialog(string path, string profile, List<RaceEvent> events)
    {
        _path = path; _profile = profile; _all = events;
        _save = File.ReadAllBytes(path);
        if (CareerSave.Check(_save) != null || _save.Length < CareerLayout.ProfileSize) throw new InvalidDataException("save");
        Text = T("Carriera", "Career") + " - " + profile;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Bg; ForeColor = Theme.TxtWhite; Font = Theme.Impact(10);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(520, 560);

        _stage.SetBounds(12, 12, 140, 28);
        _stage.DropDownStyle = ComboBoxStyle.DropDownList;
        for (int i = 0; i < 6; i++) _stage.Items.Add(i == 0 ? "Intro" : $"Stage {i}");
        _done.SetBounds(166, 12, 150, 28);
        _done.Text = T("Stage completato", "Stage completed");
        var label = new Label { Text = T("Stage attuale (6 = finita)", "Current stage (6 = finished)"), Left = 320, Top = 16, Width = 130, Height = 28 };
        _current.SetBounds(454, 12, 54, 28);
        _current.Maximum = 6;
        _current.Value = Math.Clamp(CareerService.CurrentStage(_save), 0, 6);
        _stats.SetBounds(12, 48, 496, 40);
        _list.SetBounds(12, 92, 496, 416);
        _list.CheckOnClick = true; _list.IntegralHeight = false;
        _list.BackColor = Theme.PanelBg; _list.ForeColor = Theme.TxtWhite;
        Controls.AddRange(new Control[] { _stage, _done, label, _current, _stats, _list });
        Add(T("Tutte / nessuna", "All / none"), 12, () =>
        {
            bool on = _list.CheckedItems.Count < _list.Items.Count;
            for (int i = 0; i < _list.Items.Count; i++) _list.SetItemChecked(i, on);
        });
        Add(T("SALVA QUESTO STAGE", "SAVE THIS STAGE"), 266, Apply);
        _stage.SelectedIndexChanged += (_, _) => Fill();
        _stage.SelectedIndex = Math.Clamp(CareerService.CurrentStage(_save), 0, 5);
    }

    private void Add(string text, int x, Action click)
    {
        var b = Theme.MakeButton(text, Theme.TxtWhite, Theme.BtnNorm, Theme.Border, Theme.BtnHov, Theme.BorderLt, 10);
        b.SetBounds(x, 516, 242, 32);
        b.Click += (_, _) => click();
        Controls.Add(b);
    }

    private void Fill()
    {
        int s = _stage.SelectedIndex;
        _shown = _all.Where(e => e.Stage == s).ToList();
        _list.Items.Clear();
        foreach (var e in _shown) _list.Items.Add($"{e.Type,-8} {e.Name}   ${e.Prize}", CareerService.Won(_save, e));
        _done.Checked = CareerService.StageDone(_save, s);
        string Count(string type) => $"{type}: {_shown.Count(e => e.Type == type && CareerService.Won(_save, e))}/{_shown.Count(e => e.Type == type)}";
        _stats.Text = T("Vinte nel salvataggio  -  ", "Won in save  -  ") + $"{Count("RACE")}   {Count("SPONSOR")}   {Count("URL")}";
    }

    private void Apply()
    {
        try
        {
            var won = _list.CheckedIndices.Cast<int>().Select(i => _shown[i].Hash).ToHashSet();
            var copy = (byte[])_save.Clone();
            CareerService.Apply(copy, _all, _stage.SelectedIndex, won, _done.Checked, (int)_current.Value);
            SaveService.BackupToDesktop(_path, $"{_profile}_carriera_{DateTime.Now:yyyyMMdd_HHmmss}");
            File.WriteAllBytes(_path, copy);
            copy.CopyTo(_save, 0);
            Fill();
            ThemedDialog.Show(this, Strings.Get("t_done"), T("Salvato (backup sul Desktop).", "Saved (backup on the Desktop)."), DialogKind.Info);
        }
        catch (Exception ex) { ThemedDialog.Show(this, Strings.Get("t_error"), ex.Message, DialogKind.Error); }
    }
}
