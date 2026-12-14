# Changelog

All notable changes to this package are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/)
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0/).

## [Unreleased]

## [1.3.1] - 2026-12-14
A storage takes its backend explicitly and deletes itself through it. Save files keep their format.

### Added
- Static `BinaryStorage.Construct(key, backend)` and `BinaryStorage.Get(key, backend)`.
- Instance `BinaryStorage.Delete()`: deletes the storage through its backend and releases it.

### Changed
- Static `BinaryStorage.Construct(key)` and `BinaryStorage.Get(key)` are obsolete with an error: pass the backend. `FileStorageBackend.Default` keeps the files they kept.
- Static `BinaryStorage.Delete(key)` is obsolete with an error: call instance `BinaryStorage.Delete()`, or `IStorageBackend.Delete(key)` and then `IStorageBackend.Flush(key)`.

### Fixed
- Loading a storage whose file and `.bak` could not be read deleted both.

## [1.3.0] - 2026-12-09
Storages keep their bytes in a pluggable `IStorageBackend`. Save files keep their format.

### Added
- `IStorageBackend` and `WithBackend` on the builder.
- `FileStorageBackend` (the default, same files as before) and `MemoryStorageBackend`.

### Changed
- Renamed `StorageFileCorruptedException` to `StorageCorruptedException` and `CorruptedFileBehaviour` to `CorruptedDataBehaviour`, with its builder setter.
- `Construct`, `Get` and `Delete` take `key` instead of `filePath`.

### Removed
- `SaveOnBackgroundThread`. Use `new FileStorageBackend(writeOnBackgroundThread: false)`.
- `SaveJsonCopyForDebug`.
- The empty `BinaryPrefsExplorer` window.
- The Editor check for a storage opened twice.

### Fixed
- Two storages built from one builder could lose each other's keys.
- A damaged string length in a save could allocate up to 2 GB.

## [1.2.1] - 2026-10-06

### Added
- `BinaryStorage.Delete(string)` is public: it deletes the storage file, its `.bak` and `.tmp` files and the debug JSON copy. In the Editor it throws while a storage is open on the path.

## [1.2.0] - 2026-10-06
Storage files are now written on a background thread: a change reaches the disk a moment after `Set` returns, and a process killed in that moment loses only the last change. Pass `SaveOnBackgroundThread(false)` to the builder to write the file before every change returns, as before.

### Added
- `SaveOnBackgroundThread(bool)` on the builder.
- `SetCorruptedFileBehaviour(CorruptedFileBehaviour)` on the builder: `ThrowException`, `ResetToEmpty` or `ResetToEmptyWithError` (default).

### Changed
- Storage files are written on a shared background thread by default. `Save()` and `Dispose()` still block until the data is on disk.
- The file is flushed to the disk (fsync) before it replaces the old one.
- The file is published with `File.Replace`, and the previous save stays next to it in a `.bak` file.
- A record that runs past the end of the file now makes the file corrupted. Before, the record was skipped.
- Every read error in the file now counts as a corrupted file. An error on opening the file still reaches the caller.
- By default `Build()` no longer throws when neither the file nor `.bak` can be read: the storage starts empty and logs the exception.
- Saving and loading are faster.

### Removed
- `IsDirty`. Use `Save()` when you need the data on disk.
- The `BinaryStorage` finalizer. A storage that is never disposed keeps its editor path lock until the domain reloads.

### Fixed
- A file that cannot be read no longer fails every load: the storage loads `.bak` instead.
- A save stopped inside `File.Replace` on Windows no longer loses the data: the next load reads the new file, or `.bak` if the new file cannot be read.
- A failed write no longer loses the change: the next change, `Save()` or `Dispose()` writes the data again.

## [1.0.5]
- Baseline of the changelog. See the GitHub Releases page for earlier history.
