using System;
using System.Runtime.InteropServices;

namespace Kombos.Services.Lab
{
    // Linux statx has a fixed 256-byte UAPI structure on x64 and arm64.
    // Reject special files and symlinks before opening. Not a sandbox
    // against concurrent filesystem replacement.
    internal static class LinuxFileType
    {
        [StructLayout(LayoutKind.Explicit, Size=256)]
        private struct Statx
        {
            [FieldOffset(0)] public uint Mask;
            [FieldOffset(28)] public ushort Mode;
        }
        [DllImport("libc", EntryPoint="statx", SetLastError=true)]
        private static extern int Stat(int dirfd,[MarshalAs(UnmanagedType.LPUTF8Str)] string path,int flags,uint mask,out Statx result);
        public static bool IsRegular(string path)
        {
            if(!OperatingSystem.IsLinux())return true;
            try
            {
                return Stat(-100,path,0x100,1,out var value)==0 &&
                    (value.Mask&1)!=0 && (value.Mode&0xF000)==0x8000;
            }
            catch(EntryPointNotFoundException){return false;}
            catch(DllNotFoundException){return false;}
        }
    }
}
