<!-- omit from toc -->
# 💾 Fast binary prefs for Unity3d

[![openupm](https://img.shields.io/npm/v/com.appegy.binary-prefs?label=openupm&registry_uri=https://package.openupm.com)](https://openupm.com/packages/com.appegy.binary-prefs/)

Almost every project needs to persist small pieces of data: player progress, settings, the last opened screen, feature flags. The default tool for this in Unity is `PlayerPrefs`, and for anything beyond a couple of values it gets painful fast.

Unity's standard `PlayerPrefs` has several limitations:

- It supports only three types: `int`, `float` and `string`. No `bool`, no `Vector3`, no `DateTime`, no enums, and no collections.
- It is not type-safe. Nothing stops you from writing a value with `SetInt` and reading it back with `GetString` - you just get a wrong value at runtime, with no error.
- It stores data in platform-specific locations (Windows registry, macOS plist, ...) as text, which is slow, bloated, and awkward to inspect or ship with the project.
- It has no way to remove keys by pattern, no change notifications, and no control over *when* data is written - saving is all-or-nothing.
- There is no way to group related keys, so everything lives in one flat global namespace.

All of these issues are addressed by BinaryPrefs: a configurable, strongly typed, binary key-value storage with support for Unity types, enums, collections, custom serializers, change events, and scoped sub-storages.

And the feature I like most: **every change is saved on its own**. As soon as you set a value - or even mutate a stored list, set or dictionary - it is written to disk a moment later on a background thread, with atomic writes. You never have to remember to call `Save()`, and the calling thread never waits for the disk. When you need it, many changes can still be batched into a single write.

<!-- omit from toc -->
## Table of content

- [Package installation](#package-installation)
- [Quick start](#quick-start)
- [Configuring storage](#configuring-storage)
- [Reading and writing](#reading-and-writing)
- [Collections](#collections)
- [Batch changes](#batch-changes)
- [Saving](#saving)
- [Storage backends](#storage-backends)
- [Change events](#change-events)
- [Nested storage](#nested-storage)
- [Behavior reference](#behavior-reference)
- [License](#license)

## Package installation

<!-- omit from toc -->
### Using OpenUPM

Using [OpenUPM-CLI](https://openupm.com/docs/getting-started.html) run the command

```
openupm add com.appegy.binary-prefs
```

Alternatively, you can install the package manually by following the instructions on the package [page](https://openupm.com/packages/com.appegy.binary-prefs/).

<!-- omit from toc -->
### Using Git link

Add the package to your `manifest.json`.

```json
"dependencies": {
  "com.appegy.binary-prefs": "https://github.com/appegy/binaryprefs.git?path=/src",
  ...
},
```

## Quick start

The simplest way to get a storage with all primitive types and auto-save enabled:

```csharp
using System.IO;
using Appegy.Storage;
using UnityEngine;

var path = Path.Combine(Application.persistentDataPath, "player.bin");

// Pre-configured: primitive types + auto-save on change, kept in a file.
using var storage = BinaryStorage.Get(path, FileStorageBackend.Default);

storage.Set("player_score", 100);
storage.Set("player_speed", 5.5f);
storage.Set("player_name", "John Doe");

int score = storage.Get("player_score", 0);
float speed = storage.Get("player_speed", 1.0f);
string name = storage.Get("player_name", "Unknown");
```

> `BinaryStorage` implements `IDisposable`. Dispose it (e.g. with `using`): it waits until every save has reached the file and releases the storage. Keep one open storage per path: two open instances on the same path overwrite each other's changes.

## Configuring storage

For full control use the fluent builder via `BinaryStorage.Construct`:

```csharp
using var storage = BinaryStorage.Construct(path, FileStorageBackend.Default) // where the bytes are kept
    .AddPrimitiveTypes()                                   // built-in C# and Unity types
    .SupportEnum<GameState>()                              // an enum
    .SupportListsOf<int>()                                 // list of a supported type
    .SupportSetsOf<string>()                               // set of a supported type
    .SupportDictionariesOf<string, int>()                 // dictionary of supported types
    .SetMissingKeyBehaviour(MissingKeyBehavior.ReturnDefaultValueOnly)
    .SetTypeMismatchBehaviour(TypeMismatchBehaviour.OverrideValueAndType)
    .SetCorruptedDataBehaviour(CorruptedDataBehaviour.ResetToEmptyWithError)
    .EnableAutoSaveOnChange()
    .Build(KeyLoadFailedBehaviour.IgnoreWithWarning);
```

`AddPrimitiveTypes` registers all C# primitives plus common Unity types: `bool`, `char`, all integer types, `float`, `double`, `decimal`, `string`, `DateTime`, `TimeSpan`, `Quaternion`, `Vector2/3/4`, `Vector2Int` and `Vector3Int`.

Notes:
- `SupportListsOf<T>` / `SupportSetsOf<T>` / `SupportDictionariesOf<TKey, TValue>` require the element types to be registered first (e.g. via `AddPrimitiveTypes` or `AddTypeSerializer`); otherwise a `CantSupportCollectionOfException` is thrown.
- `AddTypeSerializer` throws if a serializer for that type, or with the same type name, is already registered.

To persist your own type, register a serializer for it:

```csharp
.AddTypeSerializer(myCustomSerializer)   // a TypeSerializer<MyType>
```

## Reading and writing

```csharp
storage.Set("level", 7);                      // returns bool: true if the value was written
bool exists = storage.Has("level");           // key present?
System.Type type = storage.TypeOf("level");   // stored type, or null if absent
int level = storage.Get("level", 1);          // typed read with default

storage.Remove("level");                       // remove one key
storage.Remove(key => key.StartsWith("tmp_")); // remove by predicate, returns count
storage.RemoveAll();                           // clear everything
```

Untyped access is available via `GetRaw` / `SetRaw` when the type is only known at runtime:

```csharp
object raw = storage.GetRaw("level");
storage.SetRaw("level", 10);
```

## Collections

Collections returned by the storage are live: mutating them updates the storage (and triggers auto-save if enabled).

```csharp
IList<int> scores = storage.GetListOf<int>("scores");
scores.Add(100);
scores.Add(250);

ISet<string> tags = storage.GetSetOf<string>("tags");
tags.Add("vip");

IDictionary<string, int> inventory = storage.GetDictionaryOf<string, int>("inventory");
inventory["coins"] = 50;
```

Read-only views are also available: `GetReadOnlyListOf<T>`, `GetReadOnlySetOf<T>`, `GetReadOnlyDictionaryOf<TKey, TValue>`.

## Batch changes

When changing many keys at once, wrap them in a scope so the storage saves only once at the end instead of on every change:

```csharp
using (storage.MultipleChangeScope())
{
    storage.Set("a", 1);
    storage.Set("b", 2);
    storage.Set("c", 3);
} // saved here once (when auto-save is enabled)
```

## Saving

By default (and with `BinaryStorage.Get`) auto-save is enabled, so **every change goes to disk on its own** - the moment you `Set` a value or mutate a stored collection. Forget-to-save bugs simply don't happen.

The change is serialized on your thread and handed to a shared background writer, so `Set` returns without waiting for the disk. A newer change replaces an older one that hasn't been written yet, because the file is always written whole and only the last state matters.

Writes are atomic: the data goes to a `.tmp` file first, is flushed to the disk, and only then replaces the storage file. The previous save stays next to it as a `.bak` file. A process killed in the window between the change and the write loses only the last change.

On load, if the storage file cannot be read, the storage takes the `.bak` file instead, and if a save was stopped while the files were being swapped, it takes the `.tmp` file. When nothing can be read, [CorruptedDataBehaviour](#corrupteddatabehaviour) decides what happens.

Need to apply many changes as a single write? Wrap them in a [change scope](#batch-changes) - auto-save then fires once, when the scope ends.

If you prefer full manual control, skip `EnableAutoSaveOnChange` and save yourself. `Save()` blocks until the data has actually reached the disk:

```csharp
storage.Save();
```

Disposing a storage waits until everything saved has reached the file. To write the file before every save returns, give the storage a file backend without the background writer:

```csharp
using var storage = BinaryStorage.Construct(path, new FileStorageBackend(writeOnBackgroundThread: false))
    .AddPrimitiveTypes()
    .Build();
```

## Storage backends

A storage serializes its data into bytes and hands them to a backend, an `IStorageBackend`, which keeps them under the key the storage was constructed with. The backend decides where the bytes go and when.

- `FileStorageBackend` - one file per storage, the key is the file path. Atomic writes, the `.bak` fallback and the background writer described above all live here. `FileStorageBackend.Default` writes on a background thread.
- `MemoryStorageBackend` - keeps the bytes in memory only. Use it for data that needs no persistence and in tests.

Any other place - a platform save API, a cloud key-value store - takes a class with four methods:

```csharp
public sealed class CloudBackend : IStorageBackend
{
    public byte[] Load(string key) => Cloud.Get(key);                                   // null when nothing is saved
    public void Save(string key, ReadOnlySpan<byte> data) => Cloud.Set(key, data.ToArray());
    public void Delete(string key) => Cloud.Remove(key);                                // also when the storage has no records left
    public void Flush(string key) => Cloud.Flush();                                     // after Save() and on Dispose()
}

using var storage = BinaryStorage.Construct("player", new CloudBackend())
    .AddPrimitiveTypes()
    .Build();
```

The storage never deletes data on its own: when the bytes of a key cannot be read, it applies [CorruptedDataBehaviour](#corrupteddatabehaviour) and leaves them to the backend. After a reset to empty, the next save overwrites those bytes, so a backend that must not lose data keeps the previous version itself, as `FileStorageBackend` does with its `.bak` file. `Save` and `Delete` may complete later; `Flush` makes both final.

To delete a storage, call `Delete()` on it: the backend removes everything it keeps for the storage before the call returns, and the storage is released. A storage that is not open is deleted through its backend: `Delete(key)`, then `Flush(key)`. Do not delete the key of an open storage through the backend: its next save writes the data back.

## Change events

```csharp
storage.OnKeyAdded   += key => Debug.Log($"Added: {key}");
storage.OnKeyChanged += key => Debug.Log($"Changed: {key}");
storage.OnKeyRemoved += key => Debug.Log($"Removed: {key}");
```

## Nested storage

`CreateChild` returns an `IBinaryStorage` view scoped under a prefix, useful for grouping keys (e.g. per player or per feature) while sharing one storage:

```csharp
IBinaryStorage player1 = storage.CreateChild("player1");
player1.Set("score", 100); // stored under the "player1" prefix in the same storage
```

## Behavior reference

<!-- omit from toc -->
### MissingKeyBehavior
Controls what `Get<T>` does when the key is absent.
- `InitializeWithDefaultValue` - store the provided default and return it.
- `ReturnDefaultValueOnly` - return the default without storing it.

<!-- omit from toc -->
### TypeMismatchBehaviour
Controls what happens when a key already exists with a different type.
- `ThrowException` - throw on mismatch.
- `OverrideValueAndType` - replace the stored value and its type.
- `Ignore` - keep the existing value, ignore the new one.

<!-- omit from toc -->
### KeyLoadFailedBehaviour
Passed to `Build`; controls what happens when a key fails to deserialize on load.
- `ThrowException` - abort loading with an exception.
- `Ignore` - skip the bad key silently.
- `IgnoreWithWarning` - skip the bad key and log a warning (default).

<!-- omit from toc -->
### CorruptedDataBehaviour
Controls what `Build` does when the bytes from the backend cannot be read. With `FileStorageBackend` that means neither the storage file nor its backup can be read. The backend keeps the unreadable files: `ThrowException` throws on every start and leaves them as they are, so the caller can handle them, then rebuild with `ResetToEmpty` or delete the key through the backend. After a reset to empty, the first save moves the unreadable file to `.bak`. An error the backend throws while loading (no access, the file is locked) is not corrupted data: it always reaches the caller.
- `ThrowException` - throw a `StorageCorruptedException`.
- `ResetToEmpty` - start with an empty storage.
- `ResetToEmptyWithError` - start with an empty storage and log the exception (default).

Per-call overrides are available too: `Get<T>(key, default, overrideMissingKeyBehavior)` and `Set<T>(key, value, overrideTypeMismatchBehaviour)`.

## License

MIT. See [LICENSE](LICENSE).
