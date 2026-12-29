using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Simpiens.Diagnostics;
using Simpiens.Simulation.Persistence;
using ZLogger;

namespace Simpiens.Core.Session
{
    /// <summary>Captures and loads whole sessions (implemented by <see cref="SessionHost"/>). Main thread.</summary>
    public interface ISessionPersistence
    {
        /// <summary>The whole session at the current tick. Between ticks.</summary>
        SessionSave Capture();

        /// <summary>Loads a save over the running session, or refuses with a player-facing reason and changes nothing.</summary>
        bool TryRestore(SessionSave save, out string refusal);
    }

    /// <summary>What a save or a load did, in words the player can read.</summary>
    public readonly struct SaveOutcome
    {
        public readonly bool Succeeded;
        public readonly long Tick;
        public readonly string Message;

        public SaveOutcome(bool succeeded, long tick, string message)
        {
            Succeeded = succeeded;
            Tick = tick;
            Message = message;
        }
    }

    /// <summary>Summary of one <c>.simsave</c> file discovered in the saves directory (Epic SHELL, SHL-1, D5).</summary>
    public readonly struct SaveSlotInfo
    {
        public readonly string Path;
        public readonly string FileName;
        public readonly SavePreview Preview;
        public readonly bool IsReadable;
        public readonly bool IsCompatible;
        public readonly string Refusal;

        public SaveSlotInfo(string path, string fileName, SavePreview preview, bool isReadable, bool isCompatible, string refusal)
        {
            Path = path;
            FileName = fileName;
            Preview = preview;
            IsReadable = isReadable;
            IsCompatible = isCompatible;
            Refusal = refusal;
        }
    }

    /// <summary>The player's save storage: quick save, unlimited named manual saves, and rolling autosaves.</summary>
    public interface ISaveGameService
    {
        string Directory { get; }
        string QuickSavePath { get; }
        bool HasQuickSave { get; }

        /// <summary>True while a save is being written: a second save waits for the first.</summary>
        bool IsSaving { get; }

        /// <summary>Captures the session now, between ticks, and writes it to the quick-save slot off the main thread.</summary>
        Task<SaveOutcome> QuickSaveAsync();

        /// <summary>Captures the session now and writes it to the quick-save slot before returning.</summary>
        SaveOutcome QuickSave();

        /// <summary>Loads the quick-save slot into the running game, or refuses with a reason and changes nothing.</summary>
        SaveOutcome QuickLoad();

        /// <summary>Captures the session now and writes it to a named slot off the main thread.</summary>
        Task<SaveOutcome> SaveSlotAsync(string slotName, SaveSlotKind kind = SaveSlotKind.Manual);

        /// <summary>Captures the session now and writes it to a named slot synchronously.</summary>
        SaveOutcome SaveSlot(string slotName, SaveSlotKind kind = SaveSlotKind.Manual);

        /// <summary>Rotates into the next rolling autosave slot (<c>autosave-1..3.simsave</c>) off the main thread.</summary>
        Task<SaveOutcome> AutoSaveAsync();

        /// <summary>Rotates into the next rolling autosave slot (<c>autosave-1..3.simsave</c>) synchronously.</summary>
        SaveOutcome AutoSave();

        /// <summary>Loads a specific save file into the running session.</summary>
        SaveOutcome LoadFile(string path);

        /// <summary>Fast header-only preview inspection of a save file.</summary>
        bool TryInspectFile(string path, out SavePreview preview, out string refusal);

        /// <summary>Lists all <c>.simsave</c> files sorted newest-first using header-only preview reads.</summary>
        IReadOnlyList<SaveSlotInfo> ListSaves();

        /// <summary>Returns the newest readable, format-compatible save across all slot kinds, or null.</summary>
        SaveSlotInfo? GetLatestCompatibleSave();

        /// <summary>Deletes a save file strictly confined to <see cref="Directory"/>.</summary>
        bool DeleteSave(string path, out string error);
    }

    /// <summary>
    /// Multi-slot save storage under the host's folder: <c>quicksave.simsave</c>, named manual saves, and rolling
    /// <c>autosave-1..3.simsave</c>. Captures on the main thread between ticks, embeds a <see cref="SavePreview"/>
    /// header (format 19), and writes atomically through a temporary file so a crash mid-write never corrupts a slot.
    /// </summary>
    public sealed class SaveGameService : ISaveGameService
    {
        public const string QuickSaveName = "quicksave";
        public const string QuickSaveDisplayName = "Quick Save";
        public const string AutoSavePrefix = "autosave-";
        public const int AutoSaveCount = 3;

