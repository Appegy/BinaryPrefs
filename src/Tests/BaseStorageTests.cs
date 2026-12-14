using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Appegy.Storage
{
    public class BaseStorageTests
    {
        protected readonly string StoragePath = Path.Combine(Application.temporaryCachePath, "test.bin");

        protected string TempPath => StoragePath + StorageFile.TempFileExtension;
        protected string BackupPath => StoragePath + StorageFile.BackupFileExtension;

        protected MemoryStorageBackend Backend { get; private set; }

        [SetUp, TearDown]
        public void CleanStorageBetweenTests()
        {
            DeleteStorageFiles();
            Backend = new MemoryStorageBackend();
        }

        protected void DeleteStorageFiles()
        {
            FileStorageBackend.Default.Delete(StoragePath);
            FileStorageBackend.Default.Flush(StoragePath);
        }

        protected BinaryStorage Open(bool autoSave = false, bool saveOnBackgroundThread = true, CorruptedDataBehaviour corruptedDataBehaviour = CorruptedDataBehaviour.ResetToEmptyWithError)
        {
            var builder = BinaryStorage.Construct(StoragePath, new FileStorageBackend(saveOnBackgroundThread))
                .AddPrimitiveTypes()
                .SetCorruptedDataBehaviour(corruptedDataBehaviour);
            if (autoSave)
            {
                builder = builder.EnableAutoSaveOnChange();
            }
            return builder.Build();
        }

        /// <summary> Serializes and publishes the given records on the calling thread, the way a storage without a background writer does. </summary>
        internal static void SaveOnDisk(string filePath, IReadOnlyList<BinarySection> sections, Dictionary<string, Record> data)
        {
            var backend = new FileStorageBackend(false);
            if (data.Count == 0)
            {
                backend.Delete(filePath);
                return;
            }
            backend.Save(filePath, new StorageFormat(sections).Write(data));
        }

        internal static void ReadStorageFile(string filePath, IReadOnlyList<BinarySection> sections, Dictionary<string, Record> data, KeyLoadFailedBehaviour keyLoadFailedBehaviour)
        {
            if (!new StorageFormat(sections).TryRead(filePath, File.ReadAllBytes(filePath), data, keyLoadFailedBehaviour, out var failure))
            {
                throw failure;
            }
        }
    }
}
