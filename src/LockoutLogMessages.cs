using System;
using System.Globalization;

namespace AcumaticaLockoutLog
{
    /// <summary>The lockout as Apply Updates shows it at one moment.</summary>
    public sealed class LockoutSnapshot
    {
        /// <summary>A lockout for this instance only is scheduled (a file in the site folder).</summary>
        public bool ThisInstance { get; set; }

        /// <summary>A lockout for all instances is scheduled (the UPLock table).</summary>
        public bool AllInstances { get; set; }

        /// <summary>When the lockout starts, in the signed-in user's time zone.</summary>
        public DateTime? LocalTime { get; set; }

        /// <summary>When the lockout starts, in UTC.</summary>
        public DateTime? UtcTime { get; set; }

        /// <summary>The reason typed on the Schedule Maintenance dialog.</summary>
        public string Reason { get; set; }

        /// <summary>Any lockout is scheduled.</summary>
        public bool Any => ThisInstance || AllInstances;
    }

    /// <summary>One entry for System Events and the trace.</summary>
    public sealed class LockoutLogEntry
    {
        /// <summary>The System Events EventID.</summary>
        public string EventId { get; set; }

        /// <summary>A short title for the trace line.</summary>
        public string Title { get; set; }

        /// <summary>The message, which names the user.</summary>
        public string Message { get; set; }
    }

    /// <summary>
    /// What to log when Schedule Maintenance or Stop Maintenance changes the lockout, and nothing when it does not.
    /// </summary>
    public static class LockoutLogMessages
    {
        /// <summary>The Source column in System Events.</summary>
        public const string Source = "System";

        // The Event column in System Events. Acumatica shows an ID it has no text for as it is, so these are plain words.
        // Acumatica throttles repeats of the same EventID within a minute, so each differs.
        public const string ScheduledEventId = "Lockout scheduled";
        public const string StoppedEventId = "Lockout stopped";
        public const string ChangedEventId = "Lockout changed";

        /// <summary>The start of every trace line this package writes.</summary>
        public const string TracePrefix = "AcumaticaLockoutLog | ";

        /// <summary>The entry for a change from before to after, or null when the lockout did not change.</summary>
        public static LockoutLogEntry Describe(LockoutSnapshot before, LockoutSnapshot after, string user)
            => Describe(before, after, user, CultureInfo.CurrentCulture);

        /// <summary>
        /// The entry for a change from before to after, or null when the lockout did not change. Dates and times are
        /// written in the culture given: in Acumatica, the signed-in user's locale.
        /// </summary>
        public static LockoutLogEntry Describe(LockoutSnapshot before, LockoutSnapshot after, string user, CultureInfo culture)
        {
            culture = culture ?? CultureInfo.CurrentCulture;
            before = before ?? new LockoutSnapshot();
            after = after ?? new LockoutSnapshot();
            if (Same(before, after))
                return null;
            string who = string.IsNullOrWhiteSpace(user) ? "an unknown user" : user.Trim();

            if (!before.Any)
                return new LockoutLogEntry
                {
                    EventId = ScheduledEventId,
                    Title = "Lockout scheduled",
                    Message = "Lockout scheduled by " + who + " for " + When(after, culture) + ", " + Scope(after) + ": " + Reason(after)
                };

            if (!after.Any)
                return new LockoutLogEntry
                {
                    EventId = StoppedEventId,
                    Title = "Lockout stopped",
                    Message = "Lockout for " + When(before, culture) + ", " + Scope(before) + ", stopped by " + who
                        + ". Its reason was: " + Reason(before)
                };

            // Stop Maintenance answered No to "Do you want to cancel it?": this instance's lockout stopped, the lockout
            // for all instances (scheduled from another instance) kept.
            if (before.ThisInstance && before.AllInstances && !after.ThisInstance && after.AllInstances)
                return new LockoutLogEntry
                {
                    EventId = StoppedEventId,
                    Title = "Lockout stopped",
                    Message = "Lockout for " + When(before, culture) + ", this instance only, stopped by " + who
                        + "; the lockout for all instances is still scheduled. Its reason was: " + Reason(before)
                };

            return new LockoutLogEntry
            {
                EventId = ChangedEventId,
                Title = "Lockout changed",
                Message = "Lockout changed by " + who + ": was " + When(before, culture) + ", " + Scope(before) + ": " + Reason(before)
                    + "; now " + When(after, culture) + ", " + Scope(after) + ": " + Reason(after)
            };
        }

        /// <summary>
        /// The lockout's start: the user's time, then UTC (the time only when it is the same day), in the culture's short
        /// date and time patterns.
        /// </summary>
        public static string When(LockoutSnapshot lockout, CultureInfo culture)
        {
            culture = culture ?? CultureInfo.CurrentCulture;
            if (lockout?.LocalTime == null && lockout?.UtcTime == null)
                return "no time";
            DateTime local = lockout.LocalTime ?? lockout.UtcTime.Value;
            string text = local.ToString("g", culture);
            if (lockout.UtcTime == null)
                return text;
            DateTime utc = lockout.UtcTime.Value;
            return text + " (" + utc.ToString(utc.Date == local.Date ? "t" : "g", culture) + " UTC)";
        }

        /// <summary>Which lockouts: this instance, all instances, or both.</summary>
        public static string Scope(LockoutSnapshot lockout)
        {
            if (lockout == null || !lockout.Any)
                return "no lockout";
            if (lockout.ThisInstance && lockout.AllInstances)
                return "this instance and all instances";
            return lockout.ThisInstance ? "this instance only" : "all instances";
        }

        private static string Reason(LockoutSnapshot lockout)
        {
            return string.IsNullOrWhiteSpace(lockout.Reason) ? "(no reason)" : lockout.Reason.Trim();
        }

        private static bool Same(LockoutSnapshot a, LockoutSnapshot b)
        {
            if (!a.Any && !b.Any)
                return true;
            return a.ThisInstance == b.ThisInstance && a.AllInstances == b.AllInstances
                && a.UtcTime == b.UtcTime && string.Equals(a.Reason, b.Reason, StringComparison.Ordinal);
        }
    }
}
