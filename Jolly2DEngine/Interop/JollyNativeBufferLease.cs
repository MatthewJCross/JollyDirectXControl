using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Jolly2DEngine.Interop
{
    /// <summary>Retains a native buffer until the consumer has stopped using its pointer.</summary>
    public sealed unsafe class JollyNativeBufferLease<T> : SafeHandle where T : unmanaged
    {
        private JollyNativeBuffer<T>? _owner;
        public int Length { get; }
        public override bool IsInvalid => handle == IntPtr.Zero;
        internal JollyNativeBufferLease(JollyNativeBuffer<T> owner) : base(IntPtr.Zero, true)
        {
            bool acquired = false;
            try
            {
                owner.DangerousAddRef(ref acquired);
                Length = owner.Length;
                _owner = owner;
                SetHandle(owner.DangerousGetHandle());
            }
            catch
            {
                if (acquired)
                {
                    owner.DangerousRelease();
                }
                throw;
            }
        }
        // Consumer must stop native work before disposing the lease.
        public T* Pointer
        {
            get
            {
                ObjectDisposedException.ThrowIf(IsClosed, this);
                return (T*)handle;
            }
        }
        protected override bool ReleaseHandle()
        {
            Interlocked.Exchange(ref _owner, null)?.DangerousRelease();
            return true;
        }
    }
}
