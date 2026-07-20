using System.Configuration;
using System.Data;
using System.Windows;

namespace DineOps
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Create folder in LocalAppData + create DineOps.db + create all tables (if missing)
            DatabaseHelper.InitializeDatabase();
        }
    }
}
