/*
 * FILE          : App.xaml.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Nathanael Agnintedem Tsayem
 * FIRST VERSION : 2026-11-13
 * DESCRIPTION   :
 *    Start-up of the ground terminal. Builds the repository, processor,
 *    listener and view model (all dependencies are created here) and
 *    opens the telemetry socket.
 */

using System.Net.Sockets;
using System.Windows;
using FDMS.Common;
using FDMS.GroundTerminal.Core;

namespace FDMS.GroundTerminal;

//
// CLASS       : App
// DESCRIPTION : WPF application object.
//
public partial class App : Application
{
    private readonly CancellationTokenSource shutdown = new();
    private TelemetryListener? listener;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        AppSettings settings = AppSettings.Load();
        bool useSql = !settings.UseInMemoryDatabase && !string.IsNullOrWhiteSpace(settings.ConnectionString);

        ITelemetryRepository repository = useSql
            ? new SqlTelemetryRepository(settings.ConnectionString)
            : new InMemoryTelemetryRepository();

        var processor = new PacketProcessor(repository, new ChecksumCalculator());
        listener = new TelemetryListener(settings.ListenPort, processor);

        var viewModel = new MainViewModel(repository, processor, listener, new FileDialogService(),
            action => Dispatcher.BeginInvoke(action), settings.MaxLiveRows);

        try
        {
            _ = listener.StartAsync(shutdown.Token);
        }
        catch (SocketException ex)
        {
            MessageBox.Show($"Cannot open TCP port {settings.ListenPort}: {ex.Message}", "FDMS Ground Terminal",
                MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        string database = useSql ? "SQL Server database" : "IN-MEMORY database";
        viewModel.AddLog($"Telemetry socket open on TCP port {listener.Port}. Using {database}.");
        viewModel.RefreshTailsCommand.Execute(null);

        var window = new MainWindow { DataContext = viewModel };
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        shutdown.Cancel();
        listener?.Stop();
        base.OnExit(e);
    }
}
