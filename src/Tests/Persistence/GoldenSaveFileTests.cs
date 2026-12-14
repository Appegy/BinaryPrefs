using System;
using System.Collections.Generic;
using System.IO;
using FluentAssertions;
using NUnit.Framework;
using UnityEngine;

namespace Appegy.Storage
{
    public class GoldenSaveFileTests : BaseStorageTests
    {
        private const string SaveFileOfVersion121 =
            "BTEuMi4xAAAAAAAAAAAaAAAABGJvb2wEY2hhcgRieXRlAAAAA2ludAAEbG9uZwAFZmxvYXQGZG91YmxlB2RlY2ltYWwGc3RyaW5nCERhdGVUaW1lCFRpbWVTcGFuCnF1YXRlcm5pb24ACHZlY3RvcjNmAAh2ZWN0b3IyaQALR29sZGVuTGV2ZWwTUmVhY3RpdmVMaXN0" +
            "YDE8aW50PhVSZWFjdGl2ZVNldGAxPHN0cmluZz4gUmVhY3RpdmVEaWN0aW9uYXJ5YDI8c3RyaW5nOmludD4SAAAAA2ludAYAAAAEAAAAAAAAACoAAAAEbG9uZwgAAAAIAAAAAAAAAADmjuf9////BGJvb2wAAAAAAQAAAAAAAAABBWZsb2F0CgAAAAQAAAAAAAAAAADA" +
            "PwZkb3VibGULAAAACAAAAAAAAAAYLURU+yEJQAdkZWNpbWFsDAAAABAAAAAAAAAA0gQAAAAAAAAAAAAAAAACAAZzdHJpbmcNAAAAEgAAAAAAAAAOAAAAaMOpbGxvLCDQvNC40YAEY2hhcgEAAAACAAAAAAAAABYEBGJ5dGUCAAAAAQAAAAAAAADIBGRhdGUOAAAACAAA" +
            "AAAAAAAAlOWJpSPfSARzcGFuDwAAAAgAAAAAAAAAAJymkgwAAAAHdmVjdG9yMxIAAAAMAAAAAAAAAAAAgD8AAABAAABAQApxdWF0ZXJuaW9uEAAAABAAAAAAAAAAAAAAAAAAAAAAAAAAAACAPwp2ZWN0b3IyaW50FAAAAAgAAAAAAAAABAAAAPv///8FbGV2ZWwWAAAA" +
            "AQAAAAAAAAACBGxpc3QXAAAAEAAAAAAAAAADAAAAAQAAAAIAAAADAAAAA3NldBgAAAAOAAAAAAAAAAIAAAABAAAAYQEAAABiCmRpY3Rpb25hcnkZAAAAFgAAAAAAAAACAAAAAQAAAHgBAAAAAQAAAHkCAAAA";

        public enum GoldenLevel : byte
        {
            Easy,
            Normal,
            Hard
        }

        [Test]
        public void WhenSaveFileOfVersion121Loaded_ThenEveryValueIsRestored()
        {
            File.WriteAllBytes(StoragePath, Convert.FromBase64String(SaveFileOfVersion121));

            using var storage = Configure(BinaryStorage.Construct(StoragePath, FileStorageBackend.Default)).Build(KeyLoadFailedBehaviour.ThrowException);

            storage.Keys.Should().HaveCount(18);
            storage.Get<int>("int").Should().Be(42);
            storage.Get<long>("long").Should().Be(-9_000_000_000L);
            storage.Get<bool>("bool").Should().BeTrue();
            storage.Get<float>("float").Should().Be(1.5f);
            storage.Get<double>("double").Should().Be(Math.PI);
            storage.Get<decimal>("decimal").Should().Be(12.34m);
            storage.Get<string>("string").Should().Be("héllo, мир");
            storage.Get<char>("char").Should().Be('Ж');
            storage.Get<byte>("byte").Should().Be(200);
            storage.Get<DateTime>("date").Should().Be(new DateTime(2026, 10, 6, 12, 30, 0, DateTimeKind.Utc));
            storage.Get<TimeSpan>("span").Should().Be(new TimeSpan(1, 30, 0));
            storage.Get<Vector3>("vector3").Should().Be(new Vector3(1, 2, 3));
            storage.Get<Quaternion>("quaternion").Should().Be(new Quaternion(0, 0, 0, 1));
            storage.Get<Vector2Int>("vector2int").Should().Be(new Vector2Int(4, -5));
            storage.Get<GoldenLevel>("level").Should().Be(GoldenLevel.Hard);
            storage.GetListOf<int>("list").Should().Equal(1, 2, 3);
            storage.GetSetOf<string>("set").Should().BeEquivalentTo("a", "b");
            storage.GetDictionaryOf<string, int>("dictionary").Should().BeEquivalentTo(new Dictionary<string, int> { ["x"] = 1, ["y"] = 2 });
        }

        private static BinaryStorage.Builder Configure(BinaryStorage.Builder builder)
        {
            return builder
                .AddPrimitiveTypes()
                .SupportEnum<GoldenLevel>()
                .SupportListsOf<int>()
                .SupportSetsOf<string>()
                .SupportDictionariesOf<string, int>();
        }
    }
}
