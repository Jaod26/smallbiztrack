using System.Collections.Concurrent;
using SmallBizTrackG4.Models;

namespace SmallBizTrackG4.Services
{
    /// <summary>
    /// THREAD 1 - Activity logger (producer/consumer).
    /// Any thread calls Enqueue(); one background thread drains a BlockingCollection and appends to a log file,
    /// so writing the log never slows down the cashier screen.
    /// </summary>
    public sealed class ActivityLogger : IDisposable
    {
        private readonly BlockingCollection<string> _queue = new(new ConcurrentQueue<string>());
        private readonly Thread _thread;
        private readonly string _path;

        public ActivityLogger(string path)
        {
            _path = path;
            _thread = new Thread(Run) { IsBackground = true, Name = "ActivityLogger" };
            _thread.Start();
        }

        public void Enqueue(string line)
        {
            try { if (!_queue.IsAddingCompleted) _queue.Add(line); }
            catch (InvalidOperationException) { /* already shutting down */ }
        }

        private void Run()
        {
            try
            {
                string? dir = Path.GetDirectoryName(_path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            }
            catch (Exception) { /* logging is best-effort */ }

            foreach (string line in _queue.GetConsumingEnumerable())
            {
                try { File.AppendAllText(_path, line + Environment.NewLine); }
                catch (Exception) { /* never crash the app because of the log */ }
            }
        }

        public void Dispose()
        {
            _queue.CompleteAdding();
            _thread.Join(2000);
            _queue.Dispose();
        }
    }

    /// <summary>
    /// THREAD 2 - Auto-save. Wakes up every few seconds and writes the data file if anything changed.
    /// </summary>
    public sealed class AutoSaveWorker : IDisposable
    {
        private readonly StoreService _service;
        private readonly TimeSpan _interval;
        private readonly ManualResetEventSlim _stop = new(false);
        private readonly Thread _thread;
        private bool _stopped;

        public event Action<string>? SaveFailed;

        public AutoSaveWorker(StoreService service, TimeSpan interval)
        {
            _service = service;
            _interval = interval;
            _thread = new Thread(Run) { IsBackground = true, Name = "AutoSave" };
        }

        public void Start() => _thread.Start();

        private void Run()
        {
            while (!_stop.Wait(_interval))
            {
                try { _service.SaveIfDirty(); }
                catch (SmallBizException ex)
                {
                    _service.Log("Auto-save failed: " + ex.Message);
                    SaveFailed?.Invoke(ex.Message);
                }
                catch (Exception ex)
                {
                    _service.Log("Auto-save crashed: " + ex.Message);
                }
            }
        }

        /// <summary>Stops the thread and does one last save. Throws if the final save fails.</summary>
        public void Stop()
        {
            if (_stopped) return;
            _stopped = true;
            _stop.Set();
            if (_thread.IsAlive) _thread.Join(3000);
            _service.SaveIfDirty();
        }

        public void Dispose()
        {
            try { Stop(); } catch (SmallBizException) { /* caller already had a chance to handle */ }
            _stop.Dispose();
        }
    }

    /// <summary>
    /// THREAD 3 - Low-stock monitor. Checks inventory in the background and raises an event
    /// (on the worker thread) when the list of low-stock products changes.
    /// UI code must marshal back to the UI thread with BeginInvoke.
    /// </summary>
    public sealed class LowStockMonitor : IDisposable
    {
        private readonly StoreService _service;
        private readonly TimeSpan _interval;
        private readonly ManualResetEventSlim _stop = new(false);
        private readonly Thread _thread;
        private string _lastSignature = "<none>";

        public event Action<IReadOnlyList<Product>>? LowStockChanged;

        public LowStockMonitor(StoreService service, TimeSpan interval)
        {
            _service = service;
            _interval = interval;
            _thread = new Thread(Run) { IsBackground = true, Name = "LowStockMonitor" };
        }

        public void Start() => _thread.Start();

        private void Run()
        {
            do
            {
                try
                {
                    List<Product> low = _service.GetLowStockProducts();
                    string signature = string.Join(",", low.Select(p => $"{p.Id}:{p.Stock}"));
                    if (signature != _lastSignature)
                    {
                        _lastSignature = signature;
                        LowStockChanged?.Invoke(low);
                    }
                }
                catch (Exception ex)
                {
                    _service.Log("Low-stock monitor error: " + ex.Message);
                }
            }
            while (!_stop.Wait(_interval));
        }

        private bool _disposed;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _stop.Set();
            if (_thread.IsAlive) _thread.Join(2000);
            _stop.Dispose();
        }
    }
}
