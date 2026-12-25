using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
namespace Panda.App;

/// <summary>The panda's place on the taskbar. A click brings him back. Closing it there ends the app, and nothing stays running.</summary>
public class TaskbarHome : Window
{
    static TaskbarHome now; bool leaving; public static bool Used => now != null;
    TaskbarHome()
    {
        // a normal window that stays off the screen, so Windows gives it a normal taskbar button with "Close window"
        Title = "ImageToText Panda"; Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Assets/panda.ico")); Width = 300; Height = 200; Left = Top = -12000; WindowStartupLocation = WindowStartupLocation.Manual; ResizeMode = ResizeMode.CanMinimize; ShowActivated = false; WindowState = WindowState.Minimized; ShowInTaskbar = true; Content = new Image { Source = Ui.PandaPic, Margin = new(20) };
        StateChanged += (_, _) => { if (WindowState != WindowState.Minimized && !leaving) PandaWindow.Me.SetHidden(false); };
        Closing += (_, _) => { if (!leaving) { leaving = true; now = null; App.Quit(); } };
    }
    public static void Go() { if (now != null) return; now = new TaskbarHome(); now.Show(); }
    public static void Leave() { if (now is not { } d) return; now = null; d.leaving = true; d.Dispatcher.BeginInvoke(d.Close); }
    public static TaskbarHome Me => now;
}
