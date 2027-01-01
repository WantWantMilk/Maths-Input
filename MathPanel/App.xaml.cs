using Microsoft.UI.Xaml;
namespace MathPanel;
public partial class App : Application
{
    MainWindow? window;
    public App() => InitializeComponent();
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        window = new MainWindow();
        window.AppWindow.Show(false);
    }
}

