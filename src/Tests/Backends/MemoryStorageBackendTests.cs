using System;
using FluentAssertions;
using NUnit.Framework;

namespace Appegy.Storage
{
    public class MemoryStorageBackendTests
    {
        [Test]
        public void WhenStorageReopenedOnSameBackend_ThenDataSurvives()
        {
            var backend = new MemoryStorageBackend();
            using (var storage = BinaryStorage.Construct("player")
                .WithBackend(backend)
                .AddPrimitiveTypes()
                .EnableAutoSaveOnChange()
                .Build())
            {
                storage.Set("score", 7);
            }

            using var reopened = BinaryStorage.Construct("player")
                .WithBackend(backend)
                .AddPrimitiveTypes()
                .Build();

            reopened.Get<int>("score").Should().Be(7);
        }

        [Test]
        public void WhenStorageOpenedOnAnotherBackend_ThenItIsEmpty()
        {
            using (var storage = BinaryStorage.Construct("player")
                .WithBackend(new MemoryStorageBackend())
                .AddPrimitiveTypes()
                .EnableAutoSaveOnChange()
                .Build())
            {
                storage.Set("score", 7);
            }

            using var other = BinaryStorage.Construct("player")
                .WithBackend(new MemoryStorageBackend())
                .AddPrimitiveTypes()
                .Build();

            other.Keys.Should().BeEmpty();
        }

        [Test]
        public void WhenStorageEmptied_ThenKeyIsDeleted()
        {
            var backend = new MemoryStorageBackend();
            using (var storage = BinaryStorage.Construct("player")
                .WithBackend(backend)
                .AddPrimitiveTypes()
                .EnableAutoSaveOnChange()
                .Build())
            {
                storage.Set("score", 7);
                storage.RemoveAll();
            }

            backend.Load("player").Should().BeNull();
        }

        [Test]
        public void WhenStorageEmptied_ThenItSavesEmptyBytesInsteadOfDeleting()
        {
            var backend = new DeleteRejectingBackend();
            using var storage = BinaryStorage.Construct("player")
                .WithBackend(backend)
                .AddPrimitiveTypes()
                .EnableAutoSaveOnChange()
                .Build();
            storage.Set("score", 7);

            storage.Invoking(s => s.Remove("score")).Should().NotThrow();

            backend.Load("player").Should().BeNull();
        }

        [Test]
        public void WhenLoadedBytesAreChanged_ThenSavedBytesStayIntact()
        {
            var backend = new MemoryStorageBackend();
            backend.Save("player", new byte[] { 1, 2, 3 });

            backend.Load("player")[0] = 9;

            backend.Load("player").Should().Equal(1, 2, 3);
        }

        [Test]
        public void WhenNullBackendGiven_ThenBuilderThrows()
        {
            FluentActions.Invoking(() => BinaryStorage.Construct("player").WithBackend(null)).Should().Throw<ArgumentNullException>();
        }

        private sealed class DeleteRejectingBackend : IStorageBackend
        {
            private readonly MemoryStorageBackend _inner = new();

            public byte[] Load(string key) => _inner.Load(key);

            public void Save(string key, ReadOnlySpan<byte> data) => _inner.Save(key, data);

            public void Delete(string key) => throw new InvalidOperationException();

            public void Flush(string key) => _inner.Flush(key);
        }
    }
}
