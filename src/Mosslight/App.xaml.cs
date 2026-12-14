using Microsoft.UI.Xaml;
using Mosslight.Core;

namespace Mosslight;

public sealed partial class App : Application
{
    Shell? main;
    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        bool verify = Environment.GetCommandLineArgs().Contains("--verify-ui");
        if (verify)
        {
            UiCheck.Run();
            return;
        }
        main = new Shell(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Mosslight"));
        main.Activate();
    }
}
