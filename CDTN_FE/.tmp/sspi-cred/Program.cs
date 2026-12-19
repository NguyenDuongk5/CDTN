using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Principal;

[StructLayout(LayoutKind.Sequential)]
struct CredHandle
{
    public IntPtr Lower;
    public IntPtr Upper;
}

static class Native
{
    [DllImport("secur32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern int AcquireCredentialsHandleW(
        string? principal,
        string package,
        int credentialUse,
        IntPtr logonId,
        IntPtr authData,
        IntPtr getKeyFn,
        IntPtr getKeyArg,
        out CredHandle credential,
        out long expiry);

    [DllImport("secur32.dll", SetLastError = true)]
    public static extern int FreeCredentialsHandle(ref CredHandle credential);
}

static class Runner
{
    // UNISP_NAME is the Windows macro whose runtime value is this package name.
    const string unisp = "Microsoft Unified Security Protocol Provider";
    const int SecpkgCredOutbound = 2;
    const int SecEOk = 0;

    static void TryAcquire(string label, IntPtr authData)
    {
        var status = Native.AcquireCredentialsHandleW(null, unisp, SecpkgCredOutbound, IntPtr.Zero, authData, IntPtr.Zero, IntPtr.Zero, out var handle, out var expiry);
        Console.WriteLine($"TEST={label};SECURITY_STATUS=0x{status:X8};HRESULT=0x{status:X8};HANDLE_NONZERO={(handle.Lower != IntPtr.Zero || handle.Upper != IntPtr.Zero)};LAST_ERROR={Marshal.GetLastWin32Error()}");
        if (status == SecEOk)
        {
            var freeStatus = Native.FreeCredentialsHandle(ref handle);
            Console.WriteLine($"TEST={label};FREE_STATUS=0x{freeStatus:X8}");
        }
    }

    public static void Main()
    {
        Console.WriteLine($"ARCH={RuntimeInformation.ProcessArchitecture};OS={RuntimeInformation.OSDescription};FRAMEWORK={RuntimeInformation.FrameworkDescription}");
        Console.WriteLine($"IDENTITY={WindowsIdentity.GetCurrent().Name}");
        TryAcquire("NULL_AUTH_DATA", IntPtr.Zero);
    }
}
