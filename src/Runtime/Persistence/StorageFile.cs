using System.Collections.Concurrent;
using System.IO;
using System.Runtime.ExceptionServices;

namespace Appegy.Storage
{
    internal sealed class StorageFile
    {
        internal const string TempFileExtension = ".tmp";
        internal const string BackupFileExtension = ".bak";

        private const int NoBuffering = 1;

        private static readonly ConcurrentDictionary<string, StorageFile> _files = new();

        internal delegate bool ReadAttempt(string filePath, out StorageFileCorruptedException failure);

        public readonly string Main;
        public readonly string Temp;
        public readonly string Backup;

        private readonly object _publishGate = new();

        private StorageFile(string mainFilePath)
        {
            Main = mainFilePath;
            Temp = mainFilePath + TempFileExtension;
            Backup = mainFilePath + BackupFileExtension;
        }

        public static StorageFile Of(string filePath)
        {
            return _files.GetOrAdd(Normalize(filePath), path => new StorageFile(path));
        }

        public static string Normalize(string filePath)
        {
            return Path.GetFullPath(filePath).TrimEnd(Path.DirectorySeparatorChar);
        }

        public void Publish(StorageSnapshot snapshot)
        {
            try
            {
                lock (_publishGate)
                {
                    if (snapshot.IsEmpty)
                    {
                        RemoveFiles();
                        return;
                    }

                    WriteTemp(snapshot);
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
            finally
            {
                snapshot.Release();
            }
        }

        public void Remove()
        {
            lock (_publishGate)
            {
                RemoveFiles();
            }
        }

        public void Load(ReadAttempt tryRead)
        {
            lock (_publishGate)
            {
                if (!File.Exists(Main))
                {
                    if (!File.Exists(Temp) || !File.Exists(Backup))
                    {
                        return;
                    }
                    File.Move(Temp, Main);
                }

                if (tryRead(Main, out var failure))
                {
                    DeleteFileIfExists(Temp);
                    return;
                }

                if (File.Exists(Backup))
                {
                    File.Replace(Backup, Main, null);
                    if (tryRead(Main, out _))
                    {
                        DeleteFileIfExists(Temp);
                        return;
                    }
                }

                DeleteFileIfExists(Main);
                ExceptionDispatchInfo.Capture(failure).Throw();
            }
        }

        private void WriteTemp(StorageSnapshot snapshot)
        {
            EnsureDirectoryExists();
            using var stream = new FileStream(Temp, FileMode.Create, FileAccess.Write, FileShare.None, NoBuffering);
            stream.Write(snapshot.Buffer, 0, snapshot.Length);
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
