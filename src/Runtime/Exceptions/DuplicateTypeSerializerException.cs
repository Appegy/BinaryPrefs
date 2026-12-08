using System;

namespace Appegy.Storage
{
    /// <summary>
    /// Thrown when a second serializer for the same value type is being registered.
    /// </summary>
    public class DuplicateTypeSerializerException : Exception
    {
        public DuplicateTypeSerializerException(TypeSerializer newSerializer, TypeSerializer existingSerializer, string key)
            : base($"Duplicate serializer detected in storage '{key}'. " +
                   $"Attempted: {newSerializer.GetType().Name} (TypeName: '{newSerializer.TypeName}'); " +
                   $"Already registered: {existingSerializer.GetType().Name} (TypeName: '{existingSerializer.TypeName}').")
        {
        }
    }
}
