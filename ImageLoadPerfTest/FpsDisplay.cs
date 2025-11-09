using System.Diagnostics;

namespace ImageLoadPerfTest;

public class FpsDisplay : Label
{
    const string AnimationName = "FpsPulse";

    // Rolling windows
    public double ShortWindowSeconds { get; set; } = 1; // 1s avg
    public double LongWindowSeconds { get; set; } = 15; // 15s avg

    // Frame counters
    readonly Stopwatch _shortWindow = new();
    readonly Stopwatch _bucketWindow = new();
    int _shortFrames;
    int _bucketFrames;

    // Long-window history: enqueue one sample every ~0.5s
    readonly Queue<(double timestamp, int frames)> _history = new();

    bool _running;

    protected override void OnParentSet()
    {
        base.OnParentSet();
        if (Parent != null) Start();
        else Stop();
    }

    void Start()
    {
        if (_running) return;
        _running = true;

        _shortFrames = 0;
        _bucketFrames = 0;
        _history.Clear();
        _shortWindow.Restart();
        _bucketWindow.Restart();

        this.Animate(
            name: AnimationName,
            callback: _ =>
            {
                // One UI-thread "tick" = one frame
                _shortFrames++;
                _bucketFrames++;

                // 1s rolling average (sampled every >= 1s)
                if (_shortWindow.Elapsed.TotalSeconds >= ShortWindowSeconds)
                {
                    var fps1s = _shortFrames / _shortWindow.Elapsed.TotalSeconds;
                    var fps15 = ComputeLongAverageFps(); // use latest long avg we have

                    Text = $"FPS: {fps1s:F1}  (avg {LongWindowSeconds:F0}s: {fps15:F1})";

                    _shortFrames = 0;
                    _shortWindow.Restart();
                }

                // Feed the long-window history roughly twice per second
                if (_bucketWindow.Elapsed.TotalSeconds >= 0.5)
                {
                    AddLongSample(_bucketFrames);
                    _bucketFrames = 0;
                    _bucketWindow.Restart();
                }
            },
            start: 0, end: 1,
            length: 1000,
            rate: 16, // ~60Hz pulses (no color/style assumptions)
            easing: Easing.Linear,
            repeat: () => _running
        );
    }

    void Stop()
    {
        if (!_running) return;
        _running = false;
        this.AbortAnimation(AnimationName);
        _shortWindow.Reset();
        _bucketWindow.Reset();
        _history.Clear();
    }

    void AddLongSample(int frames)
    {
        var now = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
        _history.Enqueue((now, frames));

        // drop samples older than the long window
        var cutoff = now - LongWindowSeconds;
        while (_history.Count > 0 && _history.Peek().timestamp < cutoff)
            _history.Dequeue();
    }

    double ComputeLongAverageFps()
    {
        if (_history.Count == 0) return 0;

        // Sum frames in window and divide by actual span covered
        var totalFrames = 0;
        var oldest = _history.Peek().timestamp;
        var newest = _history.Last().timestamp;

        foreach (var (_, frames) in _history)
            totalFrames += frames;

        var span = newest - oldest;
        return span > 0 ? totalFrames / span : 0;
    }

    protected override void OnHandlerChanging(HandlerChangingEventArgs args)
    {
        base.OnHandlerChanging(args);
        if (args.NewHandler is null)
            Stop();
    }
}