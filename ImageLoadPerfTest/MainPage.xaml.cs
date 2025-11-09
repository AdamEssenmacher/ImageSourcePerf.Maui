using SkiaSharp;

namespace ImageLoadPerfTest;

public partial class MainPage
{
    private const int Rows = 10;
    private const int Cols = 10;
    private const int SquareSize = 20;

    private CancellationTokenSource? _cts;

    public static readonly BindableProperty UseSkiaProperty =
        BindableProperty.Create(nameof(UseSkia), typeof(bool), typeof(MainPage),
            propertyChanged: (bindable, _, _) => ((MainPage)bindable).Reset());

    public static readonly BindableProperty RefreshTimeMsProperty =
        BindableProperty.Create(nameof(RefreshTimeMs), typeof(double), typeof(MainPage), 500d,
            propertyChanged: (bindable, _, _) => ((MainPage)bindable).ResetDispatchTimer());

    private readonly List<byte[]> _imageBytes = new();

    public bool UseSkia
    {
        get => (bool)GetValue(UseSkiaProperty);
        set => SetValue(UseSkiaProperty, value);
    }

    public double RefreshTimeMs
    {
        get => (double)GetValue(RefreshTimeMsProperty);
        set => SetValue(RefreshTimeMsProperty, value);
    }

    private readonly Random _random = new();
    List<Image> _mauiImages = new();
    private readonly List<SkiaImageView> _skiaImages = new();

    public MainPage()
    {
        InitializeComponent();

        ImagesContainer.HeightRequest = Rows * SquareSize;
        ImagesContainer.WidthRequest = Cols * SquareSize;

        for (int i = 0; i < Rows; i++)
        {
            ImagesContainer.AddRowDefinition(new RowDefinition { Height = new GridLength(SquareSize, GridUnitType.Absolute) });
            for (int j = 0; j < Cols; j++)
            {
                ImagesContainer.AddColumnDefinition(new ColumnDefinition { Width = new GridLength(SquareSize, GridUnitType.Absolute) });
                var fill = new SKColor(
                    (byte)_random.Next(256),
                    (byte)_random.Next(256),
                    (byte)_random.Next(256),
                    255);
                using var bmp = new SKBitmap(4, 4);
                using var canvas = new SKCanvas(bmp);
                canvas.Clear(fill);
                using SKImage? img = SKImage.FromBitmap(bmp);
                using SKData? data = img.Encode(SKEncodedImageFormat.Png, 100);
                byte[] pngBytes = data.ToArray();
                _imageBytes.Add(pngBytes);
            }
        }

        Reset();
        ResetDispatchTimer();
    }

    private void ResetDispatchTimer()
    {
        _cts?.Cancel();
        CancellationTokenSource cts = _cts = new CancellationTokenSource();
        Dispatcher.StartTimer(TimeSpan.FromMilliseconds(RefreshTimeMs), () =>
        {
            UpdateImageSources();
            return !cts.IsCancellationRequested;
        });
    }

    private void Reset()
    {
        ImagesContainer.Children.Clear();
        _skiaImages.Clear();
        _mauiImages.Clear();

        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Cols; j++)
            {
                if (UseSkia)
                {
                    var image = new SkiaImageView
                    {
                        HeightRequest = SquareSize,
                        WidthRequest = SquareSize
                    };
                    _skiaImages.Add(image);
                    ImagesContainer.Children.Add(image);
                    Grid.SetRow(image, i);
                    Grid.SetColumn(image, j);
                }
                else
                {
                    var image = new Image
                    {
                        HeightRequest = SquareSize,
                        WidthRequest = SquareSize,
                    };
                    _mauiImages.Add(image);
                    ImagesContainer.Children.Add(image);
                    Grid.SetRow(image, i);
                    Grid.SetColumn(image, j);
                }
            }
        }
    }

    private void UpdateImageSources()
    {
        try
        {
            if (UseSkia)
            {
                foreach (SkiaImageView image in _skiaImages.ToArray())
                {
                    byte[] pngBytes = _imageBytes[_random.Next(_imageBytes.Count)];
                    image.Source = ImageSource.FromStream(() => new MemoryStream(pngBytes));
                }
            }
            else
            {
                foreach (Image image in _mauiImages.ToArray())
                {
                    byte[] pngBytes = _imageBytes[_random.Next(_imageBytes.Count)];
                    image.Source = ImageSource.FromStream(() => new MemoryStream(pngBytes));
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
        }
    }
}