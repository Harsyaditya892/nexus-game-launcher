using Windows.Storage.Pickers;

namespace Nexus.App;

/// <summary>File/folder pickers for an unpackaged WinUI 3 app (they need the window handle).</summary>
internal static class Pickers
{
    private static IntPtr Hwnd => WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);

    public static async Task<string?> PickExecutableAsync()
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".exe");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, Hwnd);
        return (await picker.PickSingleFileAsync())?.Path;
    }

    public static async Task<string?> PickFolderAsync()
    {
        var picker = new FolderPicker();
        picker.FileTypeFilter.Add("*");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, Hwnd);
        return (await picker.PickSingleFolderAsync())?.Path;
    }
}
