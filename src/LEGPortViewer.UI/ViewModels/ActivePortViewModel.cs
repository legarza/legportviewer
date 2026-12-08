// SPDX-License-Identifier: Apache-2.0
using CommunityToolkit.Mvvm.ComponentModel;
using LEGPortViewer.Core.Models;
using LEGPortViewer.Core.Services;

namespace LEGPortViewer.UI.ViewModels;

/// <summary>One row. Instances live as long as the (Protocol, Port, Pid) key stays present.</summary>
public sealed partial class ActivePortViewModel : ObservableObject, IDisposable
{
    private NetAddress _address;

    public ActivePortViewModel(in PortEntry entry, string processName)
    {
        Key = PortKey.From(entry);
        Protocol = entry.Protocol == PortProtocol.Tcp ? "TCP" : "UDP";
        IsUdp = entry.Protocol == PortProtocol.Udp;
        Port = entry.Port;
        PortText = entry.Port.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Pid = entry.Pid;
        PidText = entry.Pid > 0 ? entry.Pid.ToString(System.Globalization.CultureInfo.InvariantCulture) : "-";
        ProcessName = processName;
        Service = WellKnownServices.Get(entry.Port);
        Url = "http://localhost:" + PortText;
        _address = entry.LocalAddress;
        LocalAddress = _address.ToString();
        CurrentState = entry.State;
        State = entry.State.ToDisplay();
        IsListening = entry.State == PortState.Listen;
        IsEstablished = entry.State == PortState.Established;
    }

    internal PortKey Key { get; }

    /// <summary>Snapshot generation that last touched this row.</summary>
    internal int Generation { get; set; }

    internal bool InTarget { get; set; }

    internal PortState CurrentState { get; private set; }

    public string Protocol { get; }

    public bool IsUdp { get; }

    public int Port { get; }

    public string PortText { get; }

    public int Pid { get; }

    public string PidText { get; }

    public string? Service { get; }

    public bool HasService => Service is not null;

    public string Url { get; }

    public bool CanKill => Pid > 0;

    [ObservableProperty]
    public partial string LocalAddress { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProgramName))]
    public partial string ProcessName { get; set; }

    /// <summary>Process name, or the well-known service name when the owner is unknown.</summary>
    public string ProgramName =>
        (string.IsNullOrEmpty(ProcessName) || ProcessName == "-") ? (Service ?? "-") : ProcessName;

    [ObservableProperty]
    public partial string State { get; set; }

    [ObservableProperty]
    public partial bool IsListening { get; set; }

    [ObservableProperty]
    public partial bool IsEstablished { get; set; }

    /// <summary>Applies new values; property-changed fires only for fields that really changed.</summary>
    public void Update(in PortEntry entry, string processName)
    {
        CurrentState = entry.State;
        if (!_address.Equals(entry.LocalAddress))
        {
            _address = entry.LocalAddress;
            LocalAddress = _address.ToString();
        }

        if (!ReferenceEquals(ProcessName, processName))
        {
            ProcessName = processName;
        }

        string state = entry.State.ToDisplay();
        if (!ReferenceEquals(State, state))
        {
            State = state;
            IsListening = entry.State == PortState.Listen;
            IsEstablished = entry.State == PortState.Established;
        }
    }

    public bool Matches(string term) =>
        PortText.Contains(term, StringComparison.OrdinalIgnoreCase) ||
        PidText.Contains(term, StringComparison.OrdinalIgnoreCase) ||
        ProcessName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
        (Service?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false);

    public void Dispose()
    {
        // Rows own no unmanaged resources; disposal marks the instance as released so the owner can drop it.
        IsDisposed = true;
    }

    internal bool IsDisposed { get; private set; }
}
