using System.Diagnostics;

namespace Perch.Core;

public sealed record SshResult(int ExitCode, string Output, string Error)
{
    public bool Ok => ExitCode == 0;
}

/// <summary>Runs the system OpenSSH client. A password is handed over through SSH_ASKPASS (never on the command line).</summary>
public static class SshRunner
{
    /// <summary>Set to "1" in the environment of ssh so that a program started as the askpass helper knows to answer and exit.</summary>
    public const string AskpassFlag = "PERCH_ASKPASS";
    public const string AskpassSecret = "PERCH_ASKPASS_SECRET";

    static readonly string[] Trust = { "-o", "StrictHostKeyChecking=accept-new" }; // first sight is trusted, a CHANGED key is still refused

    public static ProcessStartInfo Start(Server s, string? password, string askpassProgram, bool batch, string? remoteCommand, string sshExe = "ssh")
    {
        var psi = new ProcessStartInfo(sshExe) { UseShellExecute = false, RedirectStandardOutput = batch, RedirectStandardError = batch, RedirectStandardInput = false };
        foreach (var a in Trust) psi.ArgumentList.Add(a);
        foreach (var a in SshCommand.Args(s, batch, remoteCommand)) psi.ArgumentList.Add(a);
        if (password != null)
        {
            psi.Environment["SSH_ASKPASS"] = askpassProgram;
            psi.Environment["SSH_ASKPASS_REQUIRE"] = "force";
            psi.Environment[AskpassFlag] = "1";
            psi.Environment[AskpassSecret] = password;
            if (!psi.Environment.TryGetValue("DISPLAY", out var d) || string.IsNullOrEmpty(d)) psi.Environment["DISPLAY"] = "perch:0"; // older OpenSSH only uses askpass when DISPLAY is set
        }
        return psi;
    }

    /// <summary>Runs ssh to completion and captures the output (used by Test and Push key).</summary>
    public static async Task<SshResult> RunAsync(Server s, string? password, string askpassProgram, string? remoteCommand, int timeoutSeconds = 30, string sshExe = "ssh")
    {
        using var p = new Process { StartInfo = Start(s, password, askpassProgram, true, remoteCommand, sshExe) };
        p.Start();
        var o = p.StandardOutput.ReadToEndAsync(); var e = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(timeoutSeconds * 1000)) { try { p.Kill(true); } catch { } return new SshResult(-1, "", "Timed out."); }
        return new SshResult(p.ExitCode, await o, await e);
    }

    /// <summary>Checks that the saved credential logs in.</summary>
    public static async Task<(bool Ok, string Message)> TestAsync(Server s, string? password, string askpassProgram, string sshExe = "ssh")
    {
        if (s.Mode == AuthMode.Password && string.IsNullOrEmpty(password)) return (false, "No password is saved for this server.");
        var r = await RunAsync(s, s.Mode == AuthMode.Password ? password : null, askpassProgram, "echo perch-ok", 30, sshExe);
        if (r.Ok && r.Output.Contains("perch-ok")) return (true, "Login works.");
        return (false, Friendly(r));
    }

    /// <summary>Uses the password once to add a public key to the server's authorized_keys (idempotent).</summary>
    public static async Task<(bool Ok, string Message)> PushKeyAsync(Server s, string password, string publicKey, string askpassProgram, string sshExe = "ssh")
    {
        publicKey = publicKey.Trim();
        if (!publicKey.StartsWith("ssh-") && !publicKey.StartsWith("ecdsa-")) return (false, "That is not a public key.");
        if (publicKey.Contains('\n') || publicKey.Contains('\'')) return (false, "The public key must be one line.");
        var pw = new Server { Name = s.Name, Address = s.Address, Port = s.Port, User = s.User, Protocol = Protocol.Ssh, Mode = AuthMode.Password };
        var cmd = $"umask 077; mkdir -p ~/.ssh && touch ~/.ssh/authorized_keys && (grep -qxF '{publicKey}' ~/.ssh/authorized_keys || echo '{publicKey}' >> ~/.ssh/authorized_keys) && echo perch-pushed";
        var r = await RunAsync(pw, password, askpassProgram, cmd, 30, sshExe);
        return r.Ok && r.Output.Contains("perch-pushed") ? (true, "Key installed.") : (false, Friendly(r));
    }

    public static string Friendly(SshResult r)
    {
        var e = r.Error.Trim();
        if (e.Contains("Permission denied")) return "The server refused the login (wrong user, password or key).";
        if (e.Contains("Connection refused")) return "Connection refused: is SSH running on that port?";
        if (e.Contains("timed out") || r.Error == "Timed out.") return "Timed out reaching the server.";
        if (e.Contains("Could not resolve")) return "The address could not be resolved.";
        if (e.Contains("REMOTE HOST IDENTIFICATION HAS CHANGED")) return "The server's host key has changed. Not connecting.";
        return e.Length == 0 ? $"ssh exited with code {r.ExitCode}." : e.Split('\n').Last(l => l.Trim().Length > 0).Trim();
    }
}
