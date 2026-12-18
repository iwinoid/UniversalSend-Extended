// Minimal System.Threading.ThreadPool shim for the legacy UWP 15063 (.NET Native 1.7) closure.
// System.Net.Security 4.3.2's Windows SslStream implementation references
// [System.Threading.ThreadPool]System.Threading.WaitCallback + ThreadPool.QueueUserWorkItem, but the
// legacy UWP profile only forwards WaitCallback to System.Private.PortableThunks (not in the closure).
// This assembly is given the same identity as the netstandard1.3 reference (4.0.10.0, ECMA public key)
// and implements the two members using Task.Factory.StartNew.
using System;
using System.Reflection;
using System.Threading.Tasks;

[assembly: AssemblyVersion("4.0.10.0")]
[assembly: AssemblyFileVersion("4.0.10.0")]

namespace System.Threading
{
    public delegate void WaitCallback(object state);

    public static class ThreadPool
    {
        public static bool QueueUserWorkItem(WaitCallback callBack)
        {
            return QueueUserWorkItem(callBack, null);
        }

        public static bool QueueUserWorkItem(WaitCallback callBack, object state)
        {
            if (callBack == null)
            {
                throw new ArgumentNullException("callBack");
            }
            Task.Factory.StartNew(delegate { callBack(state); });
            return true;
        }
    }
}
