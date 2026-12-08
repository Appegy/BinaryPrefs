using System;

namespace Appegy.Storage
{
    /// <summary> Keeps every storage in its own file. The key is the file path. </summary>
    /// <remarks>
    /// A save writes a <c>.tmp</c> file and swaps it in with the previous version kept as <c>.bak</c>, so an interrupted write never loses the last good file.
    /// Loading falls back to the <c>.bak</c> file when the main file is damaged.
    /// </remarks>
    public sealed class FileStorageBackend : IStorageBackend
    {
        private readonly bool _writeOnBackgroundThread;

        /// <summary> The backend a <see cref="BinaryStorage"/> uses unless the builder is given another one. Writes on a background thread. </summary>
        public static FileStorageBackend Default { get; } = new();

        /// <param name="writeOnBackgroundThread">
        /// Whether files are written on a shared background thread. A save then only copies the bytes and returns, and <see cref="Flush"/> waits for the write.
        /// Without it every save writes the file before returning.
        /// </param>
        public FileStorageBackend(bool writeOnBackgroundThread = true)
        {
            _writeOnBackgroundThread = writeOnBackgroundThread;
        }

        public byte[] Load(string key)
        {
            return StorageFile.Of(key).Load();
        }

        public void Save(string key, ReadOnlySpan<byte> data)
        {
            var file = StorageFile.Of(key);
            if (_writeOnBackgroundThread)
            {
                file.Writer.Schedule(data);
                return;
            }
            file.Writer.Cancel();
            file.Publish(data);
        }

        public void Delete(string key)
        {
            var file = StorageFile.Of(key);
            file.Writer.Cancel();
            file.Remove();
        }

        public void Flush(string key)
        {
            StorageFile.Of(key).Writer.Complete();
        }
    }
}
