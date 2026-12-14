using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Extensions.Logging;
using PX.Data;
using PX.Data.Maintenance;
using PX.SM;

namespace AcumaticaLockoutLog
{
    /// <summary>
    /// Apply Updates (SM203510). Schedule Maintenance and Stop Maintenance are Acumatica's own; this wraps them, reads
    /// the lockout before and after, and when it changed writes one System Event (Source System, Level Warning) naming
    /// the user, and the same line to the trace. Acumatica does not record who scheduled or stopped a lockout.
    /// The logging never stops or changes the lockout.
    /// </summary>
    public class UpdateMaintLockoutLogExt : PXGraphExtension<UpdateMaint>
    {
        public static bool IsActive() => true;

        // Acumatica's documented logger for custom code (Customization Guide, "To Write to the Trace Log from the Code"),
        // which feeds the same Serilog pipeline as System Events.
        [InjectDependency]
        internal ILoggerFactory LoggerFactory { get; set; }

        // The signed-in user (PXAccess.GetUserName is obsolete in 2026 R1).
        [InjectDependency]
        internal ICurrentUserInformationProvider CurrentUser { get; set; }

        // The same button settings as Apply Updates (2026 R1), so the buttons look and are secured as before.
        public PXAction<PX.SM.Version> ScheduleLockoutCommand;

        [PXButton(Tooltip = "Schedule the lockout.", Category = "Actions", DisplayOnMainToolbar = true)]
        [PXUIField(DisplayName = "Schedule Maintenance", MapEnableRights = PXCacheRights.Delete, MapViewRights = PXCacheRights.Delete)]
        protected virtual IEnumerable scheduleLockoutCommand(PXAdapter adapter)
        {
            LockoutSnapshot before = ReadLockout();
            List<object> result = Run(Base.ScheduleLockoutCommand, adapter);
            Record(before, ReadLockout());
            return result;
        }

        public PXAction<PX.SM.Version> StopLockoutCommand;

        [PXButton(Tooltip = "Stop the lockout.", Category = "Actions", DisplayOnMainToolbar = true)]
        [PXUIField(DisplayName = "Stop Maintenance", MapEnableRights = PXCacheRights.Delete, MapViewRights = PXCacheRights.Delete)]
        protected virtual IEnumerable stopLockoutCommand(PXAdapter adapter)
        {
            LockoutSnapshot before = ReadLockout();
            List<object> result = Run(Base.StopLockoutCommand, adapter);
            Record(before, ReadLockout());
            return result;
        }

        // Runs the stock action to the end before the lockout is read again. A question (Schedule Maintenance's dialog,
        // Stop Maintenance's "Do you want to cancel it?") leaves by an exception here, so nothing is read or logged until
        // the answer brings the action back.
        private static List<object> Run(PXAction action, PXAdapter adapter)
        {
            var result = new List<object>();
            foreach (object item in action.Press(adapter))
                result.Add(item);
            return result;
        }

        internal static LockoutSnapshot ReadLockout()
        {
            PXSiteLockout.LockoutType type = PXSiteLockout.GetLockoutType(needRefresh: true);
            return new LockoutSnapshot
            {
                ThisInstance = (type & PXSiteLockout.LockoutType.Instance) != 0,
                AllInstances = (type & PXSiteLockout.LockoutType.Global) != 0,
                LocalTime = PXSiteLockout.DateTime,
                UtcTime = PXSiteLockout.DateTimeUtc,
                Reason = PXSiteLockout.Message
            };
        }

        private void Record(LockoutSnapshot before, LockoutSnapshot after)
        {
            // Acumatica sets the request's culture from the user's locale, so the message's dates follow it.
            LockoutLogEntry entry = LockoutLogMessages.Describe(before, after, CurrentUser?.GetUserName(), CultureInfo.CurrentCulture);
            if (entry == null)
                return;

            PXTrace.WriteWarning(LockoutLogMessages.TracePrefix + entry.Title + " | " + entry.Message);
            try
            {
                ILogger logger = LoggerFactory?.CreateLogger(LockoutLogMessages.Source);
                if (logger == null)
                {
                    PXTrace.WriteWarning(LockoutLogMessages.TracePrefix + "System Events not written: no logger was provided.");
                    return;
                }
                // The properties System Events needs: SystemEvent marks the entry, EventID names it (shown in the Event
                // column as it is, so the IDs are plain words), SourceContext is the category given above. The user and
                // screen are added by Acumatica.
                var properties = new Dictionary<string, object>
                {
                    ["SystemEvent"] = true,
                    ["EventID"] = entry.EventId,
                };
                using (logger.BeginScope(properties))
                {
                    // ":l" writes the text as it is (without it the Message column is in double quotes). The message
                    // stays a property, not the template, so braces in a reason are kept as typed.
                    logger.LogWarning("{CustomMessage:l}", entry.Message);
                }
            }
            catch (Exception error)
            {
                PXTrace.WriteError(LockoutLogMessages.TracePrefix + "System Events not written: " + error.Message);
            }
        }
    }
}
