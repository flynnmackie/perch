using System.Text.Json;

namespace Perch.Core;

/// <summary>The server list as JSON (no secrets). Default location: %APPDATA%\Perch\servers.json.</summary>
public sealed class ServerStore
{
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    readonly string _path;
    public ServerStore(string? path = null) =>
        _path = path ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Perch", "servers.json");

    public string Path_ => _path;

    public List<Server> Load()
    {
        if (!File.Exists(_path)) return new();
        return JsonSerializer.Deserialize<List<Server>>(File.ReadAllText(_path), Json) ?? new();
    }

    public void Save(IEnumerable<Server> servers)
    {
        var list = servers.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var dup = list.GroupBy(s => s.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (dup != null) throw new InvalidOperationException($"There are two servers called '{dup.Key}'.");
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_path)!);
        var tmp = _path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(list, Json));
        File.Move(tmp, _path, true); // replace in one step so a crash cannot leave half a file
    }

    public Server? Find(string name) => Load().FirstOrDefault(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
}
