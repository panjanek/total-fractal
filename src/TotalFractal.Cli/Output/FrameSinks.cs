using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading.Channels;
using TotalFractal.Infrastructure;

namespace TotalFractal.Cli.Output;

/// <summary>
/// Fixed-size frame buffers recycled between the render loop and the writers. Renting blocks once
/// <c>max</c> buffers are in flight, which bounds memory (4K BGRA = 33 MB per buffer) and throttles the
/// GPU loop to the speed of the slowest writer.
/// </summary>
public sealed class BufferPool
{
    private readonly ConcurrentBag<byte[]> _free = new();
    private readonly SemaphoreSlim _slots;
    private readonly int _size;

    public BufferPool(int size, int max)
    {
        _size = size;
        _slots = new SemaphoreSlim(max, max);
    }

    public byte[] Rent()
    {
        _slots.Wait();
        return _free.TryTake(out byte[]? b) ? b : new byte[_size];
    }

    public void Return(byte[] b)
    {
        _free.Add(b);
        _slots.Release();
    }
}

/// <summary>A consumer of rendered frames (BGRA, bottom-up rows). Takes ownership of the buffer.</summary>
public interface IFrameSink : IDisposable
{
    void Write(int frameIndex, byte[] bgra);

    /// <summary>First error raised by a background writer, if any (checked after each frame).</summary>
    Exception? Error { get; }

    /// <summary>Flush everything still queued and finalise the output.</summary>
    void Complete();
}

/// <summary>PNG sequence frame_00000.png ... encoded on several worker threads (PNG encoding, not the GPU, is the bottleneck).</summary>
public sealed class PngSequenceSink : IFrameSink
{
    private readonly string _dir;
    private readonly int _w, _h;
    private readonly BufferPool _pool;
    private readonly Channel<(int index, byte[] buf)> _queue = Channel.CreateUnbounded<(int, byte[])>();
    private readonly Task[] _workers;
    private volatile Exception? _error;

    public Exception? Error => _error;

    public PngSequenceSink(string dir, int width, int height, BufferPool pool, int workers)
    {
        _dir = dir;
        _w = width;
        _h = height;
        _pool = pool;
        Directory.CreateDirectory(dir);
        _workers = Enumerable.Range(0, Math.Max(1, workers)).Select(_ => Task.Run(WorkAsync)).ToArray();
    }

    public string PathFor(int frameIndex) => Path.Combine(_dir, $"frame_{frameIndex:D5}.png");

    public void Write(int frameIndex, byte[] bgra) => _queue.Writer.TryWrite((frameIndex, bgra));

    private async Task WorkAsync()
    {
        await foreach (var (index, buf) in _queue.Reader.ReadAllAsync())
        {
            try
            {
                if (_error is null)
                {
                    // Write to a temp name and rename, so an interrupted run never leaves a truncated
                    // frame that a resumed run would then skip as "already rendered".
                    string final = PathFor(index), temp = final + ".tmp.png";
                    ScreenshotWriter.Save(buf, _w, _h, temp);
                    File.Move(temp, final, overwrite: true);
                }
            }
            catch (Exception e)
            {
                _error ??= e;
            }
            finally
            {
                _pool.Return(buf);
            }
        }
    }

    public void Complete()
    {
        _queue.Writer.TryComplete();
        Task.WaitAll(_workers);
    }

    public void Dispose() => Complete();
}

/// <summary>
/// Pipes raw frames into ffmpeg (rawvideo BGRA on stdin, flipped upright with vflip) - no
/// intermediate PNGs. Frames are written by one background thread so rendering overlaps encoding.
/// </summary>
public sealed class FfmpegSink : IFrameSink
{
    private readonly Process _process;
    private readonly Stream _stdin;
    private readonly BufferPool _pool;
    private readonly int _frameBytes;
    private readonly Channel<byte[]> _queue = Channel.CreateUnbounded<byte[]>();
    private readonly Task _worker;
    private volatile Exception? _error;
    private bool _completed;
    private readonly string _output;

    public Exception? Error => _error;

    public FfmpegSink(string output, int width, int height, double fps, string codec, int crf, string ffmpeg, BufferPool pool)
    {
        _pool = pool;
        _frameBytes = width * height * 4;
        _output = output;
        string? dir = Path.GetDirectoryName(Path.GetFullPath(output));
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var psi = new ProcessStartInfo(ffmpeg)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = false,
            RedirectStandardError = false, // ffmpeg errors go straight to our console
            CreateNoWindow = true,
        };
        foreach (string arg in new[]
                 {
                     "-hide_banner", "-loglevel", "error", "-y",
                     "-f", "rawvideo", "-pix_fmt", "bgra", "-s", $"{width}x{height}",
                     "-r", fps.ToString(System.Globalization.CultureInfo.InvariantCulture), "-i", "-",
                     "-vf", "vflip", "-c:v", codec, "-crf", crf.ToString(), "-preset", "slow",
                     "-pix_fmt", "yuv420p",
                 })
            psi.ArgumentList.Add(arg);
        if (codec.Contains("265") || codec.Contains("hevc"))
        {
            psi.ArgumentList.Add("-tag:v");
            psi.ArgumentList.Add("hvc1"); // plays in QuickTime / browsers
        }
        psi.ArgumentList.Add("-movflags");
        psi.ArgumentList.Add("+faststart");
        psi.ArgumentList.Add(output);

        try
        {
            _process = Process.Start(psi) ?? throw new CliException($"Could not start '{ffmpeg}'.");
        }
        catch (Win32Exception)
        {
            throw new CliException($"ffmpeg not found ('{ffmpeg}'). Install it, put it on PATH, or pass --ffmpeg C:\\path\\to\\ffmpeg.exe.");
        }
        _stdin = _process.StandardInput.BaseStream;
        _worker = Task.Run(WorkAsync);
    }

    public void Write(int frameIndex, byte[] bgra) => _queue.Writer.TryWrite(bgra);

    private async Task WorkAsync()
    {
        await foreach (byte[] buf in _queue.Reader.ReadAllAsync())
        {
            try
            {
                if (_error is null)
                    await _stdin.WriteAsync(buf.AsMemory(0, _frameBytes));
            }
            catch (Exception e)
            {
                _error ??= new CliException($"ffmpeg stopped accepting frames ({e.Message}); see its error above.");
            }
            finally
            {
                _pool.Return(buf);
            }
        }
    }

    public void Complete()
    {
        if (_completed)
            return;
        _completed = true;
        _queue.Writer.TryComplete();
        _worker.Wait();
        try { _stdin.Close(); } catch (IOException) { }
        _process.WaitForExit();
        if (_process.ExitCode != 0 && _error is null)
            _error = new CliException($"ffmpeg exited with code {_process.ExitCode} while writing {_output}.");
    }

    public void Dispose()
    {
        Complete();
        _process.Dispose();
    }
}
