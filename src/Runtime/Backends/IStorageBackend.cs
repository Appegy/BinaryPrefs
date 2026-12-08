using System;

namespace Appegy.Storage
{
    /// <summary> Keeps the bytes of every <see cref="BinaryStorage"/> built on it, each under the key the storage was constructed with. </summary>
    /// <remarks>
    /// The storage serializes its records and hands the bytes over; where and when they physically land is up to the backend.
    /// The storage never deletes data on its own: when the bytes of a key cannot be read, it reports them through <see cref="CorruptedDataBehaviour"/> and leaves them to the backend.
    /// </remarks>
    public interface IStorageBackend
    {
        /// <summary> Returns the bytes last saved under the key, also when they are not flushed yet, or <c>null</c> when there are none. </summary>
        byte[] Load(string key);

        /// <summary> Saves the bytes under the key, replacing what was there. </summary>
        /// <remarks> The span is only valid during the call. It is never empty: a storage without records calls <see cref="Delete"/> instead. </remarks>
        void Save(string key, ReadOnlySpan<byte> data);

        /// <summary> Removes everything saved under the key. </summary>
        void Delete(string key);

        /// <summary> Brings everything saved under the key to its final place before returning. A storage calls it after an explicit <see cref="BinaryStorage.Save"/> and when it is disposed. </summary>
        /// <exception cref="Exception"> The saved bytes could not be written. </exception>
        void Flush(string key);
    }
}
