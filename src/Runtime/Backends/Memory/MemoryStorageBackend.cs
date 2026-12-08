using System;
using System.Collections.Generic;

namespace Appegy.Storage
{
    /// <summary> Keeps every storage in memory only. Nothing survives the backend instance. </summary>
    /// <remarks> Use it for storages that need no persistence, for tests, or as the base of a backend that sends all its data somewhere at once. </remarks>
    public sealed class MemoryStorageBackend : IStorageBackend
    {
        private readonly Dictionary<string, byte[]> _data = new();

        public byte[] Load(string key)
        {
            return _data.TryGetValue(key, out var data) ? (byte[])data.Clone() : null;
        }

        public void Save(string key, ReadOnlySpan<byte> data)
        {
            if (data.IsEmpty)
            {
                _data.Remove(key);
                return;
            }
            _data[key] = data.ToArray();
        }

        public void Delete(string key)
        {
            _data.Remove(key);
        }

        public void Flush(string key)
        {
        }
    }
}
