using System;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;

namespace MidnightManager
{
    /// <summary>
    /// While nags are locked, the process's own access list denies everyone the right to end or suspend it, so a tool without
    /// admin rights gets "Access is denied". The debug privilege skips the access list, and on an admin account Task Manager
    /// always has it, because Windows elevates Task Manager there without a prompt. RestartTask brings the app back after
    /// such a kill, and MainForm charges the kill at that start.
    /// </summary>
    static class KillGuard
    {
        const int DaclInformation = 4, Terminate = 0x0001, SuspendResume = 0x0800;

        static readonly byte[] normal = Read();
        static readonly byte[] guarded = Guard(normal);

        public static void Set(bool on) => SetKernelObjectSecurity(GetCurrentProcess(), DaclInformation, on ? guarded : normal);

        static byte[] Read()
        {
            GetKernelObjectSecurity(GetCurrentProcess(), DaclInformation, null, 0, out int length);
            var descriptor = new byte[length];
            GetKernelObjectSecurity(GetCurrentProcess(), DaclInformation, descriptor, length, out length);
            return descriptor;
        }

        static byte[] Guard(byte[] descriptor)
        {
            var security = new RawSecurityDescriptor(descriptor, 0);
            // First, because Windows grants a right at the first entry that allows it and never reads a later deny.
            security.DiscretionaryAcl.InsertAce(0, new CommonAce(AceFlags.None, AceQualifier.AccessDenied, Terminate | SuspendResume,
                new SecurityIdentifier(WellKnownSidType.WorldSid, null), false, null));
            var result = new byte[security.BinaryLength];
            security.GetBinaryForm(result, 0);
            return result;
        }

        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("advapi32.dll")] static extern bool GetKernelObjectSecurity(IntPtr handle, int information, byte[] descriptor, int length, out int needed);
        [DllImport("advapi32.dll")] static extern bool SetKernelObjectSecurity(IntPtr handle, int information, byte[] descriptor);
    }
}
