// SPDX-License-Identifier: Apache-2.0
namespace LEGPortViewer.UI.Services;

/// <summary>UI interactions the view models need, kept behind an interface so they stay UI-framework free.</summary>
public interface IDialogService
{
    Task<bool> ConfirmAsync(string title, string message, string confirmText);

    Task ShowMessageAsync(string title, string message);

    Task CopyToClipboardAsync(string text);

    void ShowAbout();
}
