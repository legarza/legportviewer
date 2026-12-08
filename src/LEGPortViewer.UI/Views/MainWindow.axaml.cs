// SPDX-License-Identifier: Apache-2.0
using Avalonia.Controls;
using LEGPortViewer.UI.ViewModels;

namespace LEGPortViewer.UI.Views;

public partial class MainWindow : Window
{
    /// <summary>Set by the application right before it shuts down so the close is not turned into a hide.</summary>
    public bool AllowClose { get; set; }

    public MainWindow()
    {
        InitializeComponent();
    }

    /// <summary>Hides to the tray, releasing transient UI state.</summary>
    public void HideToTray()
    {
        Hide();
        (DataContext as MainWindowViewModel)?.OnWindowHidden();
    }

    public void ShowFromTray()
    {
        if (!IsVisible)
        {
            Show();
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        (DataContext as MainWindowViewModel)?.OnWindowShown();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (!AllowClose)
        {
            e.Cancel = true;
            HideToTray();
        }

        base.OnClosing(e);
    }
}
