using System;

namespace Dailybolt.Core
{
    public enum TimerPhase { Idle = 0, Running = 1, Paused = 2, Finished = 3 }

    // Wall-clock based countdown: accuracy never depends on how often it is ticked.
    public sealed class CountdownTimer
    {
        public const long MaxDurationMs = (23L * 3600 + 59 * 60 + 59) * 1000;
        public static readonly TimeSpan StaleAfter = TimeSpan.FromHours(12);

        public TimerPhase Phase { get; private set; }
        public long TaskId { get; private set; }
        public long DurationMs { get; private set; }
        public DateTime EndUtc { get; private set; }
        public long PausedRemainingMs { get; private set; }

        public bool IsActive { get { return Phase != TimerPhase.Idle; } }

        public void Start(long taskId, long durationMs, DateTime nowUtc)
        {
            if (durationMs <= 0) throw new ArgumentOutOfRangeException("durationMs");
            if (durationMs > MaxDurationMs) durationMs = MaxDurationMs;
            TaskId = taskId;
            DurationMs = durationMs;
            EndUtc = nowUtc.AddMilliseconds(durationMs);
            PausedRemainingMs = 0;
            Phase = TimerPhase.Running;
        }

        public long RemainingMs(DateTime nowUtc)
        {
            switch (Phase)
            {
                case TimerPhase.Running:
                    double ms = Math.Ceiling((EndUtc - nowUtc).TotalMilliseconds);
                    return ms > 0 ? (long)ms : 0;
                case TimerPhase.Paused:
                    return PausedRemainingMs;
                default:
                    return 0;
            }
        }

        // 1 = just started, 0 = done.
        public double FractionRemaining(DateTime nowUtc)
        {
            if (DurationMs <= 0) return 0;
            double f = RemainingMs(nowUtc) / (double)DurationMs;
            return f < 0 ? 0 : (f > 1 ? 1 : f);
        }

        public bool Pause(DateTime nowUtc)
        {
            if (Phase != TimerPhase.Running) return false;
            long rem = RemainingMs(nowUtc);
            if (rem <= 0) return false;
            PausedRemainingMs = rem;
            Phase = TimerPhase.Paused;
            return true;
        }

        public bool Resume(DateTime nowUtc)
        {
            if (Phase != TimerPhase.Paused) return false;
            EndUtc = nowUtc.AddMilliseconds(PausedRemainingMs);
            PausedRemainingMs = 0;
            Phase = TimerPhase.Running;
            return true;
        }

        // Adds time to an active timer; on a finished timer it restarts as a snooze.
        public bool AddTime(long ms, DateTime nowUtc)
        {
            if (ms <= 0 || Phase == TimerPhase.Idle) return false;
            if (Phase == TimerPhase.Finished)
            {
                Start(TaskId, ms, nowUtc);
                return true;
            }
            long rem = RemainingMs(nowUtc);
            long newRem = Math.Min(rem + ms, MaxDurationMs);
            long added = newRem - rem;
            if (added <= 0) return false;
            DurationMs += added;
            if (Phase == TimerPhase.Running) EndUtc = nowUtc.AddMilliseconds(newRem);
            else PausedRemainingMs = newRem;
            return true;
        }

        public void Stop()
        {
            Phase = TimerPhase.Idle;
            TaskId = 0;
            DurationMs = 0;
            PausedRemainingMs = 0;
            EndUtc = default(DateTime);
        }

        // Returns true exactly once, when a running timer reaches zero.
        public bool Update(DateTime nowUtc)
        {
            if (Phase == TimerPhase.Running && nowUtc >= EndUtc)
            {
                Phase = TimerPhase.Finished;
                return true;
            }
            return false;
        }

        public void Restore(long taskId, long durationMs, DateTime endUtc, bool paused, long pausedRemainingMs, DateTime nowUtc)
        {
            Stop();
            if (taskId <= 0 || durationMs <= 0) return;
            if (paused)
            {
                if (pausedRemainingMs <= 0) return;
                TaskId = taskId;
                PausedRemainingMs = Math.Min(pausedRemainingMs, MaxDurationMs);
                DurationMs = Math.Max(durationMs, PausedRemainingMs);
                Phase = TimerPhase.Paused;
                return;
            }
            if (nowUtc - endUtc > StaleAfter) return;
            // Guard against clock changes producing an absurd remaining time.
            if ((endUtc - nowUtc).TotalMilliseconds > MaxDurationMs) endUtc = nowUtc.AddMilliseconds(MaxDurationMs);
            TaskId = taskId;
            DurationMs = Math.Max(durationMs, 1);
            EndUtc = endUtc;
            Phase = TimerPhase.Running;
        }
    }
}
