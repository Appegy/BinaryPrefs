using System;

namespace Appegy.Storage
{
    /// <summary> Thrown when the bytes a backend returns for a storage cannot be read. </summary>
    public class StorageCorruptedException : Exception
    {
        public StorageCorruptedException(string key, string reason)
            : base($"Storage '{key}' is corrupted. Reason: {reason}")
        {
        }

        public StorageCorruptedException(string key, string reason, Exception innerException)
            : base($"Storage '{key}' is corrupted. Reason: {reason}", innerException)
        {
        }
    }
}
