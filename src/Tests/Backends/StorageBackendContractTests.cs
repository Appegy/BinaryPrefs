using System.IO;
using FluentAssertions;
using NUnit.Framework;
using UnityEngine;

namespace Appegy.Storage
{
    public abstract class StorageBackendContractTests
    {
        private IStorageBackend _backend;

        protected abstract string Key { get; }

        protected abstract IStorageBackend CreateBackend();

        [SetUp]
        public void CreateFreshBackend()
        {
            _backend = CreateBackend();
            DeleteKey();
        }

        [TearDown]
        public void DeleteKey()
        {
            _backend.Delete(Key);
            _backend.Flush(Key);
        }

        [Test]
        public void WhenKeyWasNeverSaved_ThenLoadReturnsNull()
        {
            _backend.Load(Key).Should().BeNull();
        }

        [Test]
        public void WhenSavedAndFlushed_ThenLoadReturnsTheSameBytes()
        {
            _backend.Save(Key, new byte[] { 1, 2, 3 });
            _backend.Flush(Key);

            _backend.Load(Key).Should().Equal(1, 2, 3);
        }

        [Test]
        public void WhenSavedTwice_ThenLastBytesWin()
        {
            _backend.Save(Key, new byte[] { 1, 2, 3 });
            _backend.Save(Key, new byte[] { 4, 5 });
            _backend.Flush(Key);

            _backend.Load(Key).Should().Equal(4, 5);
        }

        [Test]
        public void WhenSavedWithoutFlush_ThenLoadReturnsTheNewBytes()
        {
            _backend.Save(Key, new byte[] { 1, 2, 3 });
            _backend.Flush(Key);

            _backend.Save(Key, new byte[] { 4, 5 });

            _backend.Load(Key).Should().Equal(4, 5);
        }

        [Test]
        public void WhenDeletedAfterSave_ThenLoadReturnsNull()
        {
            _backend.Save(Key, new byte[] { 1, 2, 3 });
            _backend.Delete(Key);
            _backend.Flush(Key);

            _backend.Load(Key).Should().BeNull();
        }

        [Test]
        public void WhenDeletedWithoutFlush_ThenLoadReturnsNull()
        {
            _backend.Save(Key, new byte[] { 1, 2, 3 });
            _backend.Flush(Key);

            _backend.Delete(Key);

            _backend.Load(Key).Should().BeNull();
        }

        [Test]
        public void WhenSavedAfterDelete_ThenLoadReturnsTheNewBytes()
        {
            _backend.Save(Key, new byte[] { 1, 2, 3 });
            _backend.Flush(Key);

            _backend.Delete(Key);
            _backend.Save(Key, new byte[] { 4, 5 });
            _backend.Flush(Key);

            _backend.Load(Key).Should().Equal(4, 5);
        }

        [Test]
        public void WhenStorageEmptied_ThenBackendKeepsNoData()
        {
            using (var storage = BinaryStorage.Construct(Key, _backend)
                .AddPrimitiveTypes()
                .EnableAutoSaveOnChange()
                .Build())
            {
                storage.Set("score", 7);
                storage.RemoveAll();
            }

            _backend.Load(Key).Should().BeNull();
        }

        [Test]
        public void WhenFlushedWithoutSave_ThenNothingHappens()
        {
            _backend.Invoking(b => b.Flush(Key)).Should().NotThrow();
            _backend.Load(Key).Should().BeNull();
        }

        [Test]
        public void WhenStorageReopened_ThenItsValuesAreRestored()
        {
            using (var storage = BinaryStorage.Construct(Key, _backend)
                .AddPrimitiveTypes()
                .EnableAutoSaveOnChange()
                .Build())
            {
                storage.Set("int", 42);
                storage.Set("string", "value");
            }

            using var reopened = BinaryStorage.Construct(Key, _backend)
                .AddPrimitiveTypes()
                .Build();

            reopened.Get<int>("int").Should().Be(42);
            reopened.Get<string>("string").Should().Be("value");
        }

