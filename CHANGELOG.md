# Changelog

All notable changes to this package are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/)
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0/).

## [Unreleased]
Where a storage keeps its bytes is now pluggable: the builder takes an `IStorageBackend`, and files are one backend among others. Save files on disk keep their format and load as before.

### Added
- `IStorageBackend` with `Load`, `Save`, `Delete` and `Flush` by key, and `WithBackend(IStorageBackend)` on the builder. A storage without records calls `Delete`. `Save` and `Delete` may complete later; `Flush` makes both final.
- `FileStorageBackend`, the default: one file per storage with `.tmp` and `.bak` files and an optional background writer, as before.
- `MemoryStorageBackend`, which keeps storages in memory only.

### Changed
- `BinaryStorage.Delete` drops writes still queued for the file, so they can no longer bring the file back after the delete.
- A key that appears twice in a storage file makes the file corrupted even when one of its records fails to load. Before, the other copy was loaded.
- Renamed `StorageFileCorruptedException` to `StorageCorruptedException`, `CorruptedFileBehaviour` to `CorruptedDataBehaviour` and `SetCorruptedFileBehaviour` to `SetCorruptedDataBehaviour`. Exception messages name the storage key instead of the file.
- `Construct`, `Get` and `Delete` take a `key` parameter instead of `filePath`; for the file backend it is the file path, as before.
- When a background write fails, `Dispose()` writes those bytes again, also without auto-save.

### Removed
- `SaveOnBackgroundThread(bool)` on the builder. Pass `new FileStorageBackend(writeOnBackgroundThread: false)` to `WithBackend` instead.
- `SaveJsonCopyForDebug` on the builder and on `BinaryStorage`, with the JSON debug copy next to the storage file. `BinaryStorage.Delete` no longer deletes a `.json` file left by an earlier version.
- The empty `BinaryPrefsExplorer` editor window and the `Appegy.BinaryStorage.Editor` assembly.
- The Editor check that threw when a storage was opened or deleted while another storage was open on the same path.

### Fixed
- Two storages built from one builder no longer share type bookkeeping. Before, disposing or emptying one of them made the other save its keys without their type names, and those keys were lost on the next load.
- With the background writer, a storage opened on a path whose last save is not written yet loads those bytes instead of the older file.
- `Dispose()` that fails to write the data still disposes the storage and its collections before the exception reaches the caller. Before, the storage stayed open.
- A damaged string length in the saved bytes fails that key like a truncated value. Before, it could allocate up to 2 GB first.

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
