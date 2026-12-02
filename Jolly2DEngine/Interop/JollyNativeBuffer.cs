using System;
using System.Runtime.InteropServices;

namespace Jolly2DEngine.Interop
{
    /// <summary>Owns zero-initialised unmanaged storage. Synchronisation of contents is the caller's responsibility.</summary>
    public sealed unsafe class JollyNativeBuffer<T> : SafeHandle where T : unmanaged
    {
        public int Length { get; }
        public nuint ByteLength { get; }
        public override bool IsInvalid => handle == IntPtr.Zero;

        public JollyNativeBuffer(int length) : base(IntPtr.Zero, true)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);
            Length = length;
            ByteLength = checked((nuint)length * (nuint)sizeof(T));
            SetHandle((IntPtr)NativeMemory.AllocZeroed(ByteLength));
        }

        /// <summary>Keep the allocation alive throughout a synchronous native or managed operation.</summary>
        public void Access(JollyNativeBufferAction<T> action)
        {
            ArgumentNullException.ThrowIfNull(action);
            bool acquired = false;
            try
            {
                DangerousAddRef(ref acquired);
                action((T*)DangerousGetHandle(), Length);
            }
            finally
            {
                if (acquired)
                {
                    DangerousRelease();
                }
            }
        }

        public JollyNativeBufferLease<T> AcquireLease()
        {
            return new JollyNativeBufferLease<T>(this);
        }

        protected override bool ReleaseHandle()
        {
            NativeMemory.Free((void*)handle);
            return true;
        }
    }

    public unsafe delegate void JollyNativeBufferAction<T>(T* pointer, int length) where T : unmanaged;
}
