// SPDX-License-Identifier: Apache-2.0
using Avalonia.Controls;
using Avalonia.Input.Platform;
using LEGPortViewer.UI.Views;

namespace LEGPortViewer.UI.Services;

public sealed class DialogService : IDialogService
{
    private readonly MainWindow _main;
    private AboutWindow? _about;

    public DialogService(MainWindow main) => _main = main;

    public async Task<bool> ConfirmAsync(string title, string message, string confirmText)
    {
        var dlg = new MessageDialog(title, message, confirmText, showCancel: true);
        return await Show(dlg);
    }

    public async Task ShowMessageAsync(string title, string message)
    {
        var dlg = new MessageDialog(title, message, "OK", showCancel: false);
        await Show(dlg);
    }

    private async Task<bool> Show(MessageDialog dlg)
    {
        if (!_main.IsVisible)
        {
            _main.ShowFromTray();
        }

        return await dlg.ShowDialog<bool>(_main);
    }

    public async Task CopyToClipboardAsync(string text)
    {
        var clipboard = TopLevel.GetTopLevel(_main)?.Clipboard;
        if (clipboard is not null)
        {
            await clipboard.SetTextAsync(text);
        }
    }

    public void ShowAbout()
    {
        if (_about is { IsVisible: true })
        {
            _about.Activate();
            return;
        }

        _about = new AboutWindow();
        _about.Closed += OnAboutClosed;
        if (_main.IsVisible)
        {
            _about.Show(_main);
        }
        else
        {
            _about.Show();
        }
    }

    private void OnAboutClosed(object? sender, EventArgs e)
    {
        if (_about is not null)
        {
            _about.Closed -= OnAboutClosed;
            _about = null;
        }
    }

    public void CloseAll()
    {
        _about?.Close();
    }
}
