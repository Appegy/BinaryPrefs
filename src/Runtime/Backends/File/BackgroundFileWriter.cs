using System;
using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using System.Threading;
using Debug = UnityEngine.Debug;

namespace Appegy.Storage
{
    internal sealed class BackgroundFileWriter
    {
        private const string ThreadName = "BinaryPrefs.Writer";

        private static readonly BlockingCollection<BackgroundFileWriter> _scheduled = new();
        private static readonly object _threadLock = new();
        private static Thread _thread;

        private readonly StorageFile _file;
        private readonly object _lock = new();

        private StorageSnapshot? _pending;
        private bool _isScheduled;
        private bool _isPublishing;

        public BackgroundFileWriter(StorageFile file)
        {
            _file = file;
        }

        public void Schedule(ReadOnlySpan<byte> data)
        {
            var snapshot = StorageSnapshot.CopyOf(data);
            StorageSnapshot? replaced;
            lock (_lock)
            {
                replaced = _pending;
                _pending = snapshot;
                if (!_isScheduled)
                {
                    _isScheduled = true;
                    EnsureThreadStarted();
                    _scheduled.Add(this);
                }
            }
            replaced?.Release();
        }

        public void Cancel()
        {
            TakePending()?.Release();
        }

        public void Complete()
        {
            var pending = TakePending(true);
            if (pending == null)
            {
                return;
            }
            var failure = Publish(pending.Value);
            if (failure != null)
            {
                ExceptionDispatchInfo.Capture(failure).Throw();
            }
        }

        private StorageSnapshot? TakePending(bool publish = false)
        {
            lock (_lock)
            {
                while (_isPublishing)
                {
                    Monitor.Wait(_lock);
                }
                var pending = _pending;
                _pending = null;
                _isPublishing = publish && pending != null;
                return pending;
            }
        }

        private Exception Publish(StorageSnapshot snapshot)
        {
            Exception failure = null;
            try
            {
                _file.Publish(snapshot.Span);
            }
            catch (Exception exception)
            {
                failure = exception;
            }
            lock (_lock)
            {
                if (failure != null)
                {
                    KeepForRetry(snapshot);
                }
                else
                {
                    snapshot.Release();
                }
                _isPublishing = false;
                Monitor.PulseAll(_lock);
            }
            return failure;
        }

        private void KeepForRetry(StorageSnapshot snapshot)
        {
            if (_pending == null)
            {
                _pending = snapshot;
            }
            else
            {
                snapshot.Release();
            }
        }

        private void PublishScheduled()
        {
            StorageSnapshot snapshot;
            lock (_lock)
            {
                _isScheduled = false;
                if (_pending == null)
                {
                    return;
                }
                snapshot = _pending.Value;
                _pending = null;
                _isPublishing = true;
            }

            var failure = Publish(snapshot);
            if (failure != null)
            {
                Debug.LogError($"Failed to save storage '{_file.Main}'. Reason: {failure.Message}");
            }
        }

        private static void EnsureThreadStarted()
        {
            if (_thread != null)
            {
                return;
            }
            lock (_threadLock)
            {
                if (_thread != null)
                {
                    return;
                }
                _thread = new Thread(WriteLoop)
                {
                    Name = ThreadName,
                    IsBackground = true
                };
                _thread.Start();
            }
        }

        private static void WriteLoop()
        {
            foreach (var writer in _scheduled.GetConsumingEnumerable())
            {
                writer.PublishScheduled();
            }
        }
    }
}
