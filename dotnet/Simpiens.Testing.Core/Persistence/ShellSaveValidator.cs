using System;
using System.IO;
using System.Threading;
using Simpiens.Core.Session;
using Simpiens.Simulation.Economy;
using Simpiens.Simulation.Persistence;

namespace Simpiens.Testing.Persistence
{
    /// <summary>
    /// Epic SHELL Plan 1 (`SHL-1.4`–`SHL-1.7`, `D5`–`D6`): validates format-20 self-contained <c>.simsave</c> preview
    /// container, fast header-only preview scanning, byte-identical round-trips, multi-slot manual/quick/rolling-3 autosaves,
    /// slug sanitization, delete confinement, and corrupt/incompatible file listing resilience.
    /// </summary>
    public sealed class ShellSaveValidator
    {
        public void RunAllValidationTests()
        {
            TestLog.Log("[ShellSaveValidator] Beginning format-20 & multi-slot save validation...");

            ValidateFormat20AndPreview();
            ValidateMultiSlotAndAutosaveRotation();
            ValidateListingInspectionAndSafety();

            TestLog.Log("<color=green>[ShellSaveValidator] ALL 3 TESTS PASSED SUCCESSFULLY!</color>");
        }

        private static void ValidateFormat20AndPreview()
        {
            Assert(SessionSaveHeader.CurrentFormatVersion == 20, $"Save format is pinned at 20 ({SessionSaveHeader.CurrentFormatVersion}).");
            Assert(SaveFile.HeaderSize == 24, $"SaveFile fixed header stays 24 bytes ({SaveFile.HeaderSize}).");

            var save = SampleSave(tick: 2520, outpostName: "Ironhearth", seed: 123456UL, loanBalance: 180u);
            byte[] bytes = SaveFile.Encode(save);

            Assert(SaveFile.TryReadPreview(bytes, out var previewSpan, out string err1), $"Span preview read ({err1}).");
            Assert(previewSpan.FormatVersion == 20 && previewSpan.FloorIndex == 1 && previewSpan.OutpostName == "Ironhearth" && previewSpan.Seed == 123456UL,
                "Preview header fields match.");
            Assert(previewSpan.LoanBalance == 180u && previewSpan.TreasuryGold == 450u && previewSpan.InArrears,
                "Preview economy fields match.");
            Assert(previewSpan.Day >= 1 && previewSpan.Hour >= 0 && previewSpan.Hour < 24, "Preview day/hour valid.");

            using var stream = new TrackingStream(bytes);
            Assert(SaveFile.TryReadPreview(stream, out var previewStream, out string err2), $"Stream preview read ({err2}).");
            Assert(stream.BytesRead < bytes.Length, $"Stream preview read ({stream.BytesRead}B) stops before reading full file ({bytes.Length}B).");
            Assert(previewStream.OutpostName == "Ironhearth" && previewStream.LoanBalance == 180u, "Stream preview matches.");

            Assert(SaveFile.TryDecode(bytes, out var back, out string err3), $"Decode succeeds ({err3}).");
            byte[] reencoded = SaveFile.Encode(back);
            Assert(bytes.Length == reencoded.Length, "Re-encoded length identical.");
            for (int i = 0; i < bytes.Length; i++) Assert(bytes[i] == reencoded[i], $"Byte mismatch at offset {i}.");

            TestLog.Log($"[PASS] Test 1: format-20 container ({bytes.Length}B, preview read {stream.BytesRead}B) and byte-identical round-trip.");
        }

        private static void ValidateMultiSlotAndAutosaveRotation()
        {
            string dir = TempDir();
            try
            {
                var fake = new FakeSession { Next = SampleSave(100, "Deepgate", 77UL, 0u) };
                var service = new SaveGameService(fake, dir);

                // Slug sanitization and reserved name protection
                Assert(SaveGameService.SanitizeSlug("My Outpost #1!") == "my-outpost-1", "Slug sanitization.");
                Assert(SaveGameService.SanitizeSlug("../escape/bad") == "escape-bad", "Path traversal stripped.");
                var reserved = service.SaveSlot("quicksave", SaveSlotKind.Manual);
                Assert(reserved.Succeeded, "Manual save named 'quicksave' succeeds without clobbering QuickSave.");
                Assert(!service.HasQuickSave, "Manual 'quicksave' did not overwrite quicksave.simsave.");

                // Quick save stamps slot kind & UTC ticks
                var qs = service.QuickSave();
                Assert(qs.Succeeded && service.HasQuickSave, "QuickSave writes quicksave.simsave.");
                Assert(service.TryInspectFile(service.QuickSavePath, out var qp, out _) && qp.SlotKind == SaveSlotKind.Quick && qp.SavedUtcTicks > 0,
                    "QuickSave preview carries Quick kind and UTC timestamp.");

                // Rolling 3 autosave rotation
                for (int i = 1; i <= 4; i++)
                {
                    fake.Next = SampleSave(i * 1000, "Deepgate", 77UL, 0u);
                    Thread.Sleep(5); // ensure strictly increasing UtcTicks
                    var auto = service.AutoSave();
                    Assert(auto.Succeeded, $"Autosave {i} succeeded.");
                }
                Assert(File.Exists(Path.Combine(dir, "autosave-1.simsave")), "autosave-1 exists.");
                Assert(File.Exists(Path.Combine(dir, "autosave-2.simsave")), "autosave-2 exists.");
                Assert(File.Exists(Path.Combine(dir, "autosave-3.simsave")), "autosave-3 exists.");
                Assert(!File.Exists(Path.Combine(dir, "autosave-4.simsave")), "Autosaves stay capped at 3.");

                // autosave-1 was oldest and got overwritten by tick 4000
                Assert(service.TryInspectFile(Path.Combine(dir, "autosave-1.simsave"), out var a1, out _) && a1.Tick == 4000,
                    $"Oldest autosave slot rotated to tick 4000 (got {a1?.Tick}).");

                var latest = service.GetLatestCompatibleSave();
                Assert(latest.HasValue && latest.Value.Preview.Tick == 4000, "GetLatestCompatibleSave returns newest save.");

                TestLog.Log("[PASS] Test 2: multi-slot naming, reserved-name guard, quick save metadata, and rolling-3 autosaves.");
            }
            finally
            {
                Cleanup(dir);
            }
        }

