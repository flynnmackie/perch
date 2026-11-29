using System.Runtime.InteropServices;
using System.Text;

namespace Perch.Core;

/// <summary>Where passwords and key passphrases are kept. Secrets are never written to servers.json.</summary>
public interface ICredentialStore
{
    string? Get(string serverName);
    void Set(string serverName, string secret);
    void Delete(string serverName);
}

public sealed class MemoryCredentialStore : ICredentialStore
{
    readonly Dictionary<string, string> _d = new(StringComparer.OrdinalIgnoreCase);
    public string? Get(string n) => _d.TryGetValue(n, out var v) ? v : null;
    public void Set(string n, string s) => _d[n] = s;
    public void Delete(string n) => _d.Remove(n);
}

/// <summary>Windows Credential Manager (generic credentials, tied to the signed-in Windows user).</summary>
public sealed class WindowsCredentialStore : ICredentialStore
{
    const int CRED_TYPE_GENERIC = 1, CRED_PERSIST_LOCAL_MACHINE = 2;
    static string Target(string n) => "Perch:" + n;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct CREDENTIAL
    {
        public int Flags, Type; public string TargetName; public string? Comment;
        public long LastWritten; public int CredentialBlobSize; public IntPtr CredentialBlob;
        public int Persist, AttributeCount; public IntPtr Attributes; public string? TargetAlias; public string? UserName;
    }
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CredWrite(ref CREDENTIAL c, int flags);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CredRead(string target, int type, int flags, out IntPtr c);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CredDelete(string target, int type, int flags);
    [DllImport("advapi32.dll")] static extern void CredFree(IntPtr c);

    public string? Get(string n)
    {
        if (!CredRead(Target(n), CRED_TYPE_GENERIC, 0, out var p)) return null;
        try
        {
            var c = Marshal.PtrToStructure<CREDENTIAL>(p);
            return c.CredentialBlobSize == 0 ? "" : Encoding.Unicode.GetString(CopyBlob(c));
        }
        finally { CredFree(p); }
    }
    static byte[] CopyBlob(CREDENTIAL c) { var b = new byte[c.CredentialBlobSize]; Marshal.Copy(c.CredentialBlob, b, 0, b.Length); return b; }

    public void Set(string n, string secret)
    {
        var bytes = Encoding.Unicode.GetBytes(secret);
        var blob = Marshal.AllocHGlobal(bytes.Length);
        try
        {
            Marshal.Copy(bytes, 0, blob, bytes.Length);
            var c = new CREDENTIAL { Type = CRED_TYPE_GENERIC, TargetName = Target(n), CredentialBlobSize = bytes.Length, CredentialBlob = blob, Persist = CRED_PERSIST_LOCAL_MACHINE, UserName = "perch" };
            if (!CredWrite(ref c, 0)) throw new InvalidOperationException("Could not save to Credential Manager (error " + Marshal.GetLastWin32Error() + ").");
        }
        finally { Marshal.FreeHGlobal(blob); }
    }

    public void Delete(string n) => CredDelete(Target(n), CRED_TYPE_GENERIC, 0);
}
