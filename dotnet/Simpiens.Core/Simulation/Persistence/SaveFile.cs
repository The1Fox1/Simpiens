using System;
using System.Buffers.Binary;
using System.IO;

namespace Simpiens.Simulation.Persistence
{
    /// <summary>
    /// A session save as a file (Milestone 1 save/load; format-19 embedded preview container in Epic SHELL, SHL-1, D5):
    /// a fixed 24-byte header (<c>"SIMPSAVE"</c>, format version, payload length, FNV-1a checksum), followed by the
    /// payload <c>[4B LE PreviewLength][SavePreview bytes][SessionSave bytes]</c>. Header-only scans read only
    /// <c>28 + PreviewLength</c> bytes via <see cref="TryReadPreview(string, out SavePreview, out string)"/>.
    /// A save from another format, a cut-off file or a damaged one is refused with a reason before anything is loaded.
    /// </summary>
    public static class SaveFile
    {
        public const string Extension = ".simsave";
        public const int HeaderSize = 24;
        private const int PreviewLengthSize = 4;
        private const int MaxPreviewBytes = 65536;

        private static readonly byte[] Magic = { (byte)'S', (byte)'I', (byte)'M', (byte)'P', (byte)'S', (byte)'A', (byte)'V', (byte)'E' };

        public static byte[] Encode(SessionSave save)
        {
            if (save == null) throw new ArgumentNullException(nameof(save));

            byte[] previewBytes = SaveSerializer.Serialize(SavePreview.From(save));
            byte[] bodyBytes = SaveSerializer.Serialize(save);
            int payloadLength = PreviewLengthSize + previewBytes.Length + bodyBytes.Length;

            var file = new byte[HeaderSize + payloadLength];
            var span = file.AsSpan();
            Magic.CopyTo(span);
            BinaryPrimitives.WriteInt32LittleEndian(span.Slice(8, 4), SessionSaveHeader.CurrentFormatVersion);
            BinaryPrimitives.WriteInt32LittleEndian(span.Slice(12, 4), payloadLength);

            var payload = span.Slice(HeaderSize, payloadLength);
            BinaryPrimitives.WriteInt32LittleEndian(payload.Slice(0, PreviewLengthSize), previewBytes.Length);
            previewBytes.CopyTo(payload.Slice(PreviewLengthSize, previewBytes.Length));
            bodyBytes.CopyTo(payload.Slice(PreviewLengthSize + previewBytes.Length, bodyBytes.Length));

            BinaryPrimitives.WriteUInt64LittleEndian(span.Slice(16, 8), Checksum(payload));
            return file;
        }

        /// <summary>Reads a save file, or explains (in player-facing text) why it can't be read.</summary>
        public static bool TryDecode(ReadOnlySpan<byte> file, out SessionSave save, out string refusal)
        {
            save = null;
            if (!TryValidateHeader(file, out int payloadLength, out refusal)) return false;

            if (payloadLength <= 0 || payloadLength != file.Length - HeaderSize)
            {
                refusal = $"The save is incomplete: it should hold {payloadLength} bytes of game but holds {file.Length - HeaderSize}.";
                return false;
            }

            var payload = file.Slice(HeaderSize);
            if (Checksum(payload) != BinaryPrimitives.ReadUInt64LittleEndian(file.Slice(16, 8)))
            {
                refusal = "The save is damaged: its contents don't match its checksum.";
                return false;
            }

            if (payload.Length < PreviewLengthSize)
            {
                refusal = "The save is damaged: its preview length is missing.";
                return false;
            }

            int previewLength = BinaryPrimitives.ReadInt32LittleEndian(payload.Slice(0, PreviewLengthSize));
            if (previewLength <= 0 || previewLength > MaxPreviewBytes || PreviewLengthSize + previewLength >= payload.Length)
            {
                refusal = "The save is damaged: its preview block is invalid.";
                return false;
            }

            try
            {
                save = SaveSerializer.Deserialize<SessionSave>(payload.Slice(PreviewLengthSize + previewLength));
            }
            catch (Exception e)
            {
                refusal = $"The save is damaged and can't be read ({e.GetType().Name}).";
                return false;
            }

            if (save?.Header == null)
            {
                save = null;
                refusal = "The save is damaged: it has no header.";
                return false;
            }
            refusal = null;
            return true;
        }

