// SPDX-License-Identifier: Apache-2.0
using LEGPortViewer.UI.Services;

namespace LEGPortViewer.UI.ViewModels;

public sealed class AboutViewModel : IDisposable
{
    public string Title => "LEGPortViewer";

    public string VersionText => $"Version {EmbeddedResources.Version}";

    public string Summary =>
        "LEGPortViewer is licensed under the Apache License, Version 2.0. You may use, modify and redistribute it " +
        "under the terms of that license. It is provided \"AS IS\", without warranties or conditions of any kind. " +
        "Third-party components keep their own copyright and license, reproduced below.";

    public string? ThirdPartyNotices { get; private set; } = EmbeddedResources.ReadText(EmbeddedResources.ThirdPartyNotices);

    public string? LicenseText { get; private set; } = EmbeddedResources.ReadText(EmbeddedResources.License);

    public void Dispose()
    {
        ThirdPartyNotices = null;
        LicenseText = null;
    }
}
