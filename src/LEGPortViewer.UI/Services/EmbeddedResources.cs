// SPDX-License-Identifier: Apache-2.0
using System.Reflection;

namespace LEGPortViewer.UI.Services;

/// <summary>Reads legal files embedded in the assembly (works under Native AOT).</summary>
public static class EmbeddedResources
{
    public const string ThirdPartyNotices = "THIRD-PARTY-NOTICES.txt";
    public const string License = "LICENSE";
    public const string Notice = "NOTICE";

    public static string ReadText(string logicalName)
    {
        Assembly asm = typeof(EmbeddedResources).Assembly;
        using Stream? stream = asm.GetManifestResourceStream(logicalName);
        if (stream is null)
        {
            return $"Embedded resource '{logicalName}' was not found.";
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static string Version
    {
        get
        {
            string? v = typeof(EmbeddedResources).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            int plus = v?.IndexOf('+') ?? -1;
            return plus >= 0 ? v![..plus] : v ?? "1.0.0";
        }
    }
}
