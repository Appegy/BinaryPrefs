using System.Collections.Generic;
using Debug = UnityEngine.Debug;

namespace Appegy.Storage
{
    internal sealed class StoragePersistence
    {
        private readonly StorageFile _file;
        private readonly StorageSerializer _serializer;
        private readonly IStorageWriter _writer;

        public StoragePersistence(string filePath, IReadOnlyList<BinarySection> sections, bool saveOnBackgroundThread)
        {
            _file = StorageFile.Of(filePath);
            _serializer = new StorageSerializer(sections);
            _writer = saveOnBackgroundThread ? new BackgroundStorageWriter(_file) : new ImmediateStorageWriter(_file);
        }

        public void Load(Dictionary<string, Record> data, KeyLoadFailedBehaviour keyLoadFailedBehaviour, CorruptedFileBehaviour corruptedFileBehaviour)
        {
            _serializer.Clear(data);
            var bytes = _file.Load();
            if (bytes == null || _serializer.TryDeserialize(_file.Main, bytes, data, keyLoadFailedBehaviour, out var failure))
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

        public void Save(Dictionary<string, Record> data, bool waitForDisk)
        {
            _writer.Write(_serializer.Serialize(data), waitForDisk);
        }

        public bool Flush()
        {
            return _writer.Flush();
        }
    }
}
