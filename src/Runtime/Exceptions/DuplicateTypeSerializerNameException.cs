using System;

namespace Appegy.Storage
{
    /// <summary>
    /// Thrown when a serializer with a TypeName that is already in use is being registered.
    /// </summary>
    public class DuplicateTypeSerializerNameException : Exception
    {
        public DuplicateTypeSerializerNameException(TypeSerializer newSerializer, TypeSerializer existingSerializer, string key)
            : base($"TypeName collision detected in storage '{key}'. " +
                   $"Attempted: {newSerializer.GetType().Name} (TypeName: '{newSerializer.TypeName}'); " +
                   $"Conflicting: {existingSerializer.GetType().Name} (TypeName: '{existingSerializer.TypeName}').")
        {
        }
    }
}
