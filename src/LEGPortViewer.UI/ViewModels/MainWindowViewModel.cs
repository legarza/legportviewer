// SPDX-License-Identifier: Apache-2.0
using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LEGPortViewer.Core.Models;
using LEGPortViewer.Core.Services;
using LEGPortViewer.UI.Services;

namespace LEGPortViewer.UI.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private static readonly Comparison<ActivePortViewModel> RowOrder = static (a, b) =>
    {
        int c = a.Port.CompareTo(b.Port);
        if (c != 0) return c;
        c = a.Key.Protocol.CompareTo(b.Key.Protocol);
        return c != 0 ? c : a.Pid.CompareTo(b.Pid);
    };

    private readonly PortMonitor _monitor;
    private readonly IDialogService _dialogs;
    private readonly ProcessNameResolver _names = new();
    private readonly Dictionary<PortKey, ActivePortViewModel> _byKey = new();
    private readonly List<ActivePortViewModel> _target = new();
    private readonly List<PortKey> _staleKeys = new();
    private readonly DispatcherTimer _memoryTimer;
    private readonly Action _applyPending;
    private IReadOnlyList<PortEntry>? _pending;
    private string _term = string.Empty;
    private int _generation;
    private bool _windowVisible;
    private bool _disposed;

    public MainWindowViewModel(PortMonitor monitor, IDialogService dialogs)
    {
        _monitor = monitor;
        _dialogs = dialogs;
        _applyPending = ApplyPending;
        _monitor.SnapshotReady = OnSnapshotAsync;
        _memoryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _memoryTimer.Tick += OnMemoryTick;
        UpdateMemoryText();
        UpdateSummary();
    }

    public ObservableCollection<ActivePortViewModel> Ports { get; } = new();

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsPaused { get; set; }

    [ObservableProperty]
    public partial string MemoryText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SummaryText { get; set; } = string.Empty;

    public string PauseMenuText => IsPaused ? "Resume Monitoring" : "Pause Monitoring";

    public string PauseButtonText => IsPaused ? "Resume" : "Pause";

    /// <summary>True while the dashboard window is shown (rows are only materialized then).</summary>
    public bool IsWindowVisible => _windowVisible;

    partial void OnIsPausedChanged(bool value)
    {
        OnPropertyChanged(nameof(PauseMenuText));
        OnPropertyChanged(nameof(PauseButtonText));
        ApplyMonitorState();
        UpdateSummary();
    }

    partial void OnSearchTextChanged(string value)
    {
        _term = value.Trim();
        if (_windowVisible)
        {
            Rebuild();
        }
    }

    // ---- window lifecycle -------------------------------------------------------------------

    public void OnWindowShown()
    {
        _windowVisible = true;
        CancelDeferredTrim();
        ApplyMonitorState();
        UpdateMemoryText();
        _memoryTimer.Start();
        _ = _monitor.ScanNowAsync();
    }

    public void OnWindowHidden()
    {
        _windowVisible = false;
        _memoryTimer.Stop();
        ApplyMonitorState();
        ReleaseRows();
        _names.Clear();
        _pending = null;
        ScheduleDeferredTrim();
        UpdateMemoryText();
    }

    private CancellationTokenSource? _trimCts;

    /// <summary>Waits for the UI to drop its row containers, then compacts the heap off the UI thread.</summary>
    private void ScheduleDeferredTrim()
    {
        CancelDeferredTrim();
        var cts = new CancellationTokenSource();
        _trimCts = cts;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(750, cts.Token).ConfigureAwait(false);
                MemoryTrimmer.TrimOnHide();
                Avalonia.Threading.Dispatcher.UIThread.Post(UpdateMemoryText);
            }
            catch (OperationCanceledException)
            {
            }
        });
    }

    private void CancelDeferredTrim()
    {
        CancellationTokenSource? cts = _trimCts;
        _trimCts = null;
        if (cts is not null)
        {
            cts.Cancel();
            cts.Dispose();
        }
    }

    private void ApplyMonitorState() => _monitor.IsPaused = IsPaused || !_windowVisible;

    private void ReleaseRows()
    {
        Ports.Clear();
        foreach (ActivePortViewModel vm in _byKey.Values)
        {
            vm.Dispose();
        }

        _byKey.Clear();
        _byKey.TrimExcess();
        _target.Clear();
        _target.TrimExcess();
        _staleKeys.Clear();
        _staleKeys.TrimExcess();
        UpdateSummary();
    }

    // ---- snapshot handling ------------------------------------------------------------------

    private async Task OnSnapshotAsync(IReadOnlyList<PortEntry> snapshot)
    {
        if (!_windowVisible)
        {
            return;
        }

        _pending = snapshot;
        await Dispatcher.UIThread.InvokeAsync(_applyPending);
    }

    private void ApplyPending()
    {
        IReadOnlyList<PortEntry>? snapshot = _pending;
        _pending = null;
        if (snapshot is null || !_windowVisible || _disposed)
        {
            return;
        }

        int gen = ++_generation;
        for (int i = 0; i < snapshot.Count; i++)
        {
            PortEntry entry = snapshot[i];
            var key = PortKey.From(entry);
            string name = _names.Resolve(entry.Pid);
            if (_byKey.TryGetValue(key, out ActivePortViewModel? vm))
            {
                if (vm.Generation == gen)
                {
                    // Same (Protocol, Port, Pid) twice: accepted connections or v4+v6 binds. LISTEN wins.
                    if (entry.State == PortState.Listen && vm.CurrentState != PortState.Listen)
                    {
                        vm.Update(entry, name);
                    }

                    continue;
                }

                vm.Generation = gen;
                vm.Update(entry, name);
            }
            else
            {
                vm = new ActivePortViewModel(entry, name) { Generation = gen };
                _byKey.Add(key, vm);
            }
        }

        _staleKeys.Clear();
        foreach (KeyValuePair<PortKey, ActivePortViewModel> kv in _byKey)
        {
            if (kv.Value.Generation != gen)
            {
                _staleKeys.Add(kv.Key);
            }
        }

        foreach (PortKey key in _staleKeys)
        {
            _byKey[key].Dispose();
            _byKey.Remove(key);
        }

        _names.EndCycle();
        Rebuild();
    }

    /// <summary>Recomputes the visible rows and edits <see cref="Ports"/> in place (insert/move/remove only).</summary>
    private void Rebuild()
    {
        foreach (ActivePortViewModel vm in Ports)
        {
            vm.InTarget = false;
        }

        _target.Clear();
        foreach (ActivePortViewModel vm in _byKey.Values)
        {
            if (_term.Length == 0 || vm.Matches(_term))
            {
                _target.Add(vm);
            }
        }

        _target.Sort(RowOrder);
        foreach (ActivePortViewModel vm in _target)
        {
            vm.InTarget = true;
        }

        for (int i = Ports.Count - 1; i >= 0; i--)
        {
            if (!Ports[i].InTarget)
            {
                Ports.RemoveAt(i);
            }
        }

        for (int i = 0; i < _target.Count; i++)
        {
            ActivePortViewModel want = _target[i];
            if (i < Ports.Count && ReferenceEquals(Ports[i], want))
            {
                continue;
            }

            int found = -1;
            for (int j = i + 1; j < Ports.Count; j++)
            {
                if (ReferenceEquals(Ports[j], want))
                {
                    found = j;
                    break;
                }
            }

            if (found >= 0)
            {
                Ports.Move(found, i);
            }
            else
            {
                Ports.Insert(i, want);
            }
        }

        UpdateSummary();
    }

    private void UpdateSummary()
    {
        string state = IsPaused ? " (paused)" : string.Empty;
        SummaryText = _term.Length == 0
            ? $"{Ports.Count} ports{state}"
            : $"{Ports.Count} of {_byKey.Count} ports{state}";
    }

    // ---- status bar -------------------------------------------------------------------------

    private void OnMemoryTick(object? sender, EventArgs e) => UpdateMemoryText();

    private void UpdateMemoryText()
    {
        double heap = GC.GetTotalMemory(false) / 1048576d;
        double ws = Environment.WorkingSet / 1048576d;
        MemoryText = string.Create(CultureInfo.InvariantCulture, $"GC heap {heap:F1} MB  |  Working set {ws:F1} MB");
    }

    // ---- commands ---------------------------------------------------------------------------

    [RelayCommand]
    private Task CopyUrlAsync(ActivePortViewModel? row) =>
        row is null ? Task.CompletedTask : _dialogs.CopyToClipboardAsync(row.Url);

    [RelayCommand]
    private async Task OpenInBrowserAsync(ActivePortViewModel? row)
    {
        if (row is not null && !BrowserLauncher.TryOpen(row.Url))
        {
            await _dialogs.ShowMessageAsync("Open in Browser", "Could not launch the default browser.");
        }
    }

    [RelayCommand]
    private async Task KillAsync(ActivePortViewModel? row)
    {
        if (row is null || !row.CanKill)
        {
            return;
        }

        string self = row.Pid == Environment.ProcessId ? "\n\nThis is LEGPortViewer itself." : string.Empty;
        bool ok = await _dialogs.ConfirmAsync(
            "Kill Process",
            $"End process '{row.ProcessName}' (PID {row.Pid}) that owns {row.Protocol} port {row.Port}?{self}",
            "Kill Process");
        if (!ok)
        {
            return;
        }

        KillResult result = ProcessKiller.Kill(row.Pid, out string message);
        if (result != KillResult.Success)
        {
            await _dialogs.ShowMessageAsync("Could Not End Process", message);
        }

        await _monitor.ScanNowAsync();
    }

    [RelayCommand]
    private Task RefreshAsync() => _monitor.ScanNowAsync();

    [RelayCommand]
    private void TogglePause() => IsPaused = !IsPaused;

    [RelayCommand]
    private void FreeMemory()
    {
        _names.Clear();
        MemoryTrimmer.TrimNow();
        UpdateMemoryText();
    }

    [RelayCommand]
    private void OpenLicenses() => _dialogs.ShowAbout();

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CancelDeferredTrim();
        _memoryTimer.Stop();
        _memoryTimer.Tick -= OnMemoryTick;
        _monitor.SnapshotReady = null;
        ReleaseRows();
        _names.Dispose();
        _monitor.Dispose();
    }
}
