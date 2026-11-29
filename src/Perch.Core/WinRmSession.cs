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

public static class WinRmTest
{
    /// <summary>Signs in over WinRM and runs a trivial command, to check that the host, port and credential work.</summary>
    public static async Task<(bool Ok, string Message)> RunAsync(Server s, string? password, int timeoutSeconds = 40)
    {
        if (string.IsNullOrEmpty(password)) return (false, "No password is saved for this server.");
        var script = string.Join("\n",
            $"$sec = ConvertTo-SecureString $env:{WinRmSession.SecretVar} -AsPlainText -Force",
            $"Remove-Item Env:{WinRmSession.SecretVar}",
            $"$cred = New-Object System.Management.Automation.PSCredential('{s.User.Replace("'", "''")}', $sec)",
            "try {",
            $"  $r = Invoke-Command -ComputerName '{s.Address.Replace("'", "''")}' -Port {s.EffectivePort} -Credential $cred -Authentication Negotiate -ScriptBlock {{ 'perch-ok ' + $env:COMPUTERNAME }} -ErrorAction Stop",
            "  Write-Output $r",
            "} catch { Write-Output ('perch-fail ' + $_.Exception.Message.Trim()) }");
        var psi = new System.Diagnostics.ProcessStartInfo("powershell.exe") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        foreach (var a in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-EncodedCommand", Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script)) }) psi.ArgumentList.Add(a);
        psi.Environment[WinRmSession.SecretVar] = password;
        using var p = new System.Diagnostics.Process { StartInfo = psi };
        p.Start();
        var o = p.StandardOutput.ReadToEndAsync(); _ = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(timeoutSeconds * 1000)) { try { p.Kill(true); } catch { } return (false, "Timed out reaching the server."); }
        var text = (await o).Trim();
        if (text.StartsWith("perch-ok")) return (true, "Login works (" + text.Substring(9).Trim() + ").");
        if (text.Contains("TrustedHosts") || text.Contains("trusted hosts")) return (false, "Windows will not connect by IP address until the server is a trusted host. Run in an administrator PowerShell: Set-Item WSMan:\\localhost\\Client\\TrustedHosts -Value '" + s.Address + "' -Concatenate -Force");
        if (text.Contains("Access is denied") || text.Contains("denied")) return (false, "The server refused the login (wrong user or password).");
        return (false, text.StartsWith("perch-fail") ? text.Substring(11).Split('\n')[0].Trim() : "Could not sign in.");
    }
}