        private readonly ISessionPersistence _session;

        public SaveGameService(ISessionPersistence session, string directory)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            Directory = directory ?? throw new ArgumentNullException(nameof(directory));
            QuickSavePath = Path.Combine(Directory, QuickSaveName + SaveFile.Extension);
        }

        private volatile bool _isSaving;
        public string Directory { get; }
        public string QuickSavePath { get; }
        public bool HasQuickSave => File.Exists(QuickSavePath);
        public bool IsSaving => _isSaving;

        public Task<SaveOutcome> QuickSaveAsync()
            => SaveToPathAsync(QuickSavePath, QuickSaveDisplayName, SaveSlotKind.Quick, isQuick: true);

        public SaveOutcome QuickSave()
            => SaveToPath(QuickSavePath, QuickSaveDisplayName, SaveSlotKind.Quick, isQuick: true);

        public SaveOutcome QuickLoad()
        {
            if (IsSaving) return new SaveOutcome(false, -1, "Wait for the save to finish.");
            if (!HasQuickSave) return new SaveOutcome(false, -1, "There is no quick save yet.");
            return LoadFileCore(QuickSavePath, "Quick load");
        }

        public Task<SaveOutcome> SaveSlotAsync(string slotName, SaveSlotKind kind = SaveSlotKind.Manual)
        {
            string display = NormalizeDisplayName(slotName, kind);
            string path = ResolveSlotPath(display, kind);
            return SaveToPathAsync(path, display, kind, isQuick: kind == SaveSlotKind.Quick);
        }

        public SaveOutcome SaveSlot(string slotName, SaveSlotKind kind = SaveSlotKind.Manual)
        {
            string display = NormalizeDisplayName(slotName, kind);
            string path = ResolveSlotPath(display, kind);
            return SaveToPath(path, display, kind, isQuick: kind == SaveSlotKind.Quick);
        }

        public Task<SaveOutcome> AutoSaveAsync()
        {
            int slot = PickNextAutoSaveIndex();
            string path = AutoSavePath(slot);
            return SaveToPathAsync(path, $"Autosave {slot}", SaveSlotKind.Auto, isQuick: false);
        }

        public SaveOutcome AutoSave()
        {
            int slot = PickNextAutoSaveIndex();
            string path = AutoSavePath(slot);
            return SaveToPath(path, $"Autosave {slot}", SaveSlotKind.Auto, isQuick: false);
        }

        public SaveOutcome LoadFile(string path)
        {
            if (IsSaving) return new SaveOutcome(false, -1, "Wait for the save to finish.");
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return new SaveOutcome(false, -1, "The save file was not found.");
            return LoadFileCore(path, "Load");
        }

        public bool TryInspectFile(string path, out SavePreview preview, out string refusal)
            => SaveFile.TryReadPreview(path, out preview, out refusal);

        public IReadOnlyList<SaveSlotInfo> ListSaves()
        {
            var results = new List<SaveSlotInfo>();
            if (!System.IO.Directory.Exists(Directory)) return results;

            string[] files;
            try
            {
                files = System.IO.Directory.GetFiles(Directory, "*" + SaveFile.Extension);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                SimLog.Bootstrap.ZLogWarning($"Could not list saves in {Directory}: {e.Message}");
                return results;
            }

            for (int i = 0; i < files.Length; i++)
            {
                string path = files[i];
                string fileName = Path.GetFileName(path);
                if (SaveFile.TryReadPreview(path, out var preview, out string refusal))
                {
                    bool compatible = preview.FormatVersion == SessionSaveHeader.CurrentFormatVersion;
                    results.Add(new SaveSlotInfo(path, fileName, preview, isReadable: true, isCompatible: compatible,
                        compatible ? null : $"Format {preview.FormatVersion} (expected {SessionSaveHeader.CurrentFormatVersion})."));
                }
                else
                {
                    bool isOtherFormat = refusal != null && refusal.IndexOf("another version of the game", StringComparison.OrdinalIgnoreCase) >= 0;
                    results.Add(new SaveSlotInfo(path, fileName, preview: null, isReadable: isOtherFormat, isCompatible: false, refusal: refusal));
                }
            }

            results.Sort(CompareSlotsNewestFirst);
            return results;
        }

        public SaveSlotInfo? GetLatestCompatibleSave()
        {
            var saves = ListSaves();
            for (int i = 0; i < saves.Count; i++)
            {
                if (saves[i].IsReadable && saves[i].IsCompatible) return saves[i];
            }
            return null;
        }

