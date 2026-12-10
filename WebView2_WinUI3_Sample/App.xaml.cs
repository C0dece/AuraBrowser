using Microsoft.UI.Xaml;
using WebView2_WinUI3_Sample.Services;

namespace WebView2_WinUI3_Sample
{
    public partial class App : Application
    {
        public static BrowserState State { get; private set; } = null!;

        private Window? m_window;

        public App()
        {
            State = new BrowserState();
            this.InitializeComponent();
        }

        protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
        {
            m_window = new MainWindow();
            m_window.Activate();
        }
    }
}