        /// <summary>Reads only the embedded <see cref="SavePreview"/> from a byte buffer without deserializing the world state.</summary>
        public static bool TryReadPreview(ReadOnlySpan<byte> file, out SavePreview preview, out string refusal)
        {
            preview = null;
            if (!TryValidateHeader(file, out int payloadLength, out refusal)) return false;
            if (file.Length < HeaderSize + PreviewLengthSize)
            {
                refusal = "The save is incomplete: its preview length is missing.";
                return false;
            }
            int previewLength = BinaryPrimitives.ReadInt32LittleEndian(file.Slice(HeaderSize, PreviewLengthSize));
            if (payloadLength <= PreviewLengthSize || previewLength <= 0 || previewLength > MaxPreviewBytes || PreviewLengthSize + previewLength >= payloadLength)
            {
                refusal = "The save is damaged: its preview block is invalid.";
                return false;
            }
            if (file.Length < HeaderSize + PreviewLengthSize + previewLength)
            {
                refusal = "The save is incomplete: its preview block is cut off.";
                return false;
            }
            return TryDecodePreview(file.Slice(HeaderSize + PreviewLengthSize, previewLength), out preview, out refusal);
        }

        /// <summary>Reads only <c>28 + PreviewLength</c> bytes from a stream without reading the full session payload.</summary>
        public static bool TryReadPreview(Stream stream, out SavePreview preview, out string refusal)
        {
            preview = null;
            if (stream == null)
            {
                refusal = "The save could not be read.";
                return false;
            }
            Span<byte> header = stackalloc byte[HeaderSize];
            if (!TryReadExact(stream, header))
            {
                refusal = "The file is not a Simpiens save.";
                return false;
            }
            if (!TryValidateHeader(header, out int payloadLength, out refusal)) return false;
            Span<byte> lengthBytes = stackalloc byte[PreviewLengthSize];
            if (!TryReadExact(stream, lengthBytes))
            {
                refusal = "The save is incomplete: its preview length is missing.";
                return false;
            }
            int previewLength = BinaryPrimitives.ReadInt32LittleEndian(lengthBytes);
            if (payloadLength <= PreviewLengthSize || previewLength <= 0 || previewLength > MaxPreviewBytes || PreviewLengthSize + previewLength >= payloadLength)
            {
                refusal = "The save is damaged: its preview block is invalid.";
                return false;
            }
            byte[] previewBytes = new byte[previewLength];
            if (!TryReadExact(stream, previewBytes))
            {
                refusal = "The save is incomplete: its preview block is cut off.";
                return false;
            }
            return TryDecodePreview(previewBytes, out preview, out refusal);
        }

        /// <summary>Fast header-only preview read directly from a <c>.simsave</c> file path.</summary>
        public static bool TryReadPreview(string path, out SavePreview preview, out string refusal)
        {
            preview = null;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                refusal = "The save file does not exist.";
                return false;
            }
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                return TryReadPreview(stream, out preview, out refusal);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                refusal = $"The save could not be read ({e.GetType().Name}).";
                return false;
            }
        }

        private static bool TryValidateHeader(ReadOnlySpan<byte> header, out int payloadLength, out string refusal)
        {
            payloadLength = 0;
            if (header.Length < HeaderSize || !header.Slice(0, Magic.Length).SequenceEqual(Magic))
            {
                refusal = "The file is not a Simpiens save.";
                return false;
            }

            int version = BinaryPrimitives.ReadInt32LittleEndian(header.Slice(8, 4));
            if (version != SessionSaveHeader.CurrentFormatVersion)
            {
                refusal = $"The save was made by another version of the game (save format {version}; this game reads format {SessionSaveHeader.CurrentFormatVersion}).";
                return false;
            }

            payloadLength = BinaryPrimitives.ReadInt32LittleEndian(header.Slice(12, 4));
            refusal = null;
            return true;
        }

        private static bool TryDecodePreview(ReadOnlySpan<byte> previewBytes, out SavePreview preview, out string refusal)
        {
            try
            {
                preview = SaveSerializer.Deserialize<SavePreview>(previewBytes);
            }
            catch (Exception e)
            {
                preview = null;
                refusal = $"The save preview is damaged ({e.GetType().Name}).";
                return false;
            }
            if (preview == null)
            {
                refusal = "The save preview is damaged.";
                return false;
            }
            refusal = null;
            return true;
        }

        private static bool TryReadExact(Stream stream, Span<byte> destination)
        {
            int offset = 0;
            while (offset < destination.Length)
            {
                int read = stream.Read(destination.Slice(offset));
                if (read <= 0) return false;
                offset += read;
            }
            return true;
        }

        /// <summary>FNV-1a, 64-bit.</summary>
        public static ulong Checksum(ReadOnlySpan<byte> bytes)
        {
            ulong h = 14695981039346656037UL;
            for (int i = 0; i < bytes.Length; i++)
            {
                h ^= bytes[i];
                h *= 1099511628211UL;
            }
            return h;
        }
    }
}
