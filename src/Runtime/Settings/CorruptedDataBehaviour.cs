namespace Appegy.Storage
{
    /// <summary>
    /// Specifies the behavior when the bytes a backend returns for a storage cannot be read on load.
    /// </summary>
    public enum CorruptedDataBehaviour
    {
        /// <summary>
        /// Throws a <see cref="StorageCorruptedException"/> from <c>Build</c>.
        /// </summary>
        ThrowException,

        /// <summary>
        /// Starts with an empty storage.
        /// </summary>
        ResetToEmpty,

        /// <summary>
        /// Starts with an empty storage and logs the exception.
        /// </summary>
        ResetToEmptyWithError,
    }
}
