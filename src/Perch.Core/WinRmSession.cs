namespace Perch.Core;

/// <summary>The PowerShell that opens an interactive WinRM session. The password is read from an environment variable and removed at once, so it is never in the command text.</summary>
public static class WinRmSession
{
    public const string SecretVar = "PERCH_WINRM_SECRET";
    static string Q(string s) => "'" + s.Replace("'", "''") + "'";

    public static string Script(Server s)
    {
        var addr = Q(s.Address);
        return string.Join("\n",
            $"$addr = {addr}",
            "$ip = $addr -match '^[0-9.]+$' -or $addr -match ':'",
            "$trusted = @((Get-Item WSMan:\\localhost\\Client\\TrustedHosts -ErrorAction SilentlyContinue).Value -split ',') | ForEach-Object { $_.Trim() }",
            "if ($ip -and ($trusted -notcontains '*') -and ($trusted -notcontains $addr)) {",
            "  Write-Host \"Windows will not connect to $addr by IP address until it is a trusted host.\" -ForegroundColor Yellow",
            "  Write-Host \"Run this once in an administrator PowerShell:  Set-Item WSMan:\\localhost\\Client\\TrustedHosts -Value '$addr' -Concatenate -Force\" -ForegroundColor Yellow",
            "  return",
            "}",
            $"$sec = ConvertTo-SecureString $env:{SecretVar} -AsPlainText -Force",
            $"Remove-Item Env:{SecretVar}",
            $"$cred = New-Object System.Management.Automation.PSCredential({Q(s.User)}, $sec)",
            $"Enter-PSSession -ComputerName $addr -Port {s.EffectivePort} -Credential $cred -Authentication Negotiate");
    }

    /// <summary>Arguments for powershell.exe: run the script and stay open in the session.</summary>
    public static string[] PowerShellArgs(Server s)
    {
        var encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(Script(s)));
        return new[] { "-NoLogo", "-NoProfile", "-NoExit", "-EncodedCommand", encoded };
    }
}
