using System;
using System.IO;
using FluentAssertions;
using NUnit.Framework;

namespace Appegy.Storage
{
    public class DisposeSaveTests : BaseStorageTests
    {
        [Test]
        public void WhenDisposedInsideOpenScope_AndAutoSave_ThenChangesPersisted()
        {
            var storage = BinaryStorage.Construct(StoragePath)
                .WithBackend(Backend)
                .AddPrimitiveTypes()
                .EnableAutoSaveOnChange()
                .Build();
            var scope = storage.MultipleChangeScope();
            storage.Set("a", 42);
            storage.Dispose();
            scope.Dispose();

            using var reopened = BinaryStorage.Construct(StoragePath)
                .WithBackend(Backend)
                .AddPrimitiveTypes()
                .EnableAutoSaveOnChange()
                .Build();

            reopened.Get("a", 0).Should().Be(42);
        }

        [Test]
        public void WhenDisposedWithoutAutoSave_ThenChangesNotPersisted()
        {
            var storage = BinaryStorage.Construct(StoragePath)
                .WithBackend(Backend)
                .AddPrimitiveTypes()
                .Build();
            storage.Set("a", 42);
            storage.Dispose();

            using var reopened = BinaryStorage.Construct(StoragePath)
                .WithBackend(Backend)
                .AddPrimitiveTypes()
                .Build();

            reopened.Has("a").Should().BeFalse();
        }

        [Test]
        public void WhenBackendFlushThrows_ThenDisposeStillReleasesTheStorage()
        {
            var storage = BinaryStorage.Construct(StoragePath)
                .WithBackend(new FlushFailingBackend())
                .AddPrimitiveTypes()
                .SupportListsOf<int>()
                .Build();
            var list = (ReactiveList<int>)storage.GetListOf<int>("nums");

            storage.Invoking(s => s.Dispose()).Should().Throw<IOException>();

            storage.IsDisposed.Should().BeTrue();
            list.IsDisposed.Should().BeTrue();
        }

        private sealed class FlushFailingBackend : IStorageBackend
        {
            public byte[] Load(string key) => null;

            public void Save(string key, ReadOnlySpan<byte> data)
            {
            }

            public void Delete(string key)
            {
            }

            public void Flush(string key) => throw new IOException();
        }
    }
}
