using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Skyggn.Services;

namespace Skyggn.Models;

// one thumbnail in the thumbnails page's preview: a sample file, or one the user chose
public sealed class PreviewItem(string path, string label) : INotifyPropertyChanged
{
    // one thumbnail is made at a time. requests that come in meanwhile (a slider being dragged
    // sends one per step) fold into a single one made after it, with the settings as they are then:
    // made one each, they queued up and the preview fell seconds behind the slider.
    // HRESULT_FROM_WIN32(ERROR_NOT_FOUND): the engine found no picture in the file
    private const int NoPicture = unchecked((int)0x80070490);

    private bool _making;
    private bool _again;
    private uint _size;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Path { get; } = path;

    public string Label { get; } = label;

    public ImageSource? Image { get; private set; }

    // what shows instead of the picture: that it is being made, or why there is none
    public string Hint { get; private set; } = Text.Get("PreviewMaking");

    // makes the thumbnail again with the current settings, at `size` like explorer asks for. called
    // on the ui thread only, which the awaits return to, so the flags need no lock.
    public async Task UpdateAsync(uint size)
    {
        _size = size;
        if (_making)
        {
            _again = true;
            return;
        }
        _making = true;
        try
        {
            do
            {
                _again = false;
                await MakeAsync(_size);
            } while (_again);
        }
        finally
        {
            _making = false;
        }
    }

    private async Task MakeAsync(uint size)
    {
        try
        {
            Show(await BitmapOf(await Task.Run(() => Engine.Thumbnail(Path, size))), "");
        }
        // no picture with the tile turned off leaves explorer to draw windows' icon, so the preview
        // draws it too: it showed an "unexpected hresult" error instead
        catch (EngineException error) when (error.HResult32 == NoPicture)
        {
            try
            {
                Show(await BitmapOf(await Task.Run(() => ShellIcon.Pixels(Path, (int)size))), "");
            }
            catch (Exception iconError) when (iconError is COMException or InvalidOperationException)
            {
                Show(null, Text.Format("PreviewFailed", iconError.Message));
            }
        }
        catch (EngineException error)
        {
            Show(null, Text.Format("PreviewFailed", error.Message));
        }
    }

    private static async Task<WriteableBitmap> BitmapOf((byte[] Pixels, int Width, int Height) picture)
    {
        var bitmap = new WriteableBitmap(picture.Width, picture.Height);
        using (var stream = bitmap.PixelBuffer.AsStream())
        {
            await stream.WriteAsync(picture.Pixels);
        }
        return bitmap;
    }

    private void Show(ImageSource? image, string hint)
    {
        Image = image;
        Hint = hint;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Image)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Hint)));
    }
}
