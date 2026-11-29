using Perch.Core;
using Xunit;

/// <summary>Runs against a real Linux host. Skipped unless PERCH_IT_HOST, PERCH_IT_USER and PERCH_IT_PASS are set (needs ssh and ssh-keygen on the PATH).</summary>
public class SshIntegrationTests
{
    static string? Env(string n) => Environment.GetEnvironmentVariable(n);

    [Fact]
    public async Task Password_test_push_key_then_key_login()
    {
        var host = Env("PERCH_IT_HOST"); var user = Env("PERCH_IT_USER"); var pass = Env("PERCH_IT_PASS");
        if (host == null || user == null || pass == null) return; // not configured: nothing to do

        var dir = Path.Combine(Path.GetTempPath(), "perch-it-" + Guid.NewGuid());
        Directory.CreateDirectory(dir);
        var askpass = Path.Combine(dir, "askpass.sh");
        File.WriteAllText(askpass, "#!/bin/sh\nprintf '%s' \"$" + SshRunner.AskpassSecret + "\"\n");
        File.SetUnixFileMode(askpass, UnixFileMode.UserRead | UnixFileMode.UserExecute | UnixFileMode.UserWrite);
        try
        {
            var s = new Server { Name = "it", Address = host, User = user };

            // 1 wrong password is refused with a readable message
            var bad = await SshRunner.TestAsync(s, "definitely-wrong", askpass);
            Assert.False(bad.Ok); Assert.Contains("refused", bad.Message);

            // 2 right password works
            var good = await SshRunner.TestAsync(s, pass, askpass);
            Assert.True(good.Ok, good.Message);

            // 3 push a freshly made key; pushing twice must not duplicate it
            var keyPath = KeyGen.Create("it-" + Guid.NewGuid().ToString("N")[..6], dir);
            var pub = File.ReadAllText(keyPath + ".pub");
            Assert.True((await SshRunner.PushKeyAsync(s, pass, pub, askpass)).Ok);
            Assert.True((await SshRunner.PushKeyAsync(s, pass, pub, askpass)).Ok);
            var count = await SshRunner.RunAsync(s, pass, askpass, $"grep -cF '{pub.Trim().Split(' ')[1]}' ~/.ssh/authorized_keys");
            Assert.Equal("1", count.Output.Trim());

            // 4 key mode works with NO password available
            var k = new Server { Name = "it", Address = host, User = user, Mode = AuthMode.Key, KeyPath = keyPath };
            var kr = await SshRunner.TestAsync(k, null, askpass);
            Assert.True(kr.Ok, kr.Message);

            // 5 clean up: remove our key from the server again
            var rm = await SshRunner.RunAsync(k, null, askpass, $"sed -i '\\#{pub.Trim().Split(' ')[1]}#d' ~/.ssh/authorized_keys && echo removed");
            Assert.Contains("removed", rm.Output);
            Assert.False((await SshRunner.TestAsync(k, null, askpass)).Ok); // and the key no longer logs in
        }
        finally { Directory.Delete(dir, true); }
    }
}
