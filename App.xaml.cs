using System.Configuration;
using System.Data;
using System.Windows;

namespace ImageViewer
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            var window = new MainWindow();
            window.Show();

            // 接收图片拖拽到 exe 上 
            if (e.Args.Length > 0)
            {
                window.OpenFiles(e.Args);
            }
        }
    }

}
