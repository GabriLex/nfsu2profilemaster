namespace NFSU2ProfileMaster;

public sealed class CareerDialog : Form
{
    private readonly string _path, _profile;
    private readonly byte[] _save;
    private List<RaceEvent> _all;
    private readonly ComboBox _stage = new();
    private readonly NumericUpDown _current = new();
    private readonly CheckBox _done = new();
    private readonly Label _stats = new();
    private readonly CheckedListBox _list = new();
    private List<RaceEvent> _shown = new();
    private readonly Label _kind = new();
    private readonly Dictionary<NumericUpDown, Label> _units = new();
    private NumericUpDown _min = null!, _sec = null!, _cent = null!, _points = null!;
    private Button _write = null!;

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
        ClientSize = new Size(520, 662);
        var bun = Theme.MakeButton(T("CARICA UN ALTRO GLOBALB.BUN...", "LOAD ANOTHER GLOBALB.BUN..."), Theme.TxtWhite, Theme.BtnNorm, Theme.Border, Theme.BtnHov, Theme.BorderLt, 10);
        bun.SetBounds(12, 618, 496, 32);
        bun.Click += (_, _) => PickBun();
        Controls.Add(bun);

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
        _kind.SetBounds(12, 554, 496, 22);
        Controls.Add(_kind);
        NumericUpDown Box(int x, int width, decimal max, string unit)
        {
            var n = new NumericUpDown { Left = x, Top = 582, Width = width, Maximum = max };
            var l = new Label { Text = unit, Left = x + width + 3, Top = 585, AutoSize = true };
            Controls.Add(n); Controls.Add(l);
            _units[n] = l;
            return n;
        }
        _min = Box(12, 56, 999, "min");
        _sec = Box(108, 56, 59, T("sec", "sec"));
        _cent = Box(204, 56, 99, T("cent", "hund"));
        _points = Box(12, 140, 9999999, T("punti", "points"));
        _write = Theme.MakeButton(T("SCRIVI RECORD", "WRITE RECORD"), Theme.TxtWhite, Theme.BtnNorm, Theme.Border, Theme.BtnHov, Theme.BorderLt, 10);
        _write.SetBounds(330, 578, 178, 32);
        _write.Click += (_, _) => SetRecord();
        Controls.Add(_write);
        _list.SelectedIndexChanged += (_, _) => ShowRecord();
        _stage.SelectedIndexChanged += (_, _) => Fill();
        _stage.SelectedIndex = Math.Clamp(CareerService.CurrentStage(_save), 0, 5);
    }

    private void PickBun()
    {
        using var pick = new OpenFileDialog { Title = "GLOBALB.BUN", Filter = "GLOBALB.BUN|*.BUN" };
        if (pick.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            _all = CareerService.LoadEvents(File.ReadAllBytes(pick.FileName));
            BunFinder.Remember(pick.FileName);
            Fill();
        }
        catch (Exception ex)
        {
            ThemedDialog.Show(this, Strings.Get("t_error"),
                T("Questo file non contiene le gare della carriera.\n", "This file has no career races.\n") + ex.Message, DialogKind.Error);
        }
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
        ShowRecord();
        _stats.Text = T("Vinte nel salvataggio  -  ", "Won in save  -  ") + $"{Count("RACE")}   {Count("SPONSOR")}   {Count("URL")}";
    }

    private void ShowRecord()
    {
        var ev = _list.SelectedIndex >= 0 ? _shown[_list.SelectedIndex] : null;
        foreach (var (box, unit) in _units)
            box.Visible = unit.Visible = (box == _points) == (ev?.IsScore == true);
        _write.Enabled = ev != null;
        if (ev == null)
        {
            _kind.Text = T("Clicca una gara per vedere il suo record.", "Click a race to see its record.");
            return;
        }
        uint? value = CareerService.Record(_save, ev);
        _kind.Text = ev.Name + "  -  " + (ev.IsScore ? T("DRIFT: punteggio", "DRIFT: score") : T("GARA A TEMPO", "TIMED RACE")) +
            (value == null ? T("  (nessun record salvato)", "  (no saved record)") : "");
        uint v = value ?? 0;
        long cs = v / 40;                       // 1/4000 s -> centesimi
        _points.Value = ev.IsScore ? Math.Min(v, 9999999) : 0;
        _min.Value = Math.Min(cs / 6000, 999);
        _sec.Value = cs / 100 % 60;
        _cent.Value = cs % 100;
    }

    private void SetRecord()
    {
        if (_list.SelectedIndex < 0) return;
        var ev = _shown[_list.SelectedIndex];
        uint value = ev.IsScore ? (uint)_points.Value
            : (uint)((_min.Value * 6000 + _sec.Value * 100 + _cent.Value) * 40);
        if (value == 0)
        {
            ThemedDialog.Show(this, Strings.Get("t_error"), ev.IsScore
                ? T("Inserisci un punteggio maggiore di 0.", "Enter a score above 0.")
                : T("Inserisci un tempo maggiore di 0: minuti, secondi, centesimi.", "Enter a time above 0: minutes, seconds, hundredths."), DialogKind.Error);
            return;
        }
        try
        {
            var copy = (byte[])_save.Clone();
            CareerService.SetRecord(copy, ev, value);
            SaveService.BackupToDesktop(_path, $"{_profile}_record_{DateTime.Now:yyyyMMdd_HHmmss}");
            File.WriteAllBytes(_path, copy);
            copy.CopyTo(_save, 0);
            ShowRecord();
            ThemedDialog.Show(this, Strings.Get("t_done"), T("Record salvato per ", "Record saved for ") + ev.Name, DialogKind.Info);
        }
        catch (Exception ex)
        {
            ThemedDialog.Show(this, Strings.Get("t_error"),
                T("Record NON salvato.\n", "Record NOT saved.\n") + ex.Message, DialogKind.Error);
        }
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
