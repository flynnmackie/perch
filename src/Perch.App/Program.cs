using System.Diagnostics;
using System.Runtime.InteropServices;
using Perch.Core;

namespace Perch.App;

static class Program
{
    [DllImport("kernel32.dll")] static extern bool FreeConsole();

    [STAThread]
    static int Main(string[] args)
    {
        // ssh starts this program as its password helper (SSH_ASKPASS): answer with the secret it was given, then exit
        if (Environment.GetEnvironmentVariable(SshRunner.AskpassFlag) == "1")
        {
            var prompt = string.Join(" ", args).ToLowerInvariant();
            if (prompt.Contains("password") || prompt.Contains("passphrase")) Console.Out.Write(Environment.GetEnvironmentVariable(SshRunner.AskpassSecret) ?? "");
            return 0;
        }
        var store = new ServerStore();
        var creds = new WindowsCredentialStore();
        if (args.Length >= 1)
        {
            switch (args[0].ToLowerInvariant())
            {
                case "connect" when args.Length >= 2: return Connect(store, creds, string.Join(" ", args.Skip(1)));
                case "list": foreach (var s in store.Load()) Console.WriteLine($"{s.Name}\t{s.Protocol}\t{s.User}@{s.Address}:{s.EffectivePort}\t{s.Mode}"); return 0;
                case "add": return Add(store, creds, args.Skip(1).ToArray());
                case "test" when args.Length >= 2: return TestCmd(store, creds, string.Join(" ", args.Skip(1))).GetAwaiter().GetResult();
                case "update-terminal": Console.WriteLine(TerminalFragment.Write(store.Load(), Environment.ProcessPath!)); return 0;
                case "selftest-ui": return SelfTest(args.Length > 1 ? args[1] : null);
                case "help": case "--help": case "-h": Usage(); return 0;
                default: Usage(); return 2;
            }
        }
        FreeConsole(); // double-clicked: no console window behind the form
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm(store, creds));
        return 0;
    }

    /// <summary>Builds the window with sample data (a private temporary server list), renders it to a PNG and closes. For checking the layout without a screen.</summary>
    static int SelfTest(string? png)
    {
        ApplicationConfiguration.Initialize();
        var tmp = Path.Combine(Path.GetTempPath(), "perch-selftest-" + Guid.NewGuid() + ".json");
        var store = new ServerStore(tmp);
        store.Save(new[] {
            new Server { Name = "rangelinux", Address = "10.10.20.45", User = "labuser" },
            new Server { Name = "srv16", Address = "10.10.20.99", User = "forge", Protocol = Protocol.WinRm },
            new Server { Name = "webhost", Address = "192.168.1.20", User = "root", Mode = AuthMode.Key, KeyPath = @"C:\Users\me\.ssh\id_ed25519" } });
        using var f = new MainForm(store, new MemoryCredentialStore());
        f.Show(); Application.DoEvents(); Application.DoEvents();
        f.SelectFirst(); Application.DoEvents();
        var problems = f.SelfCheck(); foreach (var p in problems) Console.WriteLine("PROBLEM: " + p); Console.WriteLine(problems.Count == 0 ? "form checks: all passed" : "form checks: " + problems.Count + " failed");
        Console.WriteLine("window icon: " + (f.Icon != null ? f.Icon.Width + "x" + f.Icon.Height : "none")); Console.WriteLine("window created: " + f.Text + " " + f.Width + "x" + f.Height);
        if (png != null) { using var bmp = new System.Drawing.Bitmap(f.Width, f.Height); f.DrawToBitmap(bmp, new System.Drawing.Rectangle(0, 0, f.Width, f.Height)); bmp.Save(png); Console.WriteLine("saved " + png); }
        File.Delete(tmp);
        return 0;
    }

    static void Usage() => Console.WriteLine("perch                      open the window\nperch connect NAME         open a session (used by the Windows Terminal dropdown)\nperch list                 list saved servers\nperch test NAME            check the saved login\nperch add NAME ADDRESS USER [ssh|winrm] [port]   password from the PERCH_PASSWORD variable\nperch update-terminal      write the Windows Terminal dropdown entries");

    static int Add(ServerStore store, ICredentialStore creds, string[] a)
    {
        if (a.Length < 3) { Usage(); return 2; }
        var s = new Server { Name = a[0], Address = a[1], User = a[2], Protocol = a.Length > 3 && a[3].Equals("winrm", StringComparison.OrdinalIgnoreCase) ? Protocol.WinRm : Protocol.Ssh, Port = a.Length > 4 ? int.Parse(a[4]) : 0 };
        var err = s.Validate(); if (err != "") { Console.Error.WriteLine(err); return 2; }
        var list = store.Load().Where(x => !x.Name.Equals(s.Name, StringComparison.OrdinalIgnoreCase)).Append(s);
        store.Save(list);
        var pw = Environment.GetEnvironmentVariable("PERCH_PASSWORD");
        if (!string.IsNullOrEmpty(pw)) creds.Set(s.Name, pw);
        Console.WriteLine("Saved " + s.Name); return 0;
    }

    static async Task<int> TestCmd(ServerStore store, ICredentialStore creds, string name)
    {
        var s = store.Find(name); if (s == null) { Console.Error.WriteLine($"No server called '{name}'."); return 1; }
        if (s.Protocol != Protocol.Ssh) { Console.Error.WriteLine("Test is for SSH servers."); return 1; }
        var (ok, msg) = await SshRunner.TestAsync(s, creds.Get(s.Name), Environment.ProcessPath!);
        Console.WriteLine(msg); return ok ? 0 : 1;
    }

    static int Connect(ServerStore store, ICredentialStore creds, string name)
    {
        var s = store.Find(name);
        if (s == null) { Console.Error.WriteLine($"No server called '{name}'. Open Perch to add it."); return Pause(1); }
        var secret = creds.Get(s.Name);
        if (s.Protocol == Protocol.WinRm)
        {
            if (secret == null) { Console.Error.WriteLine("No password is saved for this server."); return Pause(1); }
            var psi = new ProcessStartInfo("powershell.exe") { UseShellExecute = false };
            foreach (var x in WinRmSession.PowerShellArgs(s)) psi.ArgumentList.Add(x);
            psi.Environment[WinRmSession.SecretVar] = secret;
            using var ps = Process.Start(psi)!; ps.WaitForExit(); return ps.ExitCode;
        }
        if (s.Mode == AuthMode.Password && secret == null) { Console.Error.WriteLine("No password is saved for this server."); return Pause(1); }
        var psiSsh = SshRunner.Start(s, s.Mode == AuthMode.Password ? secret : null, Environment.ProcessPath!, false, null);
        using var p = Process.Start(psiSsh)!; p.WaitForExit();
        if (p.ExitCode != 0) Pause(p.ExitCode); // keep the tab open long enough to read an error
        return p.ExitCode;
    }

    static int Pause(int code) { Console.Error.WriteLine("Press any key to close."); try { Console.ReadKey(true); } catch { } return code; }
}
