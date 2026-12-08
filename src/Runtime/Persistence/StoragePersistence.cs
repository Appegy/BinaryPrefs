using System.Collections.Generic;
using Debug = UnityEngine.Debug;

namespace Appegy.Storage
{
    internal sealed class StoragePersistence
    {
        private readonly string _key;
        private readonly IStorageBackend _backend;
        private readonly StorageSerializer _serializer;

        public StoragePersistence(string key, IStorageBackend backend, IReadOnlyList<BinarySection> sections)
        {
            _key = key;
            _backend = backend;
            _serializer = new StorageSerializer(sections);
        }

        public void Load(Dictionary<string, Record> data, KeyLoadFailedBehaviour keyLoadFailedBehaviour, CorruptedFileBehaviour corruptedFileBehaviour)
        {
            _serializer.Clear(data);
            var bytes = _backend.Load(_key);
            if (bytes == null || _serializer.TryDeserialize(_key, bytes, data, keyLoadFailedBehaviour, out var failure))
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
            var snapshot = _serializer.Serialize(data);
            if (snapshot.IsEmpty)
            {
                _backend.Delete(_key);
                return;
            }
            try
            {
                _backend.Save(_key, snapshot.Span);
            }
            finally
            {
                snapshot.Release();
            }
        }

        public void Close()
        {
            _backend.Close(_key);
        }
    }
}
