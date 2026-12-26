using AI.TeamHub.Application.Abstractions;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace AI.TeamHub.App.Platforms.Windows;

/// <summary>Uses the native Windows folder picker and attaches it to the MAUI window.</summary>
public sealed class WindowsProjectFolderPicker : IProjectFolderPicker
{
    public async Task<string?> PickFolderAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var mauiWindow = Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault();
        if (mauiWindow?.Handler?.PlatformView is not Microsoft.UI.Xaml.Window nativeWindow)
        {
            throw new InvalidOperationException("The native Windows application window is not available.");
        }

        var picker = new FolderPicker();
        picker.FileTypeFilter.Add("*");
        var windowHandle = WindowNative.GetWindowHandle(nativeWindow);
        InitializeWithWindow.Initialize(picker, windowHandle);

        var folder = await picker.PickSingleFolderAsync();
        cancellationToken.ThrowIfCancellationRequested();
        return folder?.Path;
    }
}
