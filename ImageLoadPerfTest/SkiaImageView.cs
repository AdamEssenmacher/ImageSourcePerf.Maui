using SkiaSharp;
using SkiaSharp.Views.Maui;
using SkiaSharp.Views.Maui.Controls;

namespace ImageLoadPerfTest;

public enum SkiaAspect
{
    Fit,
    Fill,
    Center
}

public class SkiaImageView : SKCanvasView
{
    public static readonly BindableProperty SourceProperty = BindableProperty.Create(nameof(Source),
        typeof(ImageSource),
        typeof(SkiaImageView),
        propertyChanged: (b, _, _) => ((SkiaImageView)b).SourceChanged());

    public SkiaImageView()
    {
        SizeChanged += OnSizeChanged;
        PaintSurface += OnPaintSurface;
    }

    private void OnPaintSurface(object? sender, SKPaintSurfaceEventArgs e)
    {
        SKCanvas canvas = e.Surface.Canvas;
        canvas.Clear();

        SKImage? image = _image;
        if (image is null)
            return;

        SKRectI dest = e.Info.Rect;
        SKRect src = new SKRect(0, 0, image.Width, image.Height);

        SKRect fitRect = CalculateDestRect(src, dest, SkiaAspect.Fill);
        var sampling = new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear);
        canvas.DrawImage(image, fitRect, sampling);
    }

    private static SKRect CalculateDestRect(SKRect src, SKRect dest, SkiaAspect aspect)
    {
        if (aspect == SkiaAspect.Center)
        {
            // draw at native size centered (clipped if larger)
            var x = dest.MidX - src.Width / 2f;
            var y = dest.MidY - src.Height / 2f;
            return new SKRect(x, y, x + src.Width, y + src.Height);
        }

        float scaleX = dest.Width / src.Width;
        float scaleY = dest.Height / src.Height;

        float scale = aspect switch
        {
            SkiaAspect.Fill => Math.Max(scaleX, scaleY),
            _ => Math.Min(scaleX, scaleY) // Fit
        };

        float w = src.Width * scale;
        float h = src.Height * scale;
        float left = dest.MidX - w / 2f;
        float top = dest.MidY - h / 2f;
        return new SKRect(left, top, left + w, top + h);
    }

    private void OnSizeChanged(object? sender, EventArgs e)
    {
        if (Height <= 0 || Width <= 0)
        {
            if (_resizeTcs.Task.IsCompleted)
            {
                // Got resized to 0.
                _resizeTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
            }
        }
        else
        {
            _resizeTcs.TrySetResult();
        }
    }

    private SKImage? _image;
    private CancellationTokenSource? _loadImageCts;
    private TaskCompletionSource _resizeTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public ImageSource? Source
    {
        get => (ImageSource?)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    private void InvalidateUI()
    {
        if (Dispatcher.IsDispatchRequired)
            Dispatcher.Dispatch(InvalidateSurface);
        else
            InvalidateSurface();
    }

    private void SourceChanged()
    {
        if (Dispatcher.IsDispatchRequired)
            Dispatcher.Dispatch(LoadImage);
        else
            LoadImage();
    }

    private async void LoadImage()
    {
        try
        {
            if (_loadImageCts is not null)
            {
                await _loadImageCts.CancelAsync();
                _loadImageCts.Dispose();
            }

            CancellationTokenSource cts = _loadImageCts = new();

            _image?.Dispose();
            _image = null;
            InvalidateUI();

            StreamImageSource? source = Source as StreamImageSource;
            if (source is null)
                return;

            if (Width > 0 && Height > 0)
                _resizeTcs.TrySetResult();

            CancellationToken cancellationToken = cts.Token;
            // Wait until we have a non-zero target size
            await _resizeTcs.Task.WaitAsync(cancellationToken);

            if (cts.IsCancellationRequested)
                return;

            await using Stream? stream = await source.Stream(cancellationToken);
            if (stream is null)
                return;
            if (cts.IsCancellationRequested)
                return;
            if (stream.CanSeek && stream.Position != 0)
                stream.Position = 0;

            SKImage? image = null;
            await Task.Run(() =>
            {
                using var bm = SKBitmap.Decode(stream);
                if (bm is null) return;

                using var surface = SKSurface.Create(new SKImageInfo(bm.Width, bm.Height));
                surface.Canvas.DrawBitmap(bm, 0, 0);
                surface.Canvas.Flush();
                image = surface.Snapshot(); // owns its pixels
            }, cancellationToken);

            if (image is null)
                return;
            if (cts.IsCancellationRequested)
            {
                image.Dispose();
                return;
            }

            _image = image;
            InvalidateUI();
        }
        catch (TaskCanceledException)
        {
            //
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
        }
    }
}