using System.Diagnostics;
using Perch.Core;

namespace Perch.App;

sealed class MainForm : Form
{
    readonly ServerStore _store; readonly ICredentialStore _creds;
    List<Server> _servers = new();
    string? _editing; // name of the server being edited, null while adding a new one

    readonly ListBox _list = new() { Dock = DockStyle.Fill, IntegralHeight = false };
    readonly TextBox _name = new(), _address = new(), _user = new(), _password = new() { UseSystemPasswordChar = true }, _keyPath = new();
    readonly NumericUpDown _port = new() { Minimum = 0, Maximum = 65535 };
    readonly ComboBox _protocol = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    readonly RadioButton _modePassword = new() { Text = "Password", AutoSize = true, Checked = true }, _modeKey = new() { Text = "Key", AutoSize = true };
    readonly Button _browse = new() { Text = "Browse…", AutoSize = true };
    readonly Button _new = new() { Text = "New server", AutoSize = true }, _delete = new() { Text = "Delete", AutoSize = true };
    readonly Button _save = new() { Text = "Save", AutoSize = true }, _test = new() { Text = "Test login", AutoSize = true },
        _push = new() { Text = "Push key…", AutoSize = true }, _connect = new() { Text = "Connect", AutoSize = true },
        _terminal = new() { Text = "Update Windows Terminal", AutoSize = true };
    readonly Label _status = new() { AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    readonly Label _portHint = new() { AutoSize = true, ForeColor = SystemColors.GrayText };

    public MainForm(ServerStore store, ICredentialStore creds)
    {
        _store = store; _creds = creds;
        Text = "Perch"; MinimumSize = new Size(760, 480); Size = new Size(900, 560); StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f);
        using (var ico = typeof(MainForm).Assembly.GetManifestResourceStream("perch.ico")) if (ico != null) Icon = new Icon(ico);
        _protocol.Items.AddRange(new object[] { "SSH", "WinRM" }); _protocol.SelectedIndex = 0;

        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(10) };
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.Controls.Add(_list, 0, 0);
        left.Controls.Add(new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Controls = { _new, _delete } }, 0, 1);

        var form = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(10), AutoScroll = true };
        form.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void Row(string label, Control c) { form.RowStyles.Add(new RowStyle(SizeType.AutoSize)); var l = new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 12, 3) }; c.Dock = DockStyle.Fill; form.Controls.Add(l); form.Controls.Add(c); }
        Row("Name", _name); Row("Address", _address); Row("User", _user); Row("Type", _protocol);
        Row("Port", new FlowLayoutPanel { AutoSize = true, Controls = { _port, _portHint } });
        Row("Sign in with", new FlowLayoutPanel { AutoSize = true, Controls = { _modePassword, _modeKey } });
        Row("Password", _password);
        var keyRow = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Fill }; keyRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); keyRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _keyPath.Dock = DockStyle.Fill; keyRow.Controls.Add(_keyPath, 0, 0); keyRow.Controls.Add(_browse, 1, 0);
        Row("Key file", keyRow);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Controls = { _save, _test, _push, _connect } };
        form.RowStyles.Add(new RowStyle(SizeType.AutoSize)); form.Controls.Add(new Label()); form.Controls.Add(buttons);
        form.RowStyles.Add(new RowStyle(SizeType.AutoSize)); form.Controls.Add(new Label()); form.Controls.Add(new FlowLayoutPanel { AutoSize = true, Controls = { _terminal } });

        var split = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
        Load += (_, _) => { split.Panel1MinSize = 200; split.SplitterDistance = 260; };
        split.Panel1.Controls.Add(left); split.Panel2.Controls.Add(form);
        var bar = new Panel { Dock = DockStyle.Bottom, Height = 34, Padding = new Padding(10, 0, 10, 0) }; bar.Controls.Add(_status);
        Controls.Add(split); Controls.Add(bar);

        _list.SelectedIndexChanged += (_, _) => { if (_list.SelectedItem is Server s) LoadServer(s); };
        _new.Click += (_, _) => NewServer();
        _delete.Click += (_, _) => DeleteServer();
        _save.Click += (_, _) => SaveServer();
        _test.Click += async (_, _) => await TestLogin();
        _push.Click += async (_, _) => await PushKey();
        _connect.Click += (_, _) => ConnectNow();
        _terminal.Click += (_, _) => UpdateTerminal();
        _browse.Click += (_, _) => { using var d = new OpenFileDialog { Title = "Choose the private key file", InitialDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ssh") }; if (d.ShowDialog(this) == DialogResult.OK) _keyPath.Text = d.FileName; };
        _protocol.SelectedIndexChanged += (_, _) => Refresh_State();
        _modePassword.CheckedChanged += (_, _) => Refresh_State(); _modeKey.CheckedChanged += (_, _) => Refresh_State();
        Reload(); NewServer();
        Say("Add a server, or pick one on the left.");
    }

    public void SelectFirst() { if (_list.Items.Count > 0) _list.SelectedIndex = 0; }

    /// <summary>Drives the form like a user would (add, save, rename, switch to key, delete) and returns a list of problems. Used by "perch selftest-ui".</summary>
    public List<string> SelfCheck()
    {
        var bad = new List<string>();
        void Expect(bool ok, string what) { if (!ok) bad.Add(what + " (status: " + _status.Text + ")"); }
        NewServer(); _name.Text = "t1"; _address.Text = "10.1.1.1"; _user.Text = "bob"; _password.Text = "pw1";
        _save.PerformClick();
        Expect(_store.Load().Any(x => x.Name == "t1") && _creds.Get("t1") == "pw1", "save new server with password");
        _name.Text = "t2"; _save.PerformClick();
        Expect(_store.Find("t2") != null && _store.Find("t1") == null && _creds.Get("t2") == "pw1" && _creds.Get("t1") == null, "rename moves the saved password");
        _protocol.SelectedIndex = 1; Expect(!_modeKey.Enabled, "key mode is off for WinRM"); _protocol.SelectedIndex = 0;
        _modeKey.Checked = true; _keyPath.Text = ""; _save.PerformClick(); Expect(_status.Text.Contains("key file"), "key mode without a key is refused");
        _keyPath.Text = @"C:\k\id"; _save.PerformClick(); Expect(_store.Find("t2")?.Mode == AuthMode.Key, "switch to key mode");
        _new.PerformClick(); _name.Text = "T2"; _address.Text = "h"; _user.Text = "u"; _password.Text = "x"; _save.PerformClick(); Expect(_status.Text.Contains("already"), "duplicate name is refused");
        _name.Text = "-bad"; _address.Text = "-oProxyCommand=x"; _save.PerformClick(); Expect(_store.Find("-bad") == null, "bad address is refused");
        LoadServer(_store.Find("t2")!); _creds.Delete("t2");
        _store.Save(_store.Load().Where(x => x.Name != "t2"));
        return bad;
    }

    Protocol Proto => _protocol.SelectedIndex == 1 ? Protocol.WinRm : Protocol.Ssh;
    void Say(string m, bool error = false) { _status.Text = m; _status.ForeColor = error ? Color.Firebrick : SystemColors.ControlText; }

    void Refresh_State()
    {
        var ssh = Proto == Protocol.Ssh;
        _modeKey.Enabled = ssh; if (!ssh) _modePassword.Checked = true;
        var key = ssh && _modeKey.Checked;
        _password.Enabled = !key || true; // a saved password is still needed to push a key
        _keyPath.Enabled = key; _browse.Enabled = key; _push.Enabled = ssh;
        _portHint.Text = "0 = default (" + (ssh ? "22" : "5985") + ")";
    }

    void Reload(string? select = null)
    {
        _servers = _store.Load();
        _list.DataSource = null; _list.DataSource = _servers; _list.DisplayMember = nameof(Server.Name);
        if (select != null) { var i = _servers.FindIndex(s => s.Name.Equals(select, StringComparison.OrdinalIgnoreCase)); if (i >= 0) _list.SelectedIndex = i; }
        else _list.ClearSelected();
    }

    void NewServer()
    {
        _editing = null; _list.ClearSelected();
        _name.Text = _address.Text = _user.Text = _password.Text = _keyPath.Text = ""; _port.Value = 0; _protocol.SelectedIndex = 0; _modePassword.Checked = true;
        Refresh_State(); _name.Focus();
    }

    void LoadServer(Server s)
    {
        _editing = s.Name;
        _name.Text = s.Name; _address.Text = s.Address; _user.Text = s.User; _port.Value = s.Port;
        _protocol.SelectedIndex = s.Protocol == Protocol.WinRm ? 1 : 0; _keyPath.Text = s.KeyPath;
        if (s.Mode == AuthMode.Key) _modeKey.Checked = true; else _modePassword.Checked = true;
        _password.Text = ""; _password.PlaceholderText = _creds.Get(s.Name) != null ? "(saved; type to replace)" : "(none saved)";
        Refresh_State(); Say("");
    }

    Server FromFields() => new()
    {
        Name = _name.Text.Trim(), Address = _address.Text.Trim(), User = _user.Text.Trim(), Port = (int)_port.Value, Protocol = Proto,
        Mode = Proto == Protocol.Ssh && _modeKey.Checked ? AuthMode.Key : AuthMode.Password, KeyPath = _keyPath.Text.Trim(),
    };

    /// <summary>The password to use: what is typed, else what is saved.</summary>
    string? Pw(string name) => _password.Text.Length > 0 ? _password.Text : _creds.Get(name);

    bool SaveServer()
    {
        var s = FromFields(); var err = s.Validate();
        if (err != "") { Say(err, true); return false; }
        if (s.Mode == AuthMode.Password && Pw(_editing ?? s.Name) == null) { Say("Enter a password, or choose Key and pick a key file.", true); return false; }
        if (_servers.Any(x => x.Name.Equals(s.Name, StringComparison.OrdinalIgnoreCase) && !x.Name.Equals(_editing, StringComparison.OrdinalIgnoreCase))) { Say($"There is already a server called '{s.Name}'.", true); return false; }
        try
        {
            var secret = Pw(_editing ?? s.Name);
            if (_editing != null && !_editing.Equals(s.Name, StringComparison.Ordinal)) _creds.Delete(_editing);
            if (!string.IsNullOrEmpty(secret)) _creds.Set(s.Name, secret);
            _store.Save(_servers.Where(x => !x.Name.Equals(_editing, StringComparison.OrdinalIgnoreCase)).Append(s));
            Reload(s.Name); Say($"Saved '{s.Name}'. Use Update Windows Terminal so it shows in the dropdown.");
            return true;
        }
        catch (Exception e) { Say(e.Message, true); return false; }
    }

    void DeleteServer()
    {
        if (_editing == null) { Say("Pick a server to delete.", true); return; }
        if (MessageBox.Show(this, $"Delete '{_editing}' and its saved password?", "Perch", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        _creds.Delete(_editing);
        _store.Save(_servers.Where(x => !x.Name.Equals(_editing, StringComparison.OrdinalIgnoreCase)));
        Reload(); NewServer(); Say("Deleted.");
    }

    async Task TestLogin()
    {
        var s = FromFields(); var err = s.Validate(); if (err != "") { Say(err, true); return; }
        var pw = Pw(_editing ?? s.Name);
        Busy(true, "Testing…");
        try
        {
            var (ok, msg) = s.Protocol == Protocol.Ssh ? await SshRunner.TestAsync(s, pw, Environment.ProcessPath!) : await WinRmTest.RunAsync(s, pw);
            Say(msg, !ok);
        }
        catch (Exception e) { Say(e.Message, true); }
        finally { Busy(false); }
    }

    async Task PushKey()
    {
        var s = FromFields(); var err = s.Validate(); if (err != "" && !(s.Mode == AuthMode.Key && s.KeyPath == "")) { Say(err, true); return; }
        var pw = Pw(_editing ?? s.Name);
        if (string.IsNullOrEmpty(pw)) { Say("Type the server's password first. It is used once to install the key.", true); return; }
        string keyPath;
        try { keyPath = s.KeyPath != "" && File.Exists(s.KeyPath + ".pub") ? s.KeyPath : KeyGen.Create(s.Name); }
        catch (Exception e) { Say(e.Message, true); return; }
        Busy(true, "Installing the key…");
        try
        {
            var (ok, msg) = await SshRunner.PushKeyAsync(s, pw, File.ReadAllText(keyPath + ".pub"), Environment.ProcessPath!);
            if (!ok) { Say(msg, true); return; }
            _keyPath.Text = keyPath;
            Say($"Key installed. Choose \"Key\" under Sign in with, then Save, to use it instead of the password.");
        }
        catch (Exception e) { Say(e.Message, true); }
        finally { Busy(false); }
    }

    void ConnectNow()
    {
        if (_editing == null) { Say("Save the server first.", true); return; }
        try
        {
            var wt = new ProcessStartInfo("wt.exe") { UseShellExecute = false };
            foreach (var a in new[] { "new-tab", "--title", _editing, Environment.ProcessPath!, "connect", _editing }) wt.ArgumentList.Add(a);
            Process.Start(wt);
        }
        catch
        {
            var cmd = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true }; cmd.ArgumentList.Add("connect"); cmd.ArgumentList.Add(_editing);
            Process.Start(cmd); // no Windows Terminal installed: a plain console window
        }
    }

    void UpdateTerminal()
    {
        try
        {
            var iconFile = Path.Combine(Path.GetDirectoryName(_store.Path_)!, "perch.ico"); // Windows Terminal needs the icon as a file
            using (var ico = typeof(MainForm).Assembly.GetManifestResourceStream("perch.ico")) if (ico != null) { Directory.CreateDirectory(Path.GetDirectoryName(iconFile)!); using var o = File.Create(iconFile); ico.CopyTo(o); }
            var file = TerminalFragment.Write(_store.Load(), Environment.ProcessPath!, null, iconFile);
            Say($"Written {file}. Reopen Windows Terminal to see the servers in the dropdown.");
        }
        catch (Exception e) { Say(e.Message, true); }
    }

    void Busy(bool on, string? msg = null)
    {
        foreach (var b in new[] { _save, _test, _push, _connect, _terminal, _new, _delete }) b.Enabled = !on;
        UseWaitCursor = on; if (msg != null) Say(msg);
    }
}
