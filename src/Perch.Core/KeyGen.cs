using System.Diagnostics;

namespace Perch.Core;

public static class KeyGen
{
    public static string DefaultFolder() => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Perch", "keys");

    /// <summary>Makes an ed25519 key with no passphrase for this server (the file is protected by the Windows user profile). Returns the private key path.</summary>
    public static string Create(string serverName, string? folder = null, string sshKeygen = "ssh-keygen")
    {
        folder ??= DefaultFolder();
        Directory.CreateDirectory(folder);
        var safe = new string(serverName.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_').ToArray());
        var path = Path.Combine(folder, "perch_" + safe);
        if (File.Exists(path)) return path; // never overwrite an existing key
        var psi = new ProcessStartInfo(sshKeygen) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true };
        foreach (var a in new[] { "-t", "ed25519", "-N", "", "-C", "perch-" + safe, "-f", path, "-q" }) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi)!;
        p.WaitForExit(20000);
        if (p.ExitCode != 0 || !File.Exists(path + ".pub")) throw new InvalidOperationException("ssh-keygen failed: " + p.StandardError.ReadToEnd().Trim());
        return path;
    }
}
