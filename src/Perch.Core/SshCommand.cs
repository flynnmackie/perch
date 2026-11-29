namespace Perch.Core;

/// <summary>Builds the ssh command line for a server. Never puts a password on the command line.</summary>
public static class SshCommand
{
    public static List<string> Args(Server s, bool batch = false, string? remoteCommand = null)
    {
        var a = new List<string> { "-p", s.EffectivePort.ToString(), "-o", "ServerAliveInterval=30" };
        if (s.Mode == AuthMode.Key) { a.Add("-i"); a.Add(s.KeyPath); a.Add("-o"); a.Add("IdentitiesOnly=yes"); }
        else { a.Add("-o"); a.Add("PreferredAuthentications=password,keyboard-interactive"); a.Add("-o"); a.Add("PubkeyAuthentication=no"); }
        if (batch) { a.Add("-o"); a.Add("BatchMode=" + (s.Mode == AuthMode.Key ? "yes" : "no")); a.Add("-o"); a.Add("ConnectTimeout=10"); }
        a.Add($"{s.User}@{s.Address}");
        if (remoteCommand != null) a.Add(remoteCommand);
        return a;
    }
}
