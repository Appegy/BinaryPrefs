using System;
using System.Collections.Concurrent;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using Debug = UnityEngine.Debug;

namespace Appegy.Storage
{
    internal sealed class StorageFile
    {
        internal const string TempFileExtension = ".tmp";
        internal const string BackupFileExtension = ".bak";

        private const string WriterThreadName = "BinaryPrefs.Writer";
        private const int NoBuffering = 1;

        private static readonly ConcurrentDictionary<string, StorageFile> _files = new();
        private static readonly BlockingCollection<StorageFile> _scheduled = new();
        private static readonly object _threadLock = new();
        private static Thread _writerThread;

        private readonly string _main;
        private readonly string _temp;
        private readonly string _backup;
        private readonly object _publishGate = new();
        private readonly object _pendingLock = new();

        private StorageSnapshot? _pending;
        private bool _isScheduled;
        private bool _isPublishing;

        private StorageFile(string mainFilePath)
        {
            _main = mainFilePath;
            _temp = mainFilePath + TempFileExtension;
            _backup = mainFilePath + BackupFileExtension;
        }

        public static StorageFile Of(string filePath)
        {
            return _files.GetOrAdd(Path.GetFullPath(filePath).TrimEnd(Path.DirectorySeparatorChar), path => new StorageFile(path));
        }

        public byte[] Load()
        {
            lock (_pendingLock)
            {
                WaitForPublish();
                if (_pending != null)
                {
                    var pending = _pending.Value;
                    return pending.IsRemoval ? null : pending.Span.ToArray();
                }
            }
            return LoadFromDisk();
        }

        public void Save(ReadOnlySpan<byte> data, bool inBackground)
        {
            if (inBackground)
            {
                Schedule(StorageSnapshot.CopyOf(data));
                return;
            }
            TakePending()?.Release();
            Publish(data);
        }

        public void Delete(bool inBackground)
        {
            if (inBackground)
            {
                Schedule(StorageSnapshot.Removal);
                return;
            }
            TakePending()?.Release();
            Remove();
        }

        public void Flush()
        {
            var pending = TakePending(true);
            if (pending == null)
            {
                return;
            }
            var failure = PublishSnapshot(pending.Value);
            if (failure != null)
            {
                ExceptionDispatchInfo.Capture(failure).Throw();
            }
        }

        #region Pending change

        private void Schedule(StorageSnapshot snapshot)
        {
            StorageSnapshot? replaced;
            lock (_pendingLock)
            {
                replaced = _pending;
                _pending = snapshot;
                if (!_isScheduled)
                {
                    _isScheduled = true;
                    EnsureWriterThreadStarted();
                    _scheduled.Add(this);
                }
            }
            replaced?.Release();
        }

        private StorageSnapshot? TakePending(bool publish = false)
        {
            lock (_pendingLock)
            {
                WaitForPublish();
                var pending = _pending;
                _pending = null;
                _isPublishing = publish && pending != null;
                return pending;
            }
        }

        private void WaitForPublish()
        {
            while (_isPublishing)
            {
                Monitor.Wait(_pendingLock);
            }
        }

        private Exception PublishSnapshot(StorageSnapshot snapshot)
        {
            Exception failure = null;
            try
            {
                if (snapshot.IsRemoval)
                {
                    Remove();
                }
                else
                {
                    Publish(snapshot.Span);
                }
            }
            catch (Exception exception)
            {
                failure = exception;
            }
            lock (_pendingLock)
            {
                if (failure != null && _pending == null)
                {
                    _pending = snapshot;
                }
                else
                {
                    snapshot.Release();
                }
                _isPublishing = false;
                Monitor.PulseAll(_pendingLock);
            }
            return failure;
        }

        private void PublishScheduled()
        {
            StorageSnapshot snapshot;
            lock (_pendingLock)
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

            var failure = PublishSnapshot(snapshot);
            if (failure != null)
            {
                Debug.LogError($"Failed to save storage '{_main}'. Reason: {failure.Message}");
            }
        }

        private static void EnsureWriterThreadStarted()
        {
            if (_writerThread != null)
            {
                return;
            }
            lock (_threadLock)
            {
                if (_writerThread != null)
                {
                    return;
                }
                _writerThread = new Thread(WriteLoop)
                {
                    Name = WriterThreadName,
                    IsBackground = true
                };
                _writerThread.Start();
            }
        }

        private static void WriteLoop()
        {
            foreach (var file in _scheduled.GetConsumingEnumerable())
            {
                file.PublishScheduled();
            }
        }

        #endregion

        #region Disk

        private void Publish(ReadOnlySpan<byte> data)
        {
            lock (_publishGate)
            {
                WriteTemp(data);
                if (File.Exists(_main))
                {
                    File.Replace(_temp, _main, _backup);
                }
                else
                {
                    File.Move(_temp, _main);
                }
            }
        }

        private void Remove()
        {
            lock (_publishGate)
            {
                DeleteFileIfExists(_backup);
                DeleteFileIfExists(_main);
                DeleteFileIfExists(_temp);
            }
        }

        private byte[] LoadFromDisk()
        {
            lock (_publishGate)
            {
                if (!File.Exists(_main))
                {
                    if (!File.Exists(_temp) || !File.Exists(_backup))
                    {
                        return null;
                    }
                    File.Move(_temp, _main);
                }

                var main = File.ReadAllBytes(_main);
                if (StorageFormat.IsStructurallyValid(main))
                {
                    DeleteFileIfExists(_temp);
                    return main;
                }

                if (File.Exists(_backup))
                {
                    File.Replace(_backup, _main, null);
                    var backup = File.ReadAllBytes(_main);
                    if (StorageFormat.IsStructurallyValid(backup))
                    {
                        DeleteFileIfExists(_temp);
                        return backup;
                    }
                }

                DeleteFileIfExists(_main);
                return main;
            }
        }

        private void WriteTemp(ReadOnlySpan<byte> data)
        {
            EnsureDirectoryExists();
            using var stream = new FileStream(_temp, FileMode.Create, FileAccess.Write, FileShare.None, NoBuffering);
            stream.Write(data);
            stream.Flush(true);
        }

        private void EnsureDirectoryExists()
        {
            var directoryName = Path.GetDirectoryName(_main);
            if (!string.IsNullOrEmpty(directoryName) && !Directory.Exists(directoryName))
            {
                Directory.CreateDirectory(directoryName);
            }
        }

        private static void DeleteFileIfExists(string filePath)
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }

        #endregion
    }
}
