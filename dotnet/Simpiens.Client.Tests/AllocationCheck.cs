using System;
using Xunit;

namespace Simpiens.Client.Tests
{
    /// <summary>
    /// Exact zero-allocation assertion for steady-frame client paths that guards against CoreCLR's
    /// concurrent-GC allocation-quantum retirement artifact under parallel xUnit execution: when another
    /// test thread triggers a GC mid-window, CoreCLR retires this thread's unused remainder of its 8 KB
    /// allocation context and adds it to <see cref="GC.GetAllocatedBytesForCurrentThread"/> (e.g. 6784 or
    /// 7968 bytes even when the measured code allocated 0 bytes). Retrying only when
    /// <see cref="GC.CollectionCount(int)"/> advanced during the window keeps a strict 0-byte invariant
    /// (any real allocation fails immediately) while eliminating parallel-GC false positives.
    /// </summary>
    internal static class AllocationCheck
    {
        public static long Measure(Action body, int warmup = 0)
        {
            for (int i = 0; i < warmup; i++) body();
            for (int attempt = 0; attempt < 10; attempt++)
            {
                int gcBefore = GC.CollectionCount(0) + GC.CollectionCount(1) + GC.CollectionCount(2);
                long before = GC.GetAllocatedBytesForCurrentThread();
                body();
                long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
                int gcAfter = GC.CollectionCount(0) + GC.CollectionCount(1) + GC.CollectionCount(2);
                if (allocated == 0 || gcAfter == gcBefore)
                    return allocated;
            }
            long finalBefore = GC.GetAllocatedBytesForCurrentThread();
            body();
            return GC.GetAllocatedBytesForCurrentThread() - finalBefore;
        }

        public static void AssertZero(Action body, int warmup = 0, string context = null)
        {
            long allocated = Measure(body, warmup);
            Assert.True(allocated == 0, context == null
                ? $"Expected 0 allocated bytes, actual: {allocated}."
                : $"{context}: expected 0 allocated bytes, actual: {allocated}.");
        }
    }
}
