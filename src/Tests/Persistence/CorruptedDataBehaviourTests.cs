using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Appegy.Storage.Serializers;
using FluentAssertions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Appegy.Storage
{
    public class CorruptedDataBehaviourTests : BaseStorageTests
    {
        private static readonly byte[] NegativeStringLength = { 0xFF, 0xFF, 0xFF, 0xFF, 0x0F };

        private static readonly string[] Damages =
        {
            "EmptyFile",
            "CutHeader",
            "CutRecord",
            "GarbageTypeNameLength",
            "GarbageKeyLength",
            "NegativeRecordSize",
            "TooLargeRecordSize",
        };

        private static readonly CorruptedDataBehaviour[] Behaviours =
        {
            CorruptedDataBehaviour.ThrowException,
            CorruptedDataBehaviour.ResetToEmpty,
            CorruptedDataBehaviour.ResetToEmptyWithError,
        };

        [TestCaseSource(nameof(Damages))]
        public void WhenStorageIsDamaged_ThenDataIsRecoveredFromBackup(string damage)
        {
            var healthy = Healthy();
            File.WriteAllBytes(BackupPath, healthy);
            File.WriteAllBytes(StoragePath, Damaged(damage, healthy));

            using var storage = Open(corruptedDataBehaviour: CorruptedDataBehaviour.ThrowException);

            storage.Get<int>("generation").Should().Be(1);
        }

        [TestCaseSource(nameof(Damages))]
        public void WhenStorageIsDamagedWithoutBackup_AndThrow_ThenThrowsCorruptedAndKeepsFile(string damage)
        {
            var damaged = Damaged(damage, Healthy());
            File.WriteAllBytes(StoragePath, damaged);

            FluentActions.Invoking(() => Open(corruptedDataBehaviour: CorruptedDataBehaviour.ThrowException).Dispose()).Should().Throw<StorageCorruptedException>();

            File.ReadAllBytes(StoragePath).Should().Equal(damaged);
        }

        [Test]
        public void WhenStorageIsNotAStorage_ThenFileIsKept([ValueSource(nameof(Behaviours))] CorruptedDataBehaviour behaviour)
        {
            File.WriteAllText(StoragePath, "plain text");
            LogAssert.ignoreFailingMessages = true;

            try
            {
                Open(corruptedDataBehaviour: behaviour).Dispose();
            }
            catch (StorageCorruptedException)
            {
            }

            File.ReadAllText(StoragePath).Should().Be("plain text");
        }

        [Test]
        public void WhenStorageAndBackupAreDamaged_AndThrow_ThenThrowsAndKeepsDamagedFiles()
        {
            PutDamagedStorageAndBackup();

            FluentActions.Invoking(() => Open(corruptedDataBehaviour: CorruptedDataBehaviour.ThrowException).Dispose()).Should().Throw<StorageCorruptedException>();

            ShouldKeepDamagedFiles();
        }

        [Test]
        public void WhenStorageAndBackupAreDamaged_AndResetToEmpty_ThenBuildsEmptyAndKeepsDamagedFiles()
        {
            PutDamagedStorageAndBackup();

            using (var storage = Open(corruptedDataBehaviour: CorruptedDataBehaviour.ResetToEmpty))
            {
                storage.Keys.Count.Should().Be(0);
            }

            LogAssert.NoUnexpectedReceived();
            ShouldKeepDamagedFiles();
        }

        [Test]
        public void WhenStorageAndBackupAreDamaged_AndResetToEmptyWithError_ThenBuildsEmptyLogsOnceAndKeepsDamagedFiles()
        {
            PutDamagedStorageAndBackup();

            LogAssert.Expect(LogType.Exception, new Regex("invalid string length"));
            using (var storage = Open(corruptedDataBehaviour: CorruptedDataBehaviour.ResetToEmptyWithError))
            {
                storage.Keys.Count.Should().Be(0);
            }

            LogAssert.NoUnexpectedReceived();
            ShouldKeepDamagedFiles();
        }

        [Test]
        public void WhenBehaviourIsNotSet_ThenDefaultsToResetToEmptyWithError()
        {
            PutDamagedStorageAndBackup();

            LogAssert.Expect(LogType.Exception, new Regex("invalid string length"));
            using (var storage = BinaryStorage.Construct(StoragePath, FileStorageBackend.Default).AddPrimitiveTypes().Build())
            {
                storage.Keys.Count.Should().Be(0);
            }

            LogAssert.NoUnexpectedReceived();
            ShouldKeepDamagedFiles();
        }

        [Test]
        public void WhenStorageCannotBeOpened_ThenErrorReachesCallerAndFileIsKept([ValueSource(nameof(Behaviours))] CorruptedDataBehaviour behaviour)
        {
            File.WriteAllBytes(StoragePath, Healthy());

            using (new FileStream(StoragePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                FluentActions.Invoking(() => Open(corruptedDataBehaviour: behaviour).Dispose()).Should().Throw<IOException>();
            }

            using var storage = Open(corruptedDataBehaviour: CorruptedDataBehaviour.ThrowException);
            storage.Get<int>("generation").Should().Be(1);
        }

        [Test]
        public void WhenKeyFailsToLoad_AndKeyLoadFailedThrows_ThenFileIsKept()
        {
            var bytes = WithUnknownType(Healthy());
            File.WriteAllBytes(StoragePath, bytes);

            FluentActions.Invoking(() => BinaryStorage.Construct(StoragePath, FileStorageBackend.Default).AddPrimitiveTypes().Build(KeyLoadFailedBehaviour.ThrowException)).Should().Throw<KeyLoadFailedException>();

            File.ReadAllBytes(StoragePath).Should().Equal(bytes);
        }

        private byte[] Healthy()
        {
            using (var storage = Open())
            {
                storage.Set("generation", 1);
                storage.Save();
            }
            var bytes = File.ReadAllBytes(StoragePath);
            DeleteStorageFiles();
            return bytes;
        }

        private void PutDamagedStorageAndBackup()
        {
            File.WriteAllBytes(StoragePath, Damaged("GarbageKeyLength", null));
            File.WriteAllBytes(BackupPath, Damaged("GarbageTypeNameLength", null));
        }

        private void ShouldKeepDamagedFiles()
        {
            File.ReadAllBytes(StoragePath).Should().Equal(Damaged("GarbageKeyLength", null));
            File.ReadAllBytes(BackupPath).Should().Equal(Damaged("GarbageTypeNameLength", null));
        }

        private static byte[] Damaged(string damage, byte[] healthy)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream, Encoding.UTF8);
            switch (damage)
            {
                case "EmptyFile":
                    break;
                case "CutHeader":
                    writer.Write(healthy[..3]);
                    break;
                case "CutRecord":
                    writer.Write(healthy[..^2]);
                    break;
                case "GarbageTypeNameLength":
                    writer.Write(PackageInfo.Version);
                    writer.Write(0L);
                    writer.Write(1);
                    writer.Write(NegativeStringLength);
                    break;
                case "GarbageKeyLength":
                    WriteHeader(writer);
                    writer.Write(NegativeStringLength);
                    break;
                case "NegativeRecordSize":
                    WriteHeader(writer);
                    writer.Write("generation");
                    writer.Write(0);
                    writer.Write(-8L);
                    writer.Write(1);
                    break;
                case "TooLargeRecordSize":
                    WriteHeader(writer);
                    writer.Write("generation");
                    writer.Write(0);
                    writer.Write(long.MaxValue / 2);
                    writer.Write(1);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(damage), damage, null);
            }
            writer.Flush();
            return stream.ToArray();
        }

        private static void WriteHeader(BinaryWriter writer)
        {
            writer.Write(PackageInfo.Version);
            writer.Write(0L);
            writer.Write(1);
            writer.Write(Int32Serializer.Shared.TypeName);
            writer.Write(1);
        }

        private static byte[] WithUnknownType(byte[] healthy)
        {
            var bytes = (byte[])healthy.Clone();
            using var stream = new MemoryStream(bytes);
            using var reader = new BinaryReader(stream, Encoding.UTF8);
            using var writer = new BinaryWriter(stream, Encoding.UTF8);
            reader.ReadString();
            reader.ReadInt64();
            var serializersCount = reader.ReadInt32();
            for (var i = 0; i < serializersCount; i++)
            {
                reader.ReadString();
            }
            reader.ReadInt32();
            reader.ReadString();
            writer.Write(999);
            writer.Flush();
            return bytes;
        }
    }
}
