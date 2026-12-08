using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Appegy.Storage.Serializers;
using FluentAssertions;
using NUnit.Framework;

namespace Appegy.Storage
{
    public class StructuralCheckTests
    {
        [Test]
        public void WhenBytesAreHealthy_ThenTheyAreValid()
        {
            var bytes = Build(writer =>
            {
                WriteHeader(writer, 2);
                WriteRecord(writer, "a", 1);
                WriteRecord(writer, "b", 2);
            });

            StorageFormat.IsStructurallyValid(bytes).Should().BeTrue();
        }

        [Test]
        public void WhenOnlyAValueIsBroken_ThenBytesAreValid()
        {
            var bytes = Build(writer =>
            {
                WriteHeader(writer, 1);
                writer.Write("a");
                writer.Write(0);
                writer.Write(2L);
                writer.Write((short)1);
            });

            StorageFormat.IsStructurallyValid(bytes).Should().BeTrue();
        }

        [Test]
        public void WhenTypeIndexIsOutOfRange_ThenBytesAreValid()
        {
            var bytes = Build(writer =>
            {
                WriteHeader(writer, 1);
                writer.Write("a");
                writer.Write(7);
                writer.Write(4L);
                writer.Write(1);
            });

            StorageFormat.IsStructurallyValid(bytes).Should().BeTrue();
        }

        [Test]
        public void WhenBytesAreEmpty_ThenTheyAreInvalid()
        {
            StorageFormat.IsStructurallyValid(Array.Empty<byte>()).Should().BeFalse();
        }

        [Test]
        public void WhenHeaderIsTruncated_ThenBytesAreInvalid()
        {
            var bytes = Build(writer => WriteHeader(writer, 1));

            StorageFormat.IsStructurallyValid(bytes[..^2]).Should().BeFalse();
        }

        [Test]
        public void WhenSerializerCountIsNegative_ThenBytesAreInvalid()
        {
            var bytes = Build(writer =>
            {
                writer.Write(PackageInfo.Version);
                writer.Write(0L);
                writer.Write(-1);
            });

            StorageFormat.IsStructurallyValid(bytes).Should().BeFalse();
        }

        [Test]
        public void WhenRecordCountIsNegative_ThenBytesAreInvalid()
        {
            var bytes = Build(writer => WriteHeader(writer, -1));

            StorageFormat.IsStructurallyValid(bytes).Should().BeFalse();
        }

        [Test]
        public void WhenLastRecordIsTruncated_ThenBytesAreInvalid()
        {
            var bytes = Build(writer =>
            {
                WriteHeader(writer, 2);
                WriteRecord(writer, "a", 1);
                WriteRecord(writer, "b", 2);
            });

            StorageFormat.IsStructurallyValid(bytes[..^1]).Should().BeFalse();
        }

        [Test]
        public void WhenRecordRunsPastTheEnd_ThenBytesAreInvalid()
        {
            var bytes = Build(writer =>
            {
                WriteHeader(writer, 1);
                writer.Write("a");
                writer.Write(0);
                writer.Write(long.MaxValue / 2);
                writer.Write(1);
            });

            StorageFormat.IsStructurallyValid(bytes).Should().BeFalse();
        }

        [Test]
        public void WhenRecordSizeIsNegative_ThenBytesAreInvalid()
        {
            var bytes = Build(writer =>
            {
                WriteHeader(writer, 1);
                writer.Write("a");
                writer.Write(0);
                writer.Write(-8L);
                writer.Write(1);
            });

            StorageFormat.IsStructurallyValid(bytes).Should().BeFalse();
        }

        [Test]
        public void WhenKeyIsDuplicated_ThenBytesAreInvalid()
        {
            var bytes = Build(writer =>
            {
                WriteHeader(writer, 2);
                WriteRecord(writer, "a", 1);
                WriteRecord(writer, "a", 2);
            });

            StorageFormat.IsStructurallyValid(bytes).Should().BeFalse();
        }

        [Test]
        public void WhenKeyIsDuplicatedAfterAFailedRecord_ThenCheckAndReadBothReportCorruption()
        {
            var bytes = Build(writer =>
            {
                WriteHeader(writer, 2);
                writer.Write("a");
                writer.Write(7);
                writer.Write(4L);
                writer.Write(1);
                WriteRecord(writer, "a", 2);
            });
            var sections = new List<BinarySection> { new TypedBinarySection<int>(Int32Serializer.Shared) };

            StorageFormat.IsStructurallyValid(bytes).Should().BeFalse();
            new StorageFormat(sections).TryRead("key", bytes, new Dictionary<string, Record>(), KeyLoadFailedBehaviour.Ignore, out var failure).Should().BeFalse();
            failure.Should().BeOfType<StorageCorruptedException>();
        }

        [Test]
        public void WhenBytesAreGarbage_ThenTheyAreInvalid()
        {
            StorageFormat.IsStructurallyValid(new byte[] { 1, 2, 3 }).Should().BeFalse();
        }

        private static byte[] Build(Action<BinaryWriter> write)
        {
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                write(writer);
            }
            return stream.ToArray();
        }

        private static void WriteHeader(BinaryWriter writer, int recordCount)
        {
            writer.Write(PackageInfo.Version);
            writer.Write(0L);
            writer.Write(1);
            writer.Write(Int32Serializer.Shared.TypeName);
            writer.Write(recordCount);
        }

        private static void WriteRecord(BinaryWriter writer, string key, int value)
        {
            writer.Write(key);
            writer.Write(0);
            writer.Write(4L);
            writer.Write(value);
        }
    }
}
