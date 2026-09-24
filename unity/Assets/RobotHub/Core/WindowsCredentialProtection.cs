using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace RobotHub
{
    // Native DPAPI avoids dependence on System.Security.ProtectedData, absent from this Unity API profile.
    internal static class WindowsCredentialProtection
    {
        [StructLayout(LayoutKind.Sequential)] struct Blob { public int length; public IntPtr data; }
        [DllImport("crypt32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool CryptProtectData(ref Blob input,string description,IntPtr entropy,IntPtr reserved,IntPtr prompt,int flags,out Blob output);
        [DllImport("crypt32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        static extern bool CryptUnprotectData(ref Blob input,IntPtr description,IntPtr entropy,IntPtr reserved,IntPtr prompt,int flags,out Blob output);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr memory);
        public static byte[] Protect(byte[] input) => Transform(input,true);
        public static byte[] Unprotect(byte[] input) => Transform(input,false);
        static byte[] Transform(byte[] bytes,bool encrypt)
        {
            if(Environment.OSVersion.Platform!=PlatformID.Win32NT) throw new PlatformNotSupportedException();
            var input=new Blob { length=bytes.Length,data=Marshal.AllocHGlobal(bytes.Length) };
            Blob output=default;
            try
            {
                Marshal.Copy(bytes,0,input.data,bytes.Length);
                // UI_FORBIDDEN=1; LOCAL_MACHINE is deliberately not set: protection uses CurrentUser.
                bool success=encrypt ? CryptProtectData(ref input,null,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,1,out output) :
                    CryptUnprotectData(ref input,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,1,out output);
                if(!success) throw new CryptographicException("Windows credential protection failed.");
                var result=new byte[output.length]; Marshal.Copy(output.data,result,0,result.Length); return result;
            }
            finally
            {
                for(int i=0;i<input.length;i++) Marshal.WriteByte(input.data,i,0);
                Marshal.FreeHGlobal(input.data);
                if(output.data!=IntPtr.Zero)
                {
                    for(int i=0;i<output.length;i++) Marshal.WriteByte(output.data,i,0);
                    LocalFree(output.data);
                }
            }
        }
    }
}
