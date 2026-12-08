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
            try
            {
                _file.Load((string filePath, out StorageFileCorruptedException failure) => _serializer.TryDeserialize(filePath, data, keyLoadFailedBehaviour, out failure));
            }
            catch (StorageFileCorruptedException exception)
            {
                switch (corruptedFileBehaviour)
                {
                    case CorruptedFileBehaviour.ThrowException:
                        throw;
                    case CorruptedFileBehaviour.ResetToEmpty:
                        break;
                    case CorruptedFileBehaviour.ResetToEmptyWithError:
                        Debug.LogException(exception);
                        break;
                    default:
                        throw new UnexpectedEnumException(typeof(CorruptedFileBehaviour), corruptedFileBehaviour);
                }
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
