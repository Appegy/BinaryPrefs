using System;
using System.Collections.Concurrent;

namespace Appegy.Storage
{
    /// <summary> Keeps every storage in its own file. The key is the file path. </summary>
    /// <remarks>
    /// A relative key is resolved against the current directory once, the first time the backend gets it, and keeps that file afterwards.
    /// A save writes a <c>.tmp</c> file and swaps it in with the previous version kept as <c>.bak</c>, so an interrupted write never loses the last good file.
    /// Loading falls back to the <c>.bak</c> file when the main file is damaged, and never deletes or overwrites a file it cannot read.
    /// </remarks>
    public sealed class FileStorageBackend : IStorageBackend
    {
        private readonly bool _writeOnBackgroundThread;
        private readonly ConcurrentDictionary<string, StorageFile> _files = new();

        /// <summary> The backend a <see cref="BinaryStorage"/> uses unless the builder is given another one. Writes on a background thread. </summary>
        public static FileStorageBackend Default { get; } = new();

        /// <param name="writeOnBackgroundThread">
        /// Whether files are written on a shared background thread. A save or delete then only queues the change and returns, and <see cref="Flush"/> waits for it.
        /// Without it every save and delete changes the files before returning.
        /// </param>
        public FileStorageBackend(bool writeOnBackgroundThread = true)
        {
            _writeOnBackgroundThread = writeOnBackgroundThread;
        }

        public byte[] Load(string key)
        {
            return FileOf(key).Load();
        }

        public void Save(string key, ReadOnlySpan<byte> data)
        {
            FileOf(key).Save(data, _writeOnBackgroundThread);
        }

        public void Delete(string key)
        {
            FileOf(key).Delete(_writeOnBackgroundThread);
        }

        public void Flush(string key)
        {
            FileOf(key).Flush();
        }

        private StorageFile FileOf(string key)
        {
            return _files.GetOrAdd(key, path => StorageFile.Of(path));
        }
    }
}
