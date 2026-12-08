using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Appegy.Storage
{
    internal sealed class StorageFormat
    {
        private const string UnknownTypeName = "<unknown>";
        private const int MinimumRecordSize = 13;

        private readonly IReadOnlyList<BinarySection> _sections;
        private readonly MemoryStream _stream = new();
        private readonly BinaryWriter _writer;

        public StorageFormat(IReadOnlyList<BinarySection> sections)
        {
            _sections = sections;
            _writer = new BinaryWriter(_stream, Encoding.UTF8);
        }

        #region Write

        public ReadOnlySpan<byte> Write(Dictionary<string, Record> data)
        {
            _stream.SetLength(0);
            Write(_writer, _sections, data);
            return new ReadOnlySpan<byte>(_stream.GetBuffer(), 0, (int)_stream.Length);
        }

        private static void Write(BinaryWriter writer, IReadOnlyList<BinarySection> sections, Dictionary<string, Record> data)
        {
            var stream = writer.BaseStream;

            // #01 <---> Store package version at the start of the file
            writer.Write(PackageInfo.Version);

            // #02 <---> Reserve 8 bytes for future updates
            writer.Write(0L);

            // #03 <---> Store amount of used serializers
            Span<bool> usedSections = stackalloc bool[sections.Count];
            foreach (var record in data.Values)
            {
                usedSections[record.TypeIndex] = true;
            }
            writer.Write(sections.Count);
            for (var i = 0; i < sections.Count; i++)
            {
                // #04 <---> Write only name of serializer type
                writer.Write(usedSections[i] ? sections[i].TypeName : string.Empty);
            }

            // #05 <---> Store amount of records in storage
            writer.Write(data.Count);
            foreach (var entry in data)
            {
                // #06 <---> Write key
                writer.Write(entry.Key);

                // #07 <---> Write type index
                writer.Write(entry.Value.TypeIndex);

                // #08 <---> Keep space for size (will be calculated later)
                var sizePosition = stream.Position;
                writer.Write(0L);

                // #09 <---> Write value itself
                var valuePosition = stream.Position;
                sections[entry.Value.TypeIndex].WriteTo(writer, entry.Value);
                var endPosition = stream.Position;

                // #08 <---> Write real size of entry
                stream.Position = sizePosition;
                writer.Write(endPosition - valuePosition);
                stream.Position = endPosition;
            }
        }

        #endregion

        #region Read

        public bool TryRead(string storageKey, byte[] bytes, Dictionary<string, Record> data, KeyLoadFailedBehaviour keyLoadFailedBehaviour, out StorageCorruptedException failure)
        {
            try
            {
                Read(storageKey, bytes, _sections, data, keyLoadFailedBehaviour);
                failure = null;
                return true;
            }
            catch (Exception exception) when (exception is not KeyLoadFailedException)
            {
                data.Clear();
                failure = exception as StorageCorruptedException ?? new StorageCorruptedException(storageKey, exception.Message, exception);
                return false;
            }
        }

        public static bool IsStructurallyValid(byte[] bytes)
        {
            try
            {
                Read(string.Empty, bytes, Array.Empty<BinarySection>(), null, KeyLoadFailedBehaviour.Ignore);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void Read(string storageKey, byte[] bytes, IReadOnlyList<BinarySection> sections, Dictionary<string, Record> data, KeyLoadFailedBehaviour keyLoadFailedBehaviour)
        {
            using var stream = new MemoryStream(bytes, false);
            using var reader = new BinaryReader(stream, Encoding.UTF8);

            var fileSections = ReadHeader(storageKey, sections, reader, out var recordCount);
            var length = stream.Length;
            data?.EnsureCapacity((int)Math.Min(recordCount, (length - stream.Position) / MinimumRecordSize));
            var keys = new HashSet<string>();

            for (var i = 0; i < recordCount; i++)
            {
                var header = ReadRecordHeader(storageKey, reader, length);
                if (!keys.Add(header.Key))
                {
                    throw new StorageCorruptedException(storageKey, $"Duplicate key '{header.Key}'");
                }
                if (data == null || !TryReadRecord(storageKey, fileSections, data, reader, header, keyLoadFailedBehaviour))
                {
                    stream.Position = Math.Min(header.ValuePosition + header.Size, length);
                }
            }
        }

        private static FileSection[] ReadHeader(string storageKey, IReadOnlyList<BinarySection> sections, BinaryReader reader, out int recordCount)
        {
            var stream = reader.BaseStream;
            try
            {
                // #01 <---> Read package version from the start of the file
                reader.ReadString();

                // #02 <---> Read and skip reserved 8 bytes
                reader.ReadInt64();

                // #03 <---> Read used serializers amount
                var serializersCount = reader.ReadInt32();
                if (serializersCount < 0 || serializersCount > stream.Length - stream.Position)
                {
                    throw new StorageCorruptedException(storageKey, $"Invalid serializer count {serializersCount}");
                }

                var fileSections = new FileSection[serializersCount];
                for (var i = 0; i < serializersCount; i++)
                {
                    // #04 <---> Read name of type in serializer
                    var typeName = reader.ReadString();
                    var sectionIndex = IndexOfSection(sections, typeName);
                    fileSections[i] = new FileSection(typeName, sectionIndex == -1 ? null : sections[sectionIndex], sectionIndex);
                }

                // #05 <---> Read amount of records in storage
                recordCount = reader.ReadInt32();
                if (recordCount < 0)
                {
                    throw new StorageCorruptedException(storageKey, $"Invalid record count {recordCount}");
                }
                return fileSections;
            }
            catch (EndOfStreamException e)
            {
                throw new StorageCorruptedException(storageKey, "Unexpected end of data while reading header", e);
            }
        }

        private static RecordHeader ReadRecordHeader(string storageKey, BinaryReader reader, long length)
        {
            string key;
            int typeIndex;
            long size;
            try
            {
                // #06 <---> Read key
                key = reader.ReadString();

                // #07 <---> Read type index
                typeIndex = reader.ReadInt32();

                // #08 <---> Read real size of entry
                size = reader.ReadInt64();
            }
            catch (EndOfStreamException e)
            {
                throw new StorageCorruptedException(storageKey, "Unexpected end of data while reading record header", e);
            }

            var valuePosition = reader.BaseStream.Position;
            if (size < 0 || valuePosition + size > length)
            {
                throw new StorageCorruptedException(storageKey, $"Entry '{key}' of {size}b at {valuePosition} runs past the end of {length}b of data");
            }
            return new RecordHeader(key, typeIndex, size, valuePosition);
        }

        private static bool TryReadRecord(string storageKey, FileSection[] fileSections, Dictionary<string, Record> data, BinaryReader reader, in RecordHeader header, KeyLoadFailedBehaviour keyLoadFailedBehaviour)
        {
            if (header.TypeIndex < 0 || header.TypeIndex >= fileSections.Length)
            {
                ReportFailedKey(header, UnknownTypeName, keyLoadFailedBehaviour, $"Type index {header.TypeIndex} is out of range");
                return false;
            }

            var fileSection = fileSections[header.TypeIndex];
            if (fileSection.Section == null)
            {
                ReportFailedKey(header, fileSection.TypeName, keyLoadFailedBehaviour, "Unregistered type serializer");
                return false;
            }

            // #09 <---> Read value from stream
            Record value;
            try
            {
                value = fileSection.Section.ReadFrom(reader, fileSection.SectionIndex);
            }
            catch (Exception e)
            {
                ReportFailedKey(header, fileSection.TypeName, keyLoadFailedBehaviour, "Failed to deserialize value", e);
                return false;
            }

            var readSize = reader.BaseStream.Position - header.ValuePosition;
            if (readSize != header.Size)
            {
                ReportFailedKey(header, fileSection.TypeName, keyLoadFailedBehaviour, $"Read more than expected ({readSize}b)");
                return false;
            }

            data.Add(header.Key, value);
            return true;
        }

        private static void ReportFailedKey(in RecordHeader header, string typeName, KeyLoadFailedBehaviour keyLoadFailedBehaviour, string reason, Exception exception = null)
        {
            switch (keyLoadFailedBehaviour)
            {
                case KeyLoadFailedBehaviour.ThrowException:
                    throw new KeyLoadFailedException(header.Key, typeName, header.Size, reason, exception);
                case KeyLoadFailedBehaviour.Ignore:
                    break;
                case KeyLoadFailedBehaviour.IgnoreWithWarning:
                    Debug.LogWarning($"Failed to load key {header.Key} of type {typeName} with size {header.Size}b. Reason: {reason}");
                    break;
                default:
                    throw new UnexpectedEnumException(typeof(KeyLoadFailedBehaviour), keyLoadFailedBehaviour);
            }
        }

        private static int IndexOfSection(IReadOnlyList<BinarySection> sections, string typeName)
        {
            for (var i = 0; i < sections.Count; i++)
            {
                if (sections[i].TypeName == typeName)
                {
                    return i;
                }
            }
            for (var i = 0; i < sections.Count; i++)
            {
                var fallbackNames = sections[i].FallbackNames;
                for (var j = 0; j < fallbackNames.Count; j++)
                {
                    if (fallbackNames[j] == typeName)
                    {
                        return i;
                    }
                }
            }
            return -1;
        }

        private readonly struct FileSection
        {
            public readonly string TypeName;
            public readonly BinarySection Section;
            public readonly int SectionIndex;

            public FileSection(string typeName, BinarySection section, int sectionIndex)
            {
                TypeName = typeName;
                Section = section;
                SectionIndex = sectionIndex;
            }
        }

        private readonly struct RecordHeader
        {
            public readonly string Key;
            public readonly int TypeIndex;
            public readonly long Size;
            public readonly long ValuePosition;

            public RecordHeader(string key, int typeIndex, long size, long valuePosition)
            {
                Key = key;
                TypeIndex = typeIndex;
                Size = size;
                ValuePosition = valuePosition;
            }
        }

        #endregion
    }
}
