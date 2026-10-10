using System;
using System.Collections.Generic;
using UnityEngine;

namespace CompleteTools
{
    /// <summary>
    /// Error logging for code that runs every frame. A persistent fault there would otherwise write a stack trace
    /// per frame, bury its first occurrence and stall the game on log I/O. Each distinct fault is logged in full
    /// once; its repeats are only counted, with a one-line reminder at 10, 100, 1000, ... occurrences.
    /// </summary>
    internal static class FaultLog
    {
        // Bounds the memory if a fault's message varies per call (an id, a frame number) and so never repeats exactly.
        private const int MaxDistinctFaults = 32;

        private static readonly Dictionary<string, long> Counts = new Dictionary<string, long>();
        private static bool _capReported;

        public static void Error(string context, Exception e)
        {
            // No e.GetType(): Type.Name is MemberInfo.Name, and System.Reflection fails the load-time sandbox.
            string key = context + "|" + e.Message;
            if (Counts.TryGetValue(key, out long count))
            {
                Counts[key] = ++count;
                if (IsPowerOfTen(count))
                    Debug.LogError($"[CompleteTools] {context}: the same fault again, {count} times so far: {e.Message}");
                return;
            }

            if (Counts.Count >= MaxDistinctFaults)
            {
                if (!_capReported)
                {
                    _capReported = true;
                    Debug.LogError($"[CompleteTools] {MaxDistinctFaults} distinct faults logged; further new ones are not logged");
                }
                return;
            }

            Counts[key] = 1;
            Debug.LogError($"[CompleteTools] {context}: {e}\n(logged once; repeats of this fault are counted, not logged)");
        }

        private static bool IsPowerOfTen(long n)
        {
            if (n < 10)
                return false;
            while (n % 10 == 0)
                n /= 10;
            return n == 1;
        }
    }
}
