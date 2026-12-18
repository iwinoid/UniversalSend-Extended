using System;
using Windows.ApplicationModel.DataTransfer.ShareTarget;

namespace UniversalSend
{
    internal static class ShareOperationSession
    {
        private static readonly object Gate = new object();
        private static ShareOperation _operation;

        public static bool IsActive
        {
            get
            {
                lock (Gate)
                    return _operation != null;
            }
        }

        public static void Begin(ShareOperation operation)
        {
            if (operation == null)
                return;
            lock (Gate)
                _operation = operation;
            try { operation.ReportStarted(); } catch { }
        }

        public static void DataRetrieved()
        {
            ShareOperation operation;
            lock (Gate)
                operation = _operation;
            if (operation == null)
                return;
            try { operation.ReportDataRetrieved(); } catch { }
        }

        public static void Complete()
        {
            Finish(true, null);
        }

        public static void Cancel()
        {
            Finish(false, null);
        }

        public static void Fail(string message)
        {
            Finish(false, message ?? "");
        }

        private static void Finish(bool completed, string error)
        {
            ShareOperation operation;
            lock (Gate)
            {
                operation = _operation;
                _operation = null;
            }
            if (operation == null)
                return;
            try
            {
                if (completed || string.IsNullOrEmpty(error))
                    operation.ReportCompleted();
                else
                    operation.ReportError(error);
            }
            catch { }
        }
    }
}
