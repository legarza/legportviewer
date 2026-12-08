// SPDX-License-Identifier: Apache-2.0
using Avalonia.Controls;
using LEGPortViewer.UI.ViewModels;

namespace LEGPortViewer.UI.Views;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        DataContext = new AboutViewModel();
    }

    protected override void OnClosed(EventArgs e)
    {
        // Drop the large license strings as soon as the window goes away.
        (DataContext as AboutViewModel)?.Dispose();
        DataContext = null;
        base.OnClosed(e);
    }
}
