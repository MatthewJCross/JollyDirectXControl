using System;
using System.Runtime.InteropServices;

namespace Jolly2DEngine.Interop
{
    /// <summary>Owns a native module; use exports only within a synchronous AccessExport callback.</summary>
    public sealed class JollyNativeLibrary : SafeHandle
    {
        public override bool IsInvalid => handle == IntPtr.Zero;

        public JollyNativeLibrary(string absolutePath) : base(IntPtr.Zero, true)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(absolutePath);
            if (!System.IO.Path.IsPathFullyQualified(absolutePath))
            {
                throw new ArgumentException("An absolute library path is required.", nameof(absolutePath));
            }
            SetHandle(NativeLibrary.Load(absolutePath));
        }

        public void AccessExport<T>(string name, Action<T> action) where T : Delegate
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ArgumentNullException.ThrowIfNull(action);
            bool acquired = false;
            try
            {
                DangerousAddRef(ref acquired);
                IntPtr address = NativeLibrary.GetExport(DangerousGetHandle(), name);
                T function = Marshal.GetDelegateForFunctionPointer<T>(address);
                action(function);
            }
            finally
            {
                if (acquired)
                {
                    DangerousRelease();
                }
            }
        }

        protected override bool ReleaseHandle()
        {
            NativeLibrary.Free(handle);
            return true;
        }
    }
}
