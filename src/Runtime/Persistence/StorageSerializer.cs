using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Appegy.Storage
{
    internal sealed class StorageSerializer
    {
        private readonly IReadOnlyList<BinarySection> _sections;
        private readonly MemoryStream _stream = new();
        private readonly BinaryWriter _writer;

        public StorageSerializer(IReadOnlyList<BinarySection> sections)
        {
            _sections = sections;
            _writer = new BinaryWriter(_stream, Encoding.UTF8);
        }

        public ReadOnlySpan<byte> Serialize(Dictionary<string, Record> data)
        {
            _stream.SetLength(0);
            StorageFormat.Write(_writer, _sections, data);
            return new ReadOnlySpan<byte>(_stream.GetBuffer(), 0, (int)_stream.Length);
        }

        public bool TryDeserialize(string key, byte[] bytes, Dictionary<string, Record> data, KeyLoadFailedBehaviour keyLoadFailedBehaviour, out StorageCorruptedException failure)
        {
            using var stream = new MemoryStream(bytes, false);
            try
            {
                StorageFormat.Read(key, stream, _sections, data, keyLoadFailedBehaviour);
                failure = null;
                return true;
            }
            catch (Exception exception) when (exception is not KeyLoadFailedException)
            {
                Clear(data);
                failure = exception as StorageCorruptedException ?? new StorageCorruptedException(key, exception.Message, exception);
                return false;
            }
        }

        public void Clear(Dictionary<string, Record> data)
        {
            data.Clear();
            for (var i = 0; i < _sections.Count; i++)
            {
                _sections[i].Count = 0;
            }
        }
    }
}
