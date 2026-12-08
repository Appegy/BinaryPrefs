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
        /// <summary> Returns the bytes saved under the key, or <c>null</c> when there are none. </summary>
        byte[] Load(string key);

        /// <summary> Saves the bytes under the key, replacing what was there. </summary>
        /// <remarks> The span is only valid during the call. It is never empty: a storage without records calls <see cref="Delete"/> instead. </remarks>
        void Save(string key, ReadOnlySpan<byte> data);

        /// <summary> Removes everything saved under the key. </summary>
        void Delete(string key);

        /// <summary> Called after an explicit <see cref="BinaryStorage.Save"/> and when the storage of the key is disposed, possibly many times. Everything saved under the key must have reached its final place when this returns. </summary>
        /// <exception cref="Exception"> The saved bytes could not be written. </exception>
        void Close(string key);
    }
}
