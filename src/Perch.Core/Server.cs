using System.Text.Json.Serialization;

namespace Perch.Core;

public enum Protocol { Ssh, WinRm }
public enum AuthMode { Password, Key }

/// <summary>One saved server. Holds no secrets: passwords and key passphrases live in the credential store.</summary>
public sealed class Server
{
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public int Port { get; set; }
    public string User { get; set; } = "";
    [JsonConverter(typeof(JsonStringEnumConverter))] public Protocol Protocol { get; set; } = Protocol.Ssh;
    [JsonConverter(typeof(JsonStringEnumConverter))] public AuthMode Mode { get; set; } = AuthMode.Password;
    /// <summary>Private key file, used when Mode is Key.</summary>
    public string KeyPath { get; set; } = "";

    public int EffectivePort => Port > 0 ? Port : Protocol == Protocol.Ssh ? 22 : 5985;

    public string Validate()
    {
        if (string.IsNullOrWhiteSpace(Name)) return "Enter a name.";
        if (Name.Any(c => !(char.IsLetterOrDigit(c) || c is '-' or '_' or '.' or ' '))) return "The name may use letters, digits, space and - _ . only.";
        if (string.IsNullOrWhiteSpace(Address)) return "Enter the IP address or host name.";
        if (Address.Any(char.IsWhiteSpace) || Address.StartsWith('-')) return "The address is not valid.";
        if (string.IsNullOrWhiteSpace(User) || User.Any(char.IsWhiteSpace) || User.StartsWith('-')) return "Enter the user name (no spaces).";
        if (Port is < 0 or > 65535) return "The port must be 1-65535.";
        if (Mode == AuthMode.Key && Protocol != Protocol.Ssh) return "Key mode is for SSH servers only.";
        if (Mode == AuthMode.Key && string.IsNullOrWhiteSpace(KeyPath)) return "Choose the key file, or push a key first.";
        return "";
    }
}
