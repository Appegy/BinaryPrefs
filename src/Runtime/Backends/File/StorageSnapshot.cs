using System;
using System.Buffers;

namespace Appegy.Storage
{
    internal readonly struct StorageSnapshot
    {
        private readonly byte[] _buffer;
        private readonly int _length;

        public StorageSnapshot(byte[] buffer, int length)
        {
            _buffer = buffer;
            _length = length;
        }

        public static StorageSnapshot Empty => default;

        public bool IsEmpty => _buffer == null;

        public ReadOnlySpan<byte> Span => new(_buffer, 0, _length);

        public static StorageSnapshot CopyOf(ReadOnlySpan<byte> data)
        {
            var buffer = ArrayPool<byte>.Shared.Rent(data.Length);
            data.CopyTo(buffer);
            return new StorageSnapshot(buffer, data.Length);
        }

        public void Release()
        {
            if (_buffer != null)
            {
                ArrayPool<byte>.Shared.Return(_buffer);
            }
        }
    }
}
