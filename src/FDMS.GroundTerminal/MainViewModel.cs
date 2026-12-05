/*
 * FILE          : MainViewModel.cs
 * PROJECT       : SENG3020 - Flight Data Management System (Group 4)
 * PROGRAMMER    : Nathanael Agnintedem Tsayem
 * FIRST VERSION : 2026-11-14
 * DESCRIPTION   :
 *    View model for the main window. Shows live telemetry when real-time
 *    mode is on (REQ-FN-040), runs searches (REQ-FN-050), exports results
 *    (GOL-FN-060) and keeps the event log and packet counters.
 */

using System.Collections.ObjectModel;
using System.IO;
using FDMS.GroundTerminal.Core;

namespace FDMS.GroundTerminal;

//
// CLASS       : MainViewModel
// DESCRIPTION : All state and commands for MainWindow.
//
public sealed class MainViewModel : ViewModelBase
{
    private const int MaxLogLines = 200;
    private const string LogTimeFormat = "HH:mm:ss";

    private readonly ITelemetryRepository repository;
    private readonly PacketProcessor processor;
    private readonly IFileDialogService fileDialog;
    private readonly Action<Action> runOnUi;
    private readonly int maxLiveRows;

    private bool isRealTime = true;
    private bool isBusy;
    private int connectionCount;
    private string searchTail = string.Empty;
    private string searchFrom = string.Empty;
    private string searchTo = string.Empty;
    private string statusText = "Ready.";
    private ObservableCollection<TelemetryRow> searchResults = new();

    public MainViewModel(ITelemetryRepository repository, PacketProcessor processor, TelemetryListener listener,
        IFileDialogService fileDialog, Action<Action> runOnUi, int maxLiveRows)
    {
        this.repository = repository;
        this.processor = processor;
        this.fileDialog = fileDialog;
        this.runOnUi = runOnUi;
        this.maxLiveRows = maxLiveRows;

        processor.TelemetryAccepted += row => runOnUi(() => OnTelemetryAccepted(row));
        processor.PacketRejected += result => runOnUi(() => OnPacketRejected(result));
        listener.ConnectionCountChanged += count => runOnUi(() => OnConnectionCountChanged(count));
        listener.ListenerError += message => runOnUi(() => AddLog($"[ERROR] {message}"));

        EnableRealTimeCommand = new RelayCommand(() => IsRealTime = true, () => !IsRealTime);
        DisableRealTimeCommand = new RelayCommand(() => IsRealTime = false, () => IsRealTime);
        SearchCommand = new RelayCommand(async () => await SearchAsync(), () => !isBusy);
        ExportCommand = new RelayCommand(Export, () => !IsRealTime && SearchResults.Count > 0);
        RefreshTailsCommand = new RelayCommand(async () => await RefreshTailsAsync());
        ClearLiveCommand = new RelayCommand(() => LiveTelemetry.Clear());
    }

    public ObservableCollection<TelemetryRow> LiveTelemetry { get; } = new();
    public ObservableCollection<string> EventLog { get; } = new();
    public ObservableCollection<string> TailNumbers { get; } = new();

    public ObservableCollection<TelemetryRow> SearchResults
    {
        get => searchResults;
        private set
        {
            if (SetField(ref searchResults, value))
            {
                OnPropertyChanged(nameof(DisplayedRows));
            }
        }
    }

    public RelayCommand EnableRealTimeCommand { get; }
    public RelayCommand DisableRealTimeCommand { get; }
    public RelayCommand SearchCommand { get; }
    public RelayCommand ExportCommand { get; }
    public RelayCommand RefreshTailsCommand { get; }
    public RelayCommand ClearLiveCommand { get; }

    public bool IsRealTime
    {
        get => isRealTime;
        set
        {
            if (SetField(ref isRealTime, value))
            {
                OnPropertyChanged(nameof(ModeText));
                OnPropertyChanged(nameof(DisplayedRows));
                OnPropertyChanged(nameof(GridNote));
                AddLog(value ? "Real-time mode enabled." : "Real-time mode disabled.");
            }
        }
    }

    public string ModeText => IsRealTime
        ? "REAL-TIME MODE: ENABLED"
        : "REAL-TIME MODE: DISABLED - SHOWING SEARCH RESULTS";