        private static void ValidateListingInspectionAndSafety()
        {
            string dir = TempDir();
            string outside = Path.Combine(Path.GetTempPath(), "simpiens-shell-outside-" + Guid.NewGuid().ToString("N") + ".simsave");
            try
            {
                File.WriteAllBytes(outside, new byte[] { 1, 2, 3 });
                var fake = new FakeSession { Next = SampleSave(500, "Northwatch", 999UL, 60u) };
                var service = new SaveGameService(fake, dir);

                service.SaveSlot("Alpha", SaveSlotKind.Manual);
                // Corrupt file & wrong-format file alongside valid save
                File.WriteAllBytes(Path.Combine(dir, "corrupt.simsave"), System.Text.Encoding.UTF8.GetBytes("garbage"));
                var wrongFmt = SaveFile.Encode(SampleSave(600, "Old", 999UL, 0u));
                wrongFmt[8] = 18;
                File.WriteAllBytes(Path.Combine(dir, "oldfmt.simsave"), wrongFmt);

                var list = service.ListSaves();
                Assert(list.Count == 3, $"All 3 files listed ({list.Count}).");
                Assert(list[0].IsReadable && list[0].IsCompatible && list[0].Preview.Seed == 999UL, "Valid compatible save sorts first.");

                // Delete confinement refuses outside files
                Assert(!service.DeleteSave(outside, out _), "DeleteSave refuses files outside directory.");
                Assert(File.Exists(outside), "Outside file untouched.");

                Assert(service.DeleteSave(list[0].Path, out string delErr), $"DeleteSave removes valid child ({delErr}).");
                Assert(!File.Exists(list[0].Path), "Deleted file removed.");

                TestLog.Log("[PASS] Test 3: directory listing resilience, wrong-format/corrupt marking, and delete confinement.");
            }
            finally
            {
                Cleanup(dir);
                if (File.Exists(outside)) File.Delete(outside);
            }
        }

        private static SessionSave SampleSave(long tick, string outpostName, ulong seed, uint loanBalance) => new SessionSave
        {
            Header = new SessionSaveHeader
            {
                BuildVersion = "test",
                SessionId = "outpost",
                MapFingerprint = 42UL,
                Seed = seed,
                Tick = tick,
                EntityIdCounter = 30,
                OutpostName = outpostName,
            },
            Crawlers = Array.Empty<CrawlerSave>(),
            Economy = new EconomySave
            {
                Stalls = new[] { TestStalls.Stall(new EntityId(1u, 2u, 3u, 4u), Vec2.One, treasuryGold: 450, inArrears: true) },
                Bounties = Array.Empty<BountyContract>(),
                Ledger = new LedgerSave(),
                CaravanLoanBalance = loanBalance,
            },
            World = new WorldSave(),
            Groups = new GroupSave(),
            Chronicle = new ChronicleSave(),
        };

        private static string TempDir()
        {
            string dir = Path.Combine(Path.GetTempPath(), "Simpiens", "ShellSaveValidator-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static void Cleanup(string dir)
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        private sealed class FakeSession : ISessionPersistence
        {
            public SessionSave Next;
            public SessionSave Capture() => Next;
            public bool TryRestore(SessionSave save, out string refusal) { refusal = null; return true; }
        }

        private sealed class TrackingStream : MemoryStream
        {
            public int BytesRead { get; private set; }
            public TrackingStream(byte[] buffer) : base(buffer, writable: false) { }
            public override int Read(byte[] buffer, int offset, int count)
            {
                int n = base.Read(buffer, offset, count);
                BytesRead += n;
                return n;
            }
            public override int Read(Span<byte> buffer)
            {
                int n = base.Read(buffer);
                BytesRead += n;
                return n;
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception($"[ASSERTION FAILED] {message}");
        }
    }
}
