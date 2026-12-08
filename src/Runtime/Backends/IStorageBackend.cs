using System;

namespace Appegy.Storage
{
    /// <summary> Keeps the bytes of every <see cref="BinaryStorage"/> built on it, each under the key the storage was constructed with. </summary>
    /// <remarks>
    /// The storage serializes its records and hands the bytes over; where and when they physically land is up to the backend.
    /// The storage never deletes data on its own: when the bytes of a key cannot be read, it reports them through <see cref="CorruptedDataBehaviour"/> and leaves them to the backend.
    /// When it resets to empty instead of throwing, its next save overwrites those bytes, so a backend that must not lose data keeps the previous version itself, as <see cref="FileStorageBackend"/> does with its <c>.bak</c> file.
    /// </remarks>
    public interface IStorageBackend
    {
        /// <summary> Returns the bytes last saved under the key, or <c>null</c> when there are none or they were deleted, also before <see cref="Flush"/>. </summary>
        byte[] Load(string key);

        /// <summary> Saves the bytes under the key, replacing what was there. It may complete later; <see cref="Flush"/> makes it final. </summary>
        /// <remarks> The span is only valid during the call. It is never empty: a storage without records calls <see cref="Delete"/> instead. </remarks>
        void Save(string key, ReadOnlySpan<byte> data);

        /// <summary> Removes everything saved under the key. It may complete later, in order with the saves of the key; <see cref="Flush"/> makes it final. </summary>
        void Delete(string key);

        /// <summary> Makes every <see cref="Save"/> and <see cref="Delete"/> of the key final before returning. A storage calls it after an explicit <see cref="BinaryStorage.Save"/> and when it is disposed. </summary>
        /// <exception cref="Exception"> The saved bytes could not be written or removed. </exception>
        void Flush(string key);
    }
}
