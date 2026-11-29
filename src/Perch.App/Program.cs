namespace Perch.App;

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new Form { Text = "Perch" });
        return 0;
    }
}
