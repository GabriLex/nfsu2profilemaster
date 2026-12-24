namespace NFSU2ProfileMaster;

/// <summary>Copertine una per una: si sceglie il set (quindi l'auto) o un'immagine propria.</summary>
public sealed class MagazineDialog : Form
{
    private readonly string _save, _profile, _base;
    private readonly CheckedListBox _list = new();
    private readonly ComboBox _sets = new();
    private readonly PictureBox _view = new();
    private readonly CheckBox _goals = new();
    private readonly List<(string Dir, string Prefix)> _sources = new();

    private static string Library => Path.Combine(AppContext.BaseDirectory, "Copertine");

    private static string T(string it, string en) => Strings.Current == "IT" ? it : en;

    public MagazineDialog(string savePath)
    {
        _save = savePath;
        _profile = Path.GetFileName(savePath);
        _base = Path.GetDirectoryName(Path.GetDirectoryName(savePath)!)!;

        Text = T("Copertine magazine e DVD", "Magazine and DVD covers") + " - " + _profile;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Bg;
        ForeColor = Theme.TxtWhite;
        Font = Theme.Impact(10);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(600, 532);

        _list.SetBounds(12, 52, 250, 340);
        _list.CheckOnClick = true;
        _list.IntegralHeight = false;
        _list.BackColor = Theme.PanelBg;
        _list.ForeColor = Theme.TxtWhite;
        _sets.SetBounds(12, 12, 400, 28);
        _sets.DropDownStyle = ComboBoxStyle.DropDownList;
        _view.SetBounds(274, 52, 314, 314);
        _view.SizeMode = PictureBoxSizeMode.Zoom;
        _goals.SetBounds(274, 370, 314, 30);
        _goals.Text = T("Segna anche i servizi completati", "Also mark photo goals done");
        _goals.Checked = true;
        Controls.AddRange(new Control[] { _list, _sets, _view, _goals });

        Add(T("Cartella...", "Folder..."), 424, 10, 164, PickFolder);
        Add(T("Tutte / nessuna", "All / none"), 12, 406, 180, ToggleAll);
        Add(T("Immagine per questa...", "Image for this one..."), 208, 406, 190, FromImage);
        Add(T("SBLOCCA SELEZIONATE", "UNLOCK SELECTED"), 414, 406, 174, Unlock);

        Add(T("ANNULLA MODIFICHE", "UNDO CHANGES"), 12, 448, 282, UndoAll);
        Add(T("Rifai i 30 servizi in gioco", "Redo the 30 shoots in game"), 306, 448, 282, Redo);

        Add(T("SALVA LE MIE COPERTINE COME NUOVO SET (AUTO)", "SAVE MY COVERS AS A NEW SET (CAR)"), 12, 488, 576, SaveSet);

        for (int i = 0; i < MagazineService.Count; i++) _list.Items.Add(Row(i));
        _list.SelectedIndexChanged += (_, _) => ShowPreview();
        _sets.SelectedIndexChanged += (_, _) => ShowPreview();
        // prima la libreria accanto al programma, poi i profili del gioco
        if (Directory.Exists(Library))
        {
            AddSets(Library);
            foreach (var dir in Directory.GetDirectories(Library)) AddSets(dir);
        }
        AddSets(_base);
        _list.SelectedIndex = 0;
    }

    private void Add(string text, int x, int y, int w, Action click)
    {
        var b = Theme.MakeButton(text, Theme.TxtWhite, Theme.BtnNorm, Theme.Border, Theme.BtnHov, Theme.BorderLt, 10);
        b.SetBounds(x, y, w, 32);
        b.Click += (_, _) => Safe(click);
        Controls.Add(b);
    }

    private void Safe(Action a)
    {
        try { a(); }
        catch (Exception ex) { ThemedDialog.Show(this, Strings.Get("t_error"), ex.Message, DialogKind.Error); }
    }

    private string Row(int i) => MagazineService.Label(i) +
        (File.Exists(MagazineService.CoverFile(_base, _profile, i)) ? T("   (presente)", "   (installed)") : "");

    private void AddSets(string dir)
    {
        foreach (var prefix in MagazineService.SetsIn(dir))
        {
            _sources.Add((dir, prefix));
            _sets.Items.Add($"Set: {prefix}   [{Path.GetFileName(dir)}]");
        }
        if (_sets.SelectedIndex < 0 && _sets.Items.Count > 0) _sets.SelectedIndex = 0;
    }

