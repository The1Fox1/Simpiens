using System;
using System.Collections.Generic;
using Simpiens.Simulation.Persistence;

namespace Simpiens.Presentation
{
    /// <summary>What a <see cref="HostCommand"/> asks the session's host to do.</summary>
    public enum HostCommandType
    {
        /// <summary>Run at <see cref="HostCommand.Speed"/> times real time (kept through a pause).</summary>
        SetSpeed,
        /// <summary>Stop the clock; the speed is kept for the resume.</summary>
        Pause,
        /// <summary>Run again at the kept speed.</summary>
        Resume,
        /// <summary>Capture the session now and write it to the quick-save slot.</summary>
        QuickSave,
        /// <summary>Replace the session with the quick save.</summary>
        QuickLoad,
        /// <summary>Respawn as the registered session <see cref="HostCommand.SessionId"/>.</summary>
        SwitchSession,
        /// <summary>Capture the session now and rotate it into the rolling autosave slots.</summary>
        AutoSave,
        /// <summary>Capture the session now and write it to a named slot.</summary>
        SaveSlot,
        /// <summary>Replace the session with a specific save file.</summary>
        LoadFile,
    }

    /// <summary>
    /// A request to whoever runs the session (review D3): its speed, a pause, a save, a load or a switch. These are the
    /// host's decisions, not a view's, so the dashboard and the keys only queue them (<see cref="IHostCommands"/>), and
    /// the host applies them between frames, before the ticks, the way the player's influence enters as typed commands
    /// (ROADMAP §1A.1). In a multiplayer game the same commands would travel to the server.
    /// </summary>
    public readonly struct HostCommand : IEquatable<HostCommand>
    {
        private HostCommand(HostCommandType type, float speed = 0f, string sessionId = null, string slotName = null, SaveSlotKind slotKind = SaveSlotKind.Manual, string filePath = null)
        {
            Type = type;
            Speed = speed;
            SessionId = sessionId;
            SlotName = slotName;
            SlotKind = slotKind;
            FilePath = filePath;
        }

        public HostCommandType Type { get; }

        /// <see cref="HostCommandType.SetSpeed"/>: the multiple of real time, above zero.
        public float Speed { get; }

        /// <see cref="HostCommandType.SwitchSession"/>: the session's id.
        public string SessionId { get; }

        /// <see cref="HostCommandType.SaveSlot"/>: display name of the save slot.
        public string SlotName { get; }

        /// <see cref="HostCommandType.SaveSlot"/>: kind of save slot.
        public SaveSlotKind SlotKind { get; }

        /// <see cref="HostCommandType.LoadFile"/>: absolute path of the save file to load.
        public string FilePath { get; }

        public static HostCommand SetSpeed(float speed)
            => speed > 0f ? new HostCommand(HostCommandType.SetSpeed, speed) : throw new ArgumentOutOfRangeException(nameof(speed), speed, "A speed is above zero; pausing is its own command.");

        public static readonly HostCommand Pause = new HostCommand(HostCommandType.Pause);
        public static readonly HostCommand Resume = new HostCommand(HostCommandType.Resume);
        public static readonly HostCommand QuickSave = new HostCommand(HostCommandType.QuickSave);
        public static readonly HostCommand QuickLoad = new HostCommand(HostCommandType.QuickLoad);
        public static readonly HostCommand AutoSave = new HostCommand(HostCommandType.AutoSave);

        public static HostCommand SaveSlot(string slotName, SaveSlotKind kind = SaveSlotKind.Manual)
            => new HostCommand(HostCommandType.SaveSlot, slotName: slotName ?? string.Empty, slotKind: kind);

        public static HostCommand LoadFile(string filePath)
            => !string.IsNullOrEmpty(filePath) ? new HostCommand(HostCommandType.LoadFile, filePath: filePath) : throw new ArgumentException("A load names its file path.", nameof(filePath));

        public static HostCommand SwitchSession(string sessionId)
            => !string.IsNullOrEmpty(sessionId) ? new HostCommand(HostCommandType.SwitchSession, sessionId: sessionId) : throw new ArgumentException("A switch names its session.", nameof(sessionId));

        public bool Equals(HostCommand other)
            => Type == other.Type
               && Speed.Equals(other.Speed)
               && string.Equals(SessionId, other.SessionId, StringComparison.Ordinal)
               && string.Equals(SlotName, other.SlotName, StringComparison.Ordinal)
               && SlotKind == other.SlotKind
               && string.Equals(FilePath, other.FilePath, StringComparison.Ordinal);

        public override bool Equals(object obj) => obj is HostCommand other && Equals(other);

        public override int GetHashCode() => HashCode.Combine((int)Type, Speed, SessionId, SlotName, (int)SlotKind, FilePath);

        public override string ToString() => Type switch
        {
            HostCommandType.SetSpeed => $"SetSpeed({Speed}x)",
            HostCommandType.SwitchSession => $"SwitchSession({SessionId})",
            HostCommandType.SaveSlot => $"SaveSlot({SlotName}, {SlotKind})",
            HostCommandType.LoadFile => $"LoadFile({FilePath})",
            _ => Type.ToString(),
        };
    }

    /// <summary>Where the views send <see cref="HostCommand"/>s: the host applies them before its next ticks.</summary>
    public interface IHostCommands
    {
        void Enqueue(in HostCommand command);
    }

    /// <summary>The client's queue of host commands, applied in the order they came (<see cref="Drain"/>).</summary>
    public sealed class HostCommandQueue : IHostCommands
    {
        private List<HostCommand> _pending = new List<HostCommand>(8);
        private List<HostCommand> _draining = new List<HostCommand>(8);

        public int Count => _pending.Count;

        public void Enqueue(in HostCommand command) => _pending.Add(command);

        /// <summary>
        /// The queued commands, oldest first, and an empty queue. A command queued while these are applied (a load
        /// raising events that queue another) waits for the next drain. The list is reused: read it before draining again.
        /// </summary>
        public IReadOnlyList<HostCommand> Drain()
        {
            (_pending, _draining) = (_draining, _pending);
            _pending.Clear();
            return _draining;
        }
    }
}
