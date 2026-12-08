using FluentAssertions;
using NUnit.Framework;

namespace Appegy.Storage
{
    public class ChangeScopeAndSaveTests : BaseStorageTests
    {
        [Test]
        public void WhenNestedScopes_ThenAutoSaveDeferredUntilOutermostCloses()
        {
            using var storage = BinaryStorage.Construct(StoragePath)
                .WithBackend(Backend)
                .AddPrimitiveTypes()
                .EnableAutoSaveOnChange()
                .Build();
            var outer = storage.MultipleChangeScope();
            var inner = storage.MultipleChangeScope();

            storage.Set("a", 1);
            inner.Dispose();
            Backend.Load(StoragePath).Should().BeNull();

            outer.Dispose();
            Backend.Load(StoragePath).Should().NotBeNull();
        }

        [Test]
        public void WhenAllRemovedAndSaved_ThenKeyIsDeleted()
        {
            using var storage = BinaryStorage.Construct(StoragePath)
                .WithBackend(Backend)
                .AddPrimitiveTypes()
                .Build();
            storage.Set("a", 1);
            storage.Save();
            Backend.Load(StoragePath).Should().NotBeNull();

            storage.RemoveAll();
            storage.Save();

            Backend.Load(StoragePath).Should().BeNull();
        }
    }
}