    private void SaveSet()
    {
        var files = Enumerable.Range(0, MagazineService.Count)
            .Select(i => (i, file: MagazineService.CoverFile(_base, _profile, i)))
            .Where(x => File.Exists(x.file)).ToList();
        if (files.Count == 0) throw new InvalidOperationException(T("Questo profilo non ha copertine.", "This profile has no covers."));

        using var ask = new Form
        {
            Text = T("Nome del set (per esempio l'auto)", "Set name (e.g. the car)"), ClientSize = new Size(320, 90),
            FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
            MaximizeBox = false, MinimizeBox = false
        };
        var box = new TextBox { Left = 12, Top = 14, Width = 296 };
        var ok = new Button { Text = "OK", Left = 228, Top = 50, Width = 80, DialogResult = DialogResult.OK };
        ask.Controls.Add(box);
        ask.Controls.Add(ok);
        ask.AcceptButton = ok;
        if (ask.ShowDialog(this) != DialogResult.OK) return;
        string name = box.Text.Trim();
        if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.EndsWith('.'))
            throw new InvalidOperationException(T("Nome non valido: usa lettere e numeri.", "Invalid name: use letters and digits."));
        string dir = Path.Combine(Library, name);
        if (Directory.Exists(dir)) throw new InvalidOperationException(T("Esiste gia' un set con questo nome.", "A set with this name already exists."));

        foreach (var (i, file) in files)
        {
            string target = MagazineService.CoverFile(dir, name, i);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
        AddSets(dir);
        ThemedDialog.Show(this, Strings.Get("t_done"), T($"Set \"{name}\": {files.Count} copertine.", $"Set \"{name}\": {files.Count} covers."), DialogKind.Info);
    }

    private void PickFolder()
    {
        using var dlg = new FolderBrowserDialog();
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        int before = _sets.Items.Count;
        AddSets(dlg.SelectedPath);
        if (_sets.Items.Count > before) _sets.SelectedIndex = before;
        else throw new InvalidDataException(T("Nessuna copertina in questa cartella.", "No covers in this folder."));
    }

    private byte[]? Source(int i)
    {
        if (_sets.SelectedIndex < 0) return null;
        var (dir, prefix) = _sources[_sets.SelectedIndex];
        string f = MagazineService.CoverFile(dir, prefix, i);
        return File.Exists(f) && new FileInfo(f).Length < 2_000_000 ? File.ReadAllBytes(f) : null;
    }

    private void ShowPreview() => Safe(() =>
    {
        if (_list.SelectedIndex < 0) return;
        var d = Source(_list.SelectedIndex);
        _view.Image?.Dispose();
        _view.Image = d != null && MagazineService.IsCover(d) ? MagazineService.Preview(d) : null;
    });

    private void ToggleAll()
    {
        bool on = _list.CheckedItems.Count < _list.Items.Count;
        for (int i = 0; i < _list.Items.Count; i++) _list.SetItemChecked(i, on);
    }

    private void FromImage()
    {
        int i = _list.SelectedIndex;
        if (i < 0) return;
        using var dlg = new OpenFileDialog { Filter = "PNG, JPG, BMP|*.png;*.jpg;*.jpeg;*.bmp" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        MagazineService.Write(_base, _profile, i, MagazineService.FromImage(dlg.FileName));
        Finish(new[] { i });
    }

    private bool Confirm(string text) =>
        MessageBox.Show(this, text + T("\n\nIl gioco deve essere chiuso.", "\n\nThe game must be closed."),
            Text, MessageBoxButtons.YesNo) == DialogResult.Yes;

    private void UndoAll()
    {
        if (!Confirm(T("Rimettere copertine e servizi com'erano?", "Restore covers and shoots?"))) return;
        if (!MagazineService.Undo(_base, _profile, _save))
            throw new InvalidOperationException(T("Nessuna modifica da annullare.", "Nothing to undo."));
        for (int i = 0; i < MagazineService.Count; i++) _list.Items[i] = Row(i);
    }

    private void Redo()
    {
        if (!Confirm(T("Rimettere DA FARE tutti i 30 servizi, anche quelli fatti da te?", "Mark all 30 shoots as NOT done, including yours?"))) return;
        SaveService.BackupToDesktop(_save, _profile + "_prima_di_rifare");
        var save = File.ReadAllBytes(_save);
        MagazineService.ResetGoals(save);
        File.WriteAllBytes(_save, save);
    }

    private void Unlock()
    {
        var written = new List<int>();
        foreach (int i in _list.CheckedIndices.Cast<int>().ToArray())
            if (Source(i) is { } d) { MagazineService.Write(_base, _profile, i, d); written.Add(i); }
        if (written.Count == 0) throw new InvalidDataException(T("Seleziona copertine presenti nel set.", "Select covers that exist in the set."));
        Finish(written);
    }

    private void Finish(IReadOnlyCollection<int> written)
    {
        if (_goals.Checked)
        {
            var save = File.ReadAllBytes(_save);
            SaveService.BackupToDesktop(_save, _profile);
            MagazineService.CompleteGoals(save, written, _base, _profile);
            File.WriteAllBytes(_save, save);
        }
        for (int i = 0; i < MagazineService.Count; i++) _list.Items[i] = Row(i);
        ThemedDialog.Show(this, Strings.Get("t_done"), T($"Copertine scritte: {written.Count}", $"Covers written: {written.Count}"), DialogKind.Info);
    }
}
