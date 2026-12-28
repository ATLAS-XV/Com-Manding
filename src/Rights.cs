// With which rights this runs.
using System;
using System.Runtime.InteropServices;

namespace ComManding
{
    static class Rights
    {
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
        [DllImport("advapi32.dll")] static extern bool GetTokenInformation(IntPtr token, int what, out int value, int size, out int needed);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

        /// <summary>1 ordinary, 2 started with "Run as administrator", 3 the everyday half of an administrator.</summary>
        public static int Elevation()
        {
            IntPtr t;
            if (!OpenProcessToken(GetCurrentProcess(), 8, out t)) return 1;
            int v, n;
            try { return GetTokenInformation(t, 18, out v, 4, out n) ? v : 1; }
            finally { CloseHandle(t); }
        }
    }
}
