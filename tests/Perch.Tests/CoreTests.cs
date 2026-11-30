using Perch.Core;
using System.Text.Json.Nodes;
using Xunit;

public class CoreTests
{
    static Server Ssh(string name = "server1") => new() { Name = name, Address = "10.0.0.5", User = "labuser" };

    [Fact] public void Valid_server_passes() => Assert.Equal("", Ssh().Validate());
    [Theory]
    [InlineData("", "10.0.0.5", "u")] [InlineData("a", "", "u")] [InlineData("a", "-oProxyCommand=x", "u")]
    [InlineData("a", "h", "-x")] [InlineData("a/b", "h", "u")] [InlineData("a", "h", "u v")]
    public void Bad_input_is_rejected(string n, string a, string u) =>
        Assert.NotEqual("", new Server { Name = n, Address = a, User = u }.Validate());
    [Fact] public void Key_mode_needs_ssh_and_a_key()
    {
        Assert.NotEqual("", new Server { Name = "a", Address = "h", User = "u", Mode = AuthMode.Key }.Validate());
        Assert.NotEqual("", new Server { Name = "a", Address = "h", User = "u", Mode = AuthMode.Key, KeyPath = "k", Protocol = Protocol.WinRm }.Validate());
    }

    [Fact] public void Store_round_trips_and_has_no_secrets()
    {
        var f = Path.Combine(Path.GetTempPath(), "perch-" + Guid.NewGuid() + ".json");
        try
        {
            var st = new ServerStore(f);
            st.Save(new[] { Ssh("b"), Ssh("a") });
            Assert.Equal(new[] { "a", "b" }, st.Load().Select(s => s.Name));
            Assert.DoesNotContain("assword", File.ReadAllText(f).Replace("\"Mode\": \"Password\"", ""));
        }
        finally { File.Delete(f); }
    }
    [Fact] public void Duplicate_names_are_refused() =>
        Assert.Throws<InvalidOperationException>(() => new ServerStore(Path.GetTempFileName()).Save(new[] { Ssh("A"), Ssh("a") }));

    [Fact] public void Password_mode_never_puts_the_password_on_the_command_line()
    {
        var a = SshCommand.Args(Ssh());
        Assert.Contains("PubkeyAuthentication=no", a);
        Assert.Equal("labuser@10.0.0.5", a[^1]);
    }
    [Fact] public void Key_mode_uses_only_that_key()
    {
        var a = SshCommand.Args(new Server { Name = "k", Address = "h", User = "u", Mode = AuthMode.Key, KeyPath = @"C:\k\id" });
        Assert.Contains("-i", a); Assert.Contains("IdentitiesOnly=yes", a);
    }

    [Fact] public void Fragment_has_one_profile_per_server_with_stable_guids()
    {
        var servers = new[] { Ssh("b"), new Server { Name = "a", Address = "h", User = "u", Protocol = Protocol.WinRm } };
        var j = JsonNode.Parse(TerminalFragment.Build(servers, @"C:\Perch\perch.exe"))!;
        var p = j["profiles"]!.AsArray();
        Assert.Equal(2, p.Count);
        Assert.Equal("WinRM to a", (string)p[0]!["name"]!);
        Assert.Equal("{" + TerminalFragment.ProfileGuid("a") + "}", (string)p[0]!["guid"]!);
        Assert.Equal(TerminalFragment.ProfileGuid("A"), TerminalFragment.ProfileGuid("a"));
    }

    [Fact] public void Fragment_profiles_carry_the_icon()
    {
        var j = JsonNode.Parse(TerminalFragment.Build(new[] { Ssh("a") }, @"C:\Perch\perch.exe", @"C:\Perch\perch.ico"))!;
        Assert.Equal(@"C:\Perch\perch.ico", (string)j["profiles"]![0]!["icon"]!);
    }

    [Fact] public void Memory_credentials_work()
    {
        var c = new MemoryCredentialStore(); c.Set("x", "pw"); Assert.Equal("pw", c.Get("x")); c.Delete("x"); Assert.Null(c.Get("x"));
    }
}

public class WinRmTests
{
    [Fact] public void Script_never_contains_the_password_and_quotes_names()
    {
        var s = new Server { Name = "w", Address = "10.0.0.9", User = "o'brien", Protocol = Protocol.WinRm };
        var t = WinRmSession.Script(s);
        Assert.Contains("'o''brien'", t);
        Assert.Contains("$env:" + WinRmSession.SecretVar, t);
        Assert.Contains("Enter-PSSession", t); Assert.Contains("-Port 5985", t);
    }
    [Fact] public void Arguments_are_encoded() => Assert.Contains("-EncodedCommand", WinRmSession.PowerShellArgs(new Server { Name = "w", Address = "h", User = "u" }));
}
