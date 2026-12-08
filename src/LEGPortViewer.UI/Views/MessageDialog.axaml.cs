// SPDX-License-Identifier: Apache-2.0
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace LEGPortViewer.UI.Views;

/// <summary>Small modal used for confirmations and error messages.</summary>
public partial class MessageDialog : Window
{
    public MessageDialog()
    {
        InitializeComponent();
    }

    public MessageDialog(string title, string message, string okText, bool showCancel) : this()
    {
        Title = title;
        MessageText.Text = message;
        OkButton.Content = okText;
        CancelButton.IsVisible = showCancel;
        OkButton.Click += OnOk;
        CancelButton.Click += OnCancel;
    }

    private void OnOk(object? sender, RoutedEventArgs e) => Close(true);

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);

    protected override void OnClosed(EventArgs e)
    {
        OkButton.Click -= OnOk;
        CancelButton.Click -= OnCancel;
        base.OnClosed(e);
    }
}
