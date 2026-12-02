using System;
using System.Runtime.InteropServices;
using Jolly2DEngine.Interop;

namespace NativeInterop
{
    internal static unsafe class Program
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void Increment(IntPtr data, int length);

        private static void Main(string[] args)
        {
            var exchange = new Jolly2DEngine.Core.JollyTripleBuffer<int[]>(() => new int[16]);
            exchange.Publish(slot => Array.Fill(slot, 1));
            exchange.Publish(slot => Array.Fill(slot, 2));
            if (!exchange.TryConsume(slot =>
            {
                if (slot.Any(value => value != 2))
                {
                    throw new Exception("Latest-value exchange failed.");
                }
            }) || exchange.TryConsume(slot => { }))
            {
                throw new Exception("Exchange pending state failed.");
            }
            using var buffer = new JollyNativeBuffer<uint>(1024);
            buffer.Access((pointer, length) =>
            {
                var span = new Span<uint>(pointer, length);
                for (int i = 0; i < length; i++)
                {
                    if (span[i] != 0)
                    {
                        throw new Exception("Initialisation failed.");
                    }
                    span[i] = (uint)i;
                }
            });
            if (args.Length > 0)
            {
                using var library = new JollyNativeLibrary(args[0]);
                library.AccessExport<Increment>("jolly_increment", increment =>
                {
                    buffer.Access((pointer, length) => increment((IntPtr)pointer, length));
                });
                buffer.Access((pointer, length) =>
                {
                    for (int i = 0; i < length; i++)
                    {
                        if (pointer[i] != (uint)i + 1)
                        {
                            throw new Exception("Native write failed.");
                        }
                    }
                });
            }
            using (var lease = buffer.AcquireLease())
            {
                buffer.Dispose();
                lease.Pointer[0] = 42;
                if (lease.Pointer[0] != 42)
                {
                    throw new Exception("Lease failed to retain storage.");
                }
            }
            buffer.Dispose();
            try
            {
                buffer.Access((pointer, length) => { });
                throw new Exception("Disposed buffer was accessible.");
            }
            catch (ObjectDisposedException)
            {
                Console.WriteLine("Buffer checks passed.");
            }
        }
    }
}
