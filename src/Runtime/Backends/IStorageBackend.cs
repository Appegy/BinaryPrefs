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
        /// <summary> Returns the bytes last saved under the key, also when they are not flushed yet, or <c>null</c> when there are none. </summary>
        byte[] Load(string key);

        /// <summary> Saves the bytes under the key, replacing what was there. </summary>
        /// <remarks>
        /// The span is only valid during the call. An empty span comes from a storage without records: remove what is kept under the key, so that <see cref="Load"/> returns <c>null</c>.
        /// The removal may be deferred like any save, in order with the other saves of the key.
        /// </remarks>
        void Save(string key, ReadOnlySpan<byte> data);

        /// <summary> Removes everything saved under the key, also saves not flushed yet, before returning. A storage never calls it: it is for code that deletes a storage. </summary>
        void Delete(string key);

        /// <summary> Brings everything saved under the key to its final place before returning. A storage calls it after an explicit <see cref="BinaryStorage.Save"/> and when it is disposed. </summary>
        /// <exception cref="Exception"> The saved bytes could not be written. </exception>
        void Flush(string key);
    }
}