        [Test]
        public void WhenBytesAreUnreadable_AndResetToEmpty_ThenStorageStartsEmpty()
        {
            _backend.Save(Key, new byte[] { 1, 2, 3 });
            _backend.Flush(Key);

            using var storage = BinaryStorage.Construct(Key, _backend)
                .AddPrimitiveTypes()
                .SetCorruptedDataBehaviour(CorruptedDataBehaviour.ResetToEmpty)
                .Build();

            storage.Keys.Should().BeEmpty();
        }

        [Test]
        public void WhenBytesAreUnreadable_ThenLoadKeepsThem()
        {
            _backend.Save(Key, new byte[] { 1, 2, 3 });
            _backend.Flush(Key);

            _backend.Load(Key);

            _backend.Load(Key).Should().Equal(1, 2, 3);
        }

        [Test]
        public void WhenBytesAreUnreadable_AndResetToEmpty_ThenBuildKeepsThem()
        {
            _backend.Save(Key, new byte[] { 1, 2, 3 });
            _backend.Flush(Key);

            BinaryStorage.Construct(Key, _backend)
                .AddPrimitiveTypes()
                .SetCorruptedDataBehaviour(CorruptedDataBehaviour.ResetToEmpty)
                .Build()
                .Dispose();

            _backend.Load(Key).Should().Equal(1, 2, 3);
        }

        [Test]
        public void WhenBytesAreUnreadable_AndThrow_ThenBuildKeepsThem()
        {
            _backend.Save(Key, new byte[] { 1, 2, 3 });
            _backend.Flush(Key);

            FluentActions.Invoking(() => BinaryStorage.Construct(Key, _backend)
                .AddPrimitiveTypes()
                .SetCorruptedDataBehaviour(CorruptedDataBehaviour.ThrowException)
                .Build()).Should().Throw<StorageCorruptedException>();

            _backend.Load(Key).Should().Equal(1, 2, 3);
        }

        [Test]
        public void WhenBytesAreUnreadable_AndThrow_ThenBuildThrows()
        {
            _backend.Save(Key, new byte[] { 1, 2, 3 });
            _backend.Flush(Key);

            FluentActions.Invoking(() => BinaryStorage.Construct(Key, _backend)
                .AddPrimitiveTypes()
                .SetCorruptedDataBehaviour(CorruptedDataBehaviour.ThrowException)
                .Build()).Should().Throw<StorageCorruptedException>();
        }
    }

    public class MemoryStorageBackendContractTests : StorageBackendContractTests
    {
        protected override string Key => "contract";

        protected override IStorageBackend CreateBackend() => new MemoryStorageBackend();
    }

    public class FileStorageBackendContractTests : StorageBackendContractTests
    {
        protected override string Key => Path.Combine(Application.temporaryCachePath, "contract.bin");

        protected override IStorageBackend CreateBackend() => new FileStorageBackend();

        [Test]
        public void WhenWorkingDirectoryChanges_ThenRelativeKeyKeepsItsFile()
        {
            var backend = new FileStorageBackend();
            var original = Directory.GetCurrentDirectory();
            var first = Directory.CreateDirectory(Path.Combine(Application.temporaryCachePath, "cwd-first")).FullName;
            var second = Directory.CreateDirectory(Path.Combine(Application.temporaryCachePath, "cwd-second")).FullName;
            try
            {
                Directory.SetCurrentDirectory(first);
                backend.Save("relative.bin", new byte[] { 1, 2, 3 });
                Directory.SetCurrentDirectory(second);
                backend.Flush("relative.bin");

                File.Exists(Path.Combine(first, "relative.bin")).Should().BeTrue();
                backend.Load("relative.bin").Should().Equal(1, 2, 3);
            }
            finally
            {
                Directory.SetCurrentDirectory(original);
                Directory.Delete(first, true);
                Directory.Delete(second, true);
            }
        }
    }

    public class SynchronousFileStorageBackendContractTests : StorageBackendContractTests
    {
        protected override string Key => Path.Combine(Application.temporaryCachePath, "contract.bin");

        protected override IStorageBackend CreateBackend() => new FileStorageBackend(false);

        [Test]
        public void WhenDeleted_ThenFileIsGoneBeforeFlush()
        {
            var backend = CreateBackend();
            backend.Save(Key, new byte[] { 1, 2, 3 });

            backend.Delete(Key);

            File.Exists(Key).Should().BeFalse();
        }
    }
}