        public bool DeleteSave(string path, out string error)
        {
            error = null;
            if (IsSaving)
            {
                error = "Wait for the save to finish.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(path))
            {
                error = "No save file selected.";
                return false;
            }
            if (!IsDirectChildSave(path))
            {
                error = "Cannot delete a file outside the saves folder.";
                return false;
            }
            if (!File.Exists(path))
            {
                error = "The save file was not found.";
                return false;
            }
            try
            {
                File.Delete(path);
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                error = $"Could not delete save ({e.GetType().Name}).";
                return false;
            }
        }

        private async Task<SaveOutcome> SaveToPathAsync(string path, string slotName, SaveSlotKind kind, bool isQuick)
        {
            if (IsSaving) return new SaveOutcome(false, -1, "A save is already being written.");
            if (!TryEncode(slotName, kind, out byte[] file, out long tick, out var failed)) return failed;

            _isSaving = true;
            try
            {
                await Task.Run(() => WriteThroughTemporaryFile(path, file));
                return Written(path, slotName, tick, file.Length, isQuick);
            }
            catch (Exception e)
            {
                return WriteFailed(path, tick, e);
            }
            finally
            {
                _isSaving = false;
            }
        }

        private SaveOutcome SaveToPath(string path, string slotName, SaveSlotKind kind, bool isQuick)
        {
            if (IsSaving) return new SaveOutcome(false, -1, "A save is already being written.");
            if (!TryEncode(slotName, kind, out byte[] file, out long tick, out var failed)) return failed;

            try
            {
                WriteThroughTemporaryFile(path, file);
                return Written(path, slotName, tick, file.Length, isQuick);
            }
            catch (Exception e)
            {
                return WriteFailed(path, tick, e);
            }
        }

        /// <summary>Captures and encodes on the calling (main) thread: the capture must happen between ticks.</summary>
        private bool TryEncode(string slotName, SaveSlotKind kind, out byte[] file, out long tick, out SaveOutcome failed)
        {
            try
            {
                var save = _session.Capture();
                if (save?.Header != null)
                {
                    save.Header.SlotName = slotName;
                    save.Header.SlotKind = kind;
                    save.Header.SavedUtcTicks = DateTime.UtcNow.Ticks;
                }
                file = SaveFile.Encode(save);
                tick = save.Header.Tick;
                failed = default;
                return true;
            }
            catch (Exception e)
            {
                SimLog.Bootstrap.ZLogError(e, $"Save failed while capturing the session");
                file = null;
                tick = -1;
                failed = new SaveOutcome(false, -1, "The game could not be saved.");
                return false;
            }
        }

        private SaveOutcome LoadFileCore(string path, string label)
        {
            byte[] file;
            try
            {
                file = File.ReadAllBytes(path);
            }
            catch (Exception e)
            {
                SimLog.Bootstrap.ZLogWarning($"{label} could not read {path}: {e.Message}");
                return new SaveOutcome(false, -1, $"The save could not be read ({e.GetType().Name}).");
            }

            if (!SaveFile.TryDecode(file, out var save, out string refusal) || !_session.TryRestore(save, out refusal))
            {
                SimLog.Bootstrap.ZLogWarning($"{label} refused: {refusal}");
                return new SaveOutcome(false, -1, refusal);
            }
            string name = string.IsNullOrWhiteSpace(save.Header.SlotName) ? Path.GetFileNameWithoutExtension(path) : save.Header.SlotName;
            return new SaveOutcome(true, save.Header.Tick,
                label == "Quick load" ? $"Loaded the save from tick {save.Header.Tick}." : $"Loaded '{name}' (tick {save.Header.Tick}).");
        }

        private static SaveOutcome Written(string path, string slotName, long tick, int bytes, bool isQuick)
        {
            SimLog.Bootstrap.ZLogInformation($"Save '{slotName}' written at t{tick}: {bytes} bytes to {path}");
            return new SaveOutcome(true, tick, isQuick ? $"Saved at tick {tick}." : $"Saved '{slotName}' at tick {tick}.");
        }

        private static SaveOutcome WriteFailed(string path, long tick, Exception e)
        {
            SimLog.Bootstrap.ZLogError(e, $"Save failed while writing {path}");
            return new SaveOutcome(false, tick, $"The save could not be written ({e.GetType().Name}).");
        }

        private string AutoSavePath(int index) => Path.Combine(Directory, AutoSavePrefix + index + SaveFile.Extension);

        private int PickNextAutoSaveIndex()
        {
            int oldestIndex = 1;
            long oldestStamp = long.MaxValue;
            for (int i = 1; i <= AutoSaveCount; i++)
            {
                string path = AutoSavePath(i);
                if (!File.Exists(path)) return i;
                long stamp = SaveFile.TryReadPreview(path, out var preview, out _) && preview.SavedUtcTicks > 0
                    ? preview.SavedUtcTicks
                    : File.GetLastWriteTimeUtc(path).Ticks;
                if (stamp < oldestStamp)
                {
                    oldestStamp = stamp;
                    oldestIndex = i;
                }
            }
            return oldestIndex;
        }

        public static string ResolveManualSlug(string displayName)
        {
            string slug = SanitizeSlug(displayName);
            if (IsReservedName(slug))
            {
                slug = "save-" + slug;
            }
            return slug;
        }

        private string ResolveSlotPath(string displayName, SaveSlotKind kind)
        {
            if (kind == SaveSlotKind.Quick) return QuickSavePath;
            string slug = kind == SaveSlotKind.Manual ? ResolveManualSlug(displayName) : SanitizeSlug(displayName);
            return Path.Combine(Directory, slug + SaveFile.Extension);
        }

        private static string NormalizeDisplayName(string slotName, SaveSlotKind kind)
        {
            if (kind == SaveSlotKind.Quick) return QuickSaveDisplayName;
            string trimmed = slotName?.Trim();
            if (string.IsNullOrEmpty(trimmed)) return kind == SaveSlotKind.Auto ? "Autosave" : "Save";
            return trimmed.Length > 48 ? trimmed.Substring(0, 48).Trim() : trimmed;
        }

        public static string SanitizeSlug(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "save";
            var sb = new StringBuilder(name.Length);
            bool lastDash = false;
            for (int i = 0; i < name.Length; i++)
            {
                char c = char.ToLowerInvariant(name[i]);
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_')
                {
                    sb.Append(c);
                    lastDash = false;
                }
                else if (c == ' ' || c == '-' || c == '.' || c == '/' || c == '\\')
                {
                    if (sb.Length > 0 && !lastDash)
                    {
                        sb.Append('-');
                        lastDash = true;
                    }
                }
            }
            while (sb.Length > 0 && sb[sb.Length - 1] == '-') sb.Length--;
            return sb.Length == 0 ? "save" : sb.ToString();
        }

        private static bool IsReservedName(string slug)
        {
            if (string.Equals(slug, QuickSaveName, StringComparison.OrdinalIgnoreCase)) return true;
            for (int i = 1; i <= AutoSaveCount; i++)
            {
                if (string.Equals(slug, AutoSavePrefix + i, StringComparison.OrdinalIgnoreCase)) return true;
            }
            switch (slug.ToLowerInvariant())
            {
                case "con": case "prn": case "aux": case "nul":
                case "com1": case "com2": case "com3": case "com4": case "com5": case "com6": case "com7": case "com8": case "com9":
                case "lpt1": case "lpt2": case "lpt3": case "lpt4": case "lpt5": case "lpt6": case "lpt7": case "lpt8": case "lpt9":
                    return true;
                default:
                    return false;
            }
        }

        private bool IsDirectChildSave(string path)
        {
            try
            {
                string root = Path.GetFullPath(Directory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string full = Path.GetFullPath(path);
                string parent = Path.GetDirectoryName(full)?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                return string.Equals(parent, root, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(Path.GetExtension(full), SaveFile.Extension, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static int CompareSlotsNewestFirst(SaveSlotInfo a, SaveSlotInfo b)
        {
            if (a.IsReadable != b.IsReadable) return a.IsReadable ? -1 : 1;
            if (a.IsCompatible != b.IsCompatible) return a.IsCompatible ? -1 : 1;
            long aUtc = a.Preview?.SavedUtcTicks ?? 0L;
            long bUtc = b.Preview?.SavedUtcTicks ?? 0L;
            int byUtc = bUtc.CompareTo(aUtc);
            if (byUtc != 0) return byUtc;
            long aTick = a.Preview?.Tick ?? 0L;
            long bTick = b.Preview?.Tick ?? 0L;
            int byTick = bTick.CompareTo(aTick);
            if (byTick != 0) return byTick;
            return string.Compare(a.FileName, b.FileName, StringComparison.Ordinal);
        }

        private static void WriteThroughTemporaryFile(string path, byte[] bytes)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) System.IO.Directory.CreateDirectory(directory);

            string temporary = path + ".tmp";
            try
            {
                File.WriteAllBytes(temporary, bytes);
                File.Move(temporary, path, overwrite: true);
            }
            catch
            {
                try { if (File.Exists(temporary)) File.Delete(temporary); } catch { }
                throw;
            }
        }
    }
}