    // The grid shows live data in real-time mode and search results otherwise
    public ObservableCollection<TelemetryRow> DisplayedRows => IsRealTime ? LiveTelemetry : SearchResults;

    public string GridNote => IsRealTime
        ? $"Newest {maxLiveRows} records received this session (newest first)."
        : $"{SearchResults.Count} search result(s).";

    public string SearchTail { get => searchTail; set => SetField(ref searchTail, value); }
    public string SearchFrom { get => searchFrom; set => SetField(ref searchFrom, value); }
    public string SearchTo { get => searchTo; set => SetField(ref searchTo, value); }
    public string StatusText { get => statusText; private set => SetField(ref statusText, value); }

    public string CounterText =>
        $"Aircraft connected: {connectionCount}   Received: {processor.ReceivedCount}   " +
        $"Accepted: {processor.AcceptedCount}   Rejected: {processor.RejectedCount}   " +
        $"Missing: {processor.MissingCount}";

    //
    // METHOD      : AddLog
    // DESCRIPTION : Adds a time-stamped line to the top of the event log.
    // PARAMETERS  : string message : the text
    // RETURNS     : void
    //
    public void AddLog(string message)
    {
        EventLog.Insert(0, $"{DateTime.Now.ToString(LogTimeFormat)}  {message}");
        if (EventLog.Count > MaxLogLines)
        {
            EventLog.RemoveAt(EventLog.Count - 1);
        }
    }

    private void OnTelemetryAccepted(TelemetryRow row)
    {
        if (IsRealTime)
        {
            LiveTelemetry.Insert(0, row);
            if (LiveTelemetry.Count > maxLiveRows)
            {
                LiveTelemetry.RemoveAt(LiveTelemetry.Count - 1);
            }
        }

        if (!TailNumbers.Contains(row.TailNumber))
        {
            TailNumbers.Add(row.TailNumber);
        }

        OnPropertyChanged(nameof(CounterText));
    }

    private void OnPacketRejected(PacketProcessingResult result)
    {
        AddLog($"[{result.Outcome}] {result.Reason}");
        OnPropertyChanged(nameof(CounterText));
    }

    private void OnConnectionCountChanged(int count)
    {
        connectionCount = count;
        AddLog($"Aircraft connections: {count}.");
        OnPropertyChanged(nameof(CounterText));
    }

    //
    // METHOD      : SearchAsync
    // DESCRIPTION : Validates the search boxes, queries the repository and shows
    //               the results (switches real-time mode off).
    // PARAMETERS  : none
    // RETURNS     : Task
    //
    private async Task SearchAsync()
    {
        if (!SearchCriteria.TryCreate(SearchTail, SearchFrom, SearchTo, out SearchCriteria? criteria, out string error))
        {
            StatusText = error;
            return;
        }

        isBusy = true;
        StatusText = "Searching...";
        try
        {
            IReadOnlyList<TelemetryRow> rows = await repository.SearchAsync(criteria, CancellationToken.None);
            SearchResults = new ObservableCollection<TelemetryRow>(rows);
            IsRealTime = false;
            OnPropertyChanged(nameof(GridNote));
            StatusText = $"Search found {rows.Count} record(s).";
        }
        catch (Exception ex)
        {
            StatusText = $"Search failed: {ex.Message}";
            AddLog($"[ERROR] Search failed: {ex.Message}");
        }
        finally
        {
            isBusy = false;
        }
    }

    private void Export()
    {
        string tail = string.IsNullOrWhiteSpace(SearchTail) ? "ALL" : SearchTail.Trim().ToUpperInvariant();
        string? path = fileDialog.AskSavePath($"FDMS_{tail}_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
        if (path == null)
        {
            return;
        }

        try
        {
            int count = TelemetryExporter.Export(SearchResults, path);
            StatusText = $"Exported {count} record(s) to {Path.GetFileName(path)}.";
            AddLog($"Exported {count} record(s) to {path}.");
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            StatusText = $"Export failed: {ex.Message}";
        }
    }

    private async Task RefreshTailsAsync()
    {
        try
        {
            IReadOnlyList<string> tails = await repository.GetTailNumbersAsync(CancellationToken.None);
            TailNumbers.Clear();
            foreach (string tail in tails)
            {
                TailNumbers.Add(tail);
            }
        }
        catch (Exception ex)
        {
            AddLog($"[ERROR] Could not load tail numbers: {ex.Message}");
        }
    }
}
