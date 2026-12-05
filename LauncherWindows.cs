// SPDX-License-Identifier: LicenseRef-ChatGPT-WALH-NC-1.0
// Copyright (c) 2026 imBlanker
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace ChatGPTLaunchHelper {
    public static class WindowsShell {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern uint GetFinalPathNameByHandle(SafeFileHandle handle, StringBuilder path, uint size, uint flags);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern void SHChangeNotify(uint eventId, uint flags, string item1, IntPtr item2);

        // Resolve every junction component, not just a link on the package root.
        public static string PhysicalPath(string path) {
            using (var handle = CreateFile(path, 0, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero)) {
                if (handle.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
                var buffer = new StringBuilder(512);
                uint size = GetFinalPathNameByHandle(handle, buffer, (uint)buffer.Capacity, 0);
                if (size == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
                if (size >= buffer.Capacity) {
                    buffer = new StringBuilder((int)size + 1);
                    size = GetFinalPathNameByHandle(handle, buffer, (uint)buffer.Capacity, 0);
                    if (size == 0 || size >= buffer.Capacity) throw new Win32Exception(Marshal.GetLastWin32Error());
                }
                string result = buffer.ToString();
                if (result.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase)) return @"\\" + result.Substring(8);
                return result.StartsWith(@"\\?\", StringComparison.Ordinal) ? result.Substring(4) : result;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PropertyKey {
            public Guid Format; public uint Id;
            public PropertyKey(uint id) { Format = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"); Id = id; }
        }
        [StructLayout(LayoutKind.Sequential)]
        struct PropVariant {
            public ushort Type, Reserved1, Reserved2, Reserved3;
            public IntPtr Pointer, Reserved4;
        }
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPropertyStore {
            void GetCount(out uint count);
            void GetAt(uint index, out PropertyKey key);
            void GetValue(ref PropertyKey key, out PropVariant value);
            void SetValue(ref PropertyKey key, ref PropVariant value);
            void Commit();
        }
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        class ShellLink { }

        public static void SetShortcutAppId(string path, string appId) {
            object link = new ShellLink();
            try {
                var file = (IPersistFile)link;
                file.Load(path, 2);
                var store = (IPropertyStore)link;
                var key = new PropertyKey(5);
                var value = String.IsNullOrEmpty(appId) ? new PropVariant() :
                    new PropVariant { Type = 31, Pointer = Marshal.StringToCoTaskMemUni(appId) };
                try { store.SetValue(ref key, ref value); store.Commit(); file.Save(path, true); }
                finally { Marshal.FreeCoTaskMem(value.Pointer); }
            } finally { Marshal.FinalReleaseComObject(link); }
            RefreshShortcut(path);
        }
        public static void RefreshShortcut(string path) { SHChangeNotify(0x2000, 0x1005, path, IntPtr.Zero); }
    }
}
