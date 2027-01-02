#nullable enable

using System;
using System.Globalization;
using System.IO;

namespace StealEveryGem.PlayableCore
{
    /// <summary>The save on disk was rejected and could not be backed up, so it must not be replaced or deleted.</summary>
    public sealed class RejectedSaveBackupException : IOException
    {
        public RejectedSaveBackupException(string path, Exception innerException)
            : base($"Rejected save '{path}' could not be backed up, so it was left untouched: {innerException.Message}", innerException)
        {
        }
    }

    public enum SaveLoadStatus
    {
        Missing = 0,
        Loaded = 1,
        RejectedAndBackedUp = 2,
        RejectedBackupFailed = 3,
    }

    public readonly struct SaveLoadResult
    {
        public SaveLoadResult(SaveLoadStatus status, string? backupPath = null, Exception? rejection = null, Exception? backupFailure = null)
        {
            Status = status;
            BackupPath = backupPath;
            Rejection = rejection;
            BackupFailure = backupFailure;
        }

        public SaveLoadStatus Status { get; }
        public string? BackupPath { get; }
        public Exception? Rejection { get; }
        public Exception? BackupFailure { get; }
    }

    /// <summary>
    /// Owns one save file. A save that fails to load is copied byte for byte to "name.rejected-0001", "-0002" and so on.
    /// Until that copy exists, <see cref="Write"/> and <see cref="Delete"/> refuse to touch the original.
    /// </summary>
    public sealed class SaveFileStore
    {
        private const string RejectedMarker = ".rejected-";
        private const string TemporarySuffix = ".tmp";

        private readonly string path;
        private bool rejectedSaveNeedsBackup;

        public SaveFileStore(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("A save path is required.", nameof(path));
            }

            this.path = Path.GetFullPath(path);
        }

        public bool IsOverwriteBlocked => rejectedSaveNeedsBackup;

        /// <summary>Passes the save text to <paramref name="load"/>; any exception it throws rejects the save.</summary>
        public SaveLoadResult Load(Action<string> load)
        {
            if (load == null)
            {
                throw new ArgumentNullException(nameof(load));
            }

            if (!File.Exists(path))
            {
                return new SaveLoadResult(SaveLoadStatus.Missing);
            }

            try
            {
                load(File.ReadAllText(path));
                rejectedSaveNeedsBackup = false;
                return new SaveLoadResult(SaveLoadStatus.Loaded);
            }
            catch (Exception rejection)
            {
                rejectedSaveNeedsBackup = true;
                try
                {
                    return new SaveLoadResult(SaveLoadStatus.RejectedAndBackedUp, BackUpRejectedSave(), rejection);
                }
                catch (RejectedSaveBackupException failure)
                {
                    return new SaveLoadResult(SaveLoadStatus.RejectedBackupFailed, null, rejection, failure);
                }
            }
        }

        /// <summary>Atomically replaces the save. Throws if a rejected save would be lost.</summary>
        public void Write(string json)
        {
            if (json == null)
            {
                throw new ArgumentNullException(nameof(json));
            }

            BackUpRejectedSave();
            string temporaryPath = path + TemporarySuffix;
            File.WriteAllText(temporaryPath, json);
            File.Move(temporaryPath, path, true);
        }

        /// <summary>Deletes the save. Throws if a rejected save would be lost.</summary>
        public void Delete()
        {
            BackUpRejectedSave();
            File.Delete(path);
        }

        private string? BackUpRejectedSave()
        {
            if (!rejectedSaveNeedsBackup)
            {
                return null;
            }

            try
            {
                string backupPath = CopyToNextFreeName(File.ReadAllBytes(path));
                rejectedSaveNeedsBackup = false;
                return backupPath;
            }
            catch (Exception exception)
            {
                throw new RejectedSaveBackupException(path, exception);
            }
        }

        private string CopyToNextFreeName(byte[] contents)
        {
            string directory = Path.GetDirectoryName(path)!;
            string prefix = Path.GetFileName(path) + RejectedMarker;
            int highest = 0;
            foreach (string entry in Directory.GetFileSystemEntries(directory, prefix + "*"))
            {
                string suffix = Path.GetFileName(entry).Substring(prefix.Length);
                if (!int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out int number))
                {
                    continue;
                }

                // Retrying the same bad save on every launch must not pile up copies.
                if (File.Exists(entry) && HasContents(entry, contents))
                {
                    return entry;
                }

                highest = Math.Max(highest, number);
            }

            string backupPath = Path.Combine(directory, prefix + checked(highest + 1).ToString("D4", CultureInfo.InvariantCulture));
            string temporaryPath = backupPath + TemporarySuffix;
            using (var stream = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(contents, 0, contents.Length);
                stream.Flush(true);
            }

            if (!HasContents(temporaryPath, contents))
            {
                throw new IOException($"Backup '{temporaryPath}' does not match the rejected save.");
            }

            File.Move(temporaryPath, backupPath, false);
            return backupPath;
        }

        private static bool HasContents(string candidatePath, byte[] contents)
        {
            return new FileInfo(candidatePath).Length == contents.Length
                && File.ReadAllBytes(candidatePath).AsSpan().SequenceEqual(contents);
        }
    }
}
