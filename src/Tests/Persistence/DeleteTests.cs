using System;
using System.IO;
using FluentAssertions;
using NUnit.Framework;

namespace Appegy.Storage
{
    public class DeleteTests : BaseStorageTests
    {
        [Test]
        public void WhenStorageDeleted_ThenEveryFileIsGone()
        {
            var storage = Open();
            storage.Set("a", 1);
            storage.Save();
            storage.Set("a", 2);
            storage.Save();
            File.WriteAllBytes(TempPath, new byte[] { 1, 2, 3 });

            storage.Delete();

            File.Exists(StoragePath).Should().BeFalse();
            File.Exists(BackupPath).Should().BeFalse();
            File.Exists(TempPath).Should().BeFalse();
        }

        [Test]
        public void WhenBackgroundWriteIsPending_ThenNoFileRemainsWhenDeleteReturns()
        {
            var storage = Open(autoSave: true);
            storage.Set("a", 1);
            storage.Save();
            storage.Set("a", 2);

            storage.Delete();

            File.Exists(StoragePath).Should().BeFalse();
            File.Exists(BackupPath).Should().BeFalse();
            File.Exists(TempPath).Should().BeFalse();
        }

        [Test]
        public void WhenStorageDeleted_ThenItsBackendKeepsNothing()
        {
            var storage = BinaryStorage.Construct(StoragePath, Backend).AddPrimitiveTypes().Build();
            storage.Set("a", 1);
            storage.Save();

            storage.Delete();

            Backend.Load(StoragePath).Should().BeNull();
        }

        [Test]
        public void WhenStorageDeletedInsideChangeScope_ThenNothingIsSavedAfterwards()
        {
            var storage = BinaryStorage.Construct(StoragePath, Backend).AddPrimitiveTypes().EnableAutoSaveOnChange().Build();
            storage.Set("a", 1);
            var scope = storage.MultipleChangeScope();
            storage.Set("a", 2);

            storage.Delete();
            scope.Dispose();

            Backend.Load(StoragePath).Should().BeNull();
        }

        [Test]
        public void WhenStorageDeleted_ThenItIsReleased()
        {
            var storage = BinaryStorage.Construct(StoragePath, Backend).AddPrimitiveTypes().SupportListsOf<int>().Build();
            var list = (ReactiveList<int>)storage.GetListOf<int>("nums");

            storage.Delete();

            storage.IsDisposed.Should().BeTrue();
            list.IsDisposed.Should().BeTrue();
            storage.Invoking(s => s.Set("a", 1)).Should().Throw<ObjectDisposedException>();
            storage.Invoking(s => s.Delete()).Should().Throw<ObjectDisposedException>();
        }

        [Test]
        public void WhenBackendFailsToDelete_ThenExceptionReachesCallerAndStorageIsReleased()
        {
            var storage = BinaryStorage.Construct(StoragePath, new DeleteFailingBackend()).AddPrimitiveTypes().Build();

            storage.Invoking(s => s.Delete()).Should().Throw<IOException>();

            storage.IsDisposed.Should().BeTrue();
        }

        [Test]
        public void WhenOnlyTempAndBackupExist_ThenBackendDeletesBoth()
        {
            File.WriteAllBytes(TempPath, new byte[] { 1, 2, 3 });
            File.WriteAllBytes(BackupPath, new byte[] { 4, 5, 6 });

            DeleteStorageFiles();

            File.Exists(TempPath).Should().BeFalse();
            File.Exists(BackupPath).Should().BeFalse();
        }

        [Test]
        public void WhenNoFilesExist_ThenBackendDeleteDoesNothing()
        {
            FluentActions.Invoking(DeleteStorageFiles).Should().NotThrow();

            File.Exists(StoragePath).Should().BeFalse();
        }

        private sealed class DeleteFailingBackend : IStorageBackend
        {
            public byte[] Load(string key) => null;

            public void Save(string key, ReadOnlySpan<byte> data)
            {
            }

            public void Delete(string key) => throw new IOException();

            public void Flush(string key)
            {
            }
        }
    }
}
