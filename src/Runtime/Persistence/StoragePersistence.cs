using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Debug = UnityEngine.Debug;

namespace Appegy.Storage
{
    internal sealed class StoragePersistence
    {
        private readonly string _key;
        private readonly IStorageBackend _backend;
        private readonly IReadOnlyList<BinarySection> _sections;
        private readonly MemoryStream _stream = new();
        private readonly BinaryWriter _writer;

        public StoragePersistence(string key, IStorageBackend backend, IReadOnlyList<BinarySection> sections)
        {
            _key = key;
            _backend = backend;
            _sections = sections;
            _writer = new BinaryWriter(_stream, Encoding.UTF8);
        }

        public void Load(Dictionary<string, Record> data, KeyLoadFailedBehaviour keyLoadFailedBehaviour, CorruptedFileBehaviour corruptedFileBehaviour)
        {
            Clear(data);
            var bytes = _backend.Load(_key);
            if (bytes == null || TryRead(bytes, data, keyLoadFailedBehaviour, out var failure))
            {
                return;
            }

            switch (corruptedFileBehaviour)
            {
                case CorruptedFileBehaviour.ThrowException:
                    throw failure;
                case CorruptedFileBehaviour.ResetToEmpty:
                    break;
                case CorruptedFileBehaviour.ResetToEmptyWithError:
                    Debug.LogException(failure);
                    break;
                default:
                    throw new UnexpectedEnumException(typeof(CorruptedFileBehaviour), corruptedFileBehaviour);
            }
        }

        public void Save(Dictionary<string, Record> data)
        {
            if (data.Count == 0)
            {
                _backend.Delete(_key);
                return;
            }
            _stream.SetLength(0);
            StorageFormat.Write(_writer, _sections, data);
            _backend.Save(_key, new ReadOnlySpan<byte>(_stream.GetBuffer(), 0, (int)_stream.Length));
        }

        public void Close()
        {
            _backend.Close(_key);
        }

        private bool TryRead(byte[] bytes, Dictionary<string, Record> data, KeyLoadFailedBehaviour keyLoadFailedBehaviour, out StorageFileCorruptedException failure)
        {
            using var stream = new MemoryStream(bytes, false);
            try
            {
                StorageFormat.Read(_key, stream, _sections, data, keyLoadFailedBehaviour);
                failure = null;
                return true;
            }
            catch (Exception exception) when (exception is not KeyLoadFailedException)
            {
                Clear(data);
                failure = exception as StorageFileCorruptedException ?? new StorageFileCorruptedException(_key, exception.Message, exception);
                return false;
            }
        }

        private void Clear(Dictionary<string, Record> data)
        {
            data.Clear();
            for (var i = 0; i < _sections.Count; i++)
            {
                _sections[i].Count = 0;
            }
        }
    }
}
