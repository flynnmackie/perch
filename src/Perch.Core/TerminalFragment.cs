using System.Text.Json;
using System.Text.Json.Nodes;

namespace Perch.Core;

/// <summary>Writes the Windows Terminal fragment: one dropdown profile per server, each running "perch.exe connect NAME".</summary>
public static class TerminalFragment
{
    /// <summary>Stable GUID per server name, so a profile keeps its identity (and any tweaks) across updates.</summary>
    public static Guid ProfileGuid(string name)
    {
        var h = System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes("perch:" + name.ToLowerInvariant()));
        var g = new byte[16]; Array.Copy(h, g, 16);
        g[7] = (byte)((g[7] & 0x0F) | 0x50); g[8] = (byte)((g[8] & 0x3F) | 0x80); // version 5 style
        return new Guid(g);
    }

    public static string Build(IEnumerable<Server> servers, string perchExe, string? iconPath = null)
    {
        var profiles = new JsonArray();
        foreach (var s in servers.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
        {
            var profile = new JsonObject
            {
                ["guid"] = "{" + ProfileGuid(s.Name) + "}",
                ["name"] = (s.Protocol == Protocol.Ssh ? "SSH to " : "WinRM to ") + s.Name,
                ["commandline"] = $"\"{perchExe}\" connect \"{s.Name}\"",
                ["tabTitle"] = s.Name,
                ["hidden"] = false,
            };
            if (!string.IsNullOrEmpty(iconPath)) profile["icon"] = iconPath;
            profiles.Add(profile);
        }
        return new JsonObject { ["profiles"] = profiles }.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    public static string DefaultFolder() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "Windows Terminal", "Fragments", "Perch");

    public static string Write(IEnumerable<Server> servers, string perchExe, string? folder = null, string? iconPath = null)
    {
        folder ??= DefaultFolder();
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, "perch.json");
        File.WriteAllText(file, Build(servers, perchExe, iconPath));
        return file;
    }
}
