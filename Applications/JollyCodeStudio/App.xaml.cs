using System.Windows;

namespace JollyCodeStudio
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            Services.ExceptionService.Attach(this);
            Services.Logger.Info("Application started");
            base.OnStartup(e);
        }
    }
}
