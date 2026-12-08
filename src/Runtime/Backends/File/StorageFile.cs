using System;
using System.Collections.Concurrent;
using System.IO;

namespace Appegy.Storage
{
    internal sealed class StorageFile
    {
        internal const string TempFileExtension = ".tmp";
        internal const string BackupFileExtension = ".bak";

        private const int NoBuffering = 1;

        private static readonly ConcurrentDictionary<string, StorageFile> _files = new();

        public readonly string Main;
        public readonly string Temp;
        public readonly string Backup;

        private readonly object _publishGate = new();

        private StorageFile(string mainFilePath)
        {
            Main = mainFilePath;
            Temp = mainFilePath + TempFileExtension;
            Backup = mainFilePath + BackupFileExtension;
            Writer = new BackgroundFileWriter(this);
        }

        public BackgroundFileWriter Writer { get; }

        public static StorageFile Of(string filePath)
        {
            return _files.GetOrAdd(Path.GetFullPath(filePath).TrimEnd(Path.DirectorySeparatorChar), path => new StorageFile(path));
        }

        public void Publish(ReadOnlySpan<byte> data)
        {
            lock (_publishGate)
            {
                WriteTemp(data);
                if (File.Exists(Main))
                {
                    File.Replace(Temp, Main, Backup);
                }
                else
                {
                    File.Move(Temp, Main);
                }
            }
        }

        public void Remove()
        {
            lock (_publishGate)
            {
                RemoveFiles();
            }
        }

        public byte[] Load()
        {
            lock (_publishGate)
            {
                if (!File.Exists(Main))
                {
                    if (!File.Exists(Temp) || !File.Exists(Backup))
                    {
                        return null;
                    }
                    File.Move(Temp, Main);
                }

                var main = File.ReadAllBytes(Main);
                if (StorageFormat.IsStructurallyValid(main))
                {
                    DeleteFileIfExists(Temp);
                    return main;
                }

                if (File.Exists(Backup))
                {
                    File.Replace(Backup, Main, null);
                    var backup = File.ReadAllBytes(Main);
                    if (StorageFormat.IsStructurallyValid(backup))
                    {
                        DeleteFileIfExists(Temp);
                        return backup;
                    }
                }

                DeleteFileIfExists(Main);
                return main;
            }
        }

        private void WriteTemp(ReadOnlySpan<byte> data)
        {
            EnsureDirectoryExists();
            using var stream = new FileStream(Temp, FileMode.Create, FileAccess.Write, FileShare.None, NoBuffering);
            stream.Write(data);
            stream.Flush(true);
        }

        private void RemoveFiles()
        {
            DeleteFileIfExists(Backup);
            DeleteFileIfExists(Main);
            DeleteFileIfExists(Temp);
        }

        private void EnsureDirectoryExists()
        {
            var directoryName = Path.GetDirectoryName(Main);
            if (!string.IsNullOrEmpty(directoryName) && !Directory.Exists(directoryName))
            {
                Directory.CreateDirectory(directoryName);
            }
        }

        private static void DeleteFileIfExists(string filePath)
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
    }
}
