using System;
using System.Threading.Tasks;
using Windows.Foundation;
using Windows.Storage.Streams;

namespace MusicPillWidget
{
    public static class WinRtExtensions
    {
        public static Task<T> AsTask<T>(this IAsyncOperation<T> operation)
        {
            var tcs = new TaskCompletionSource<T>();
            operation.Completed = new AsyncOperationCompletedHandler<T>((sender, status) =>
            {
                try
                {
                    if (status == AsyncStatus.Completed)
                    {
                        tcs.SetResult(sender.GetResults());
                    }
                    else
                    {
                        tcs.SetException(new InvalidOperationException("WinRT async operation failed: " + status));
                    }
                }
                catch (Exception ex)
                {
                    tcs.SetException(ex);
                }
            });
            return tcs.Task;
        }

        public static Task AsTask(this IAsyncAction action)
        {
            var tcs = new TaskCompletionSource<object>();
            action.Completed = new AsyncActionCompletedHandler((sender, status) =>
            {
                try
                {
                    if (status == AsyncStatus.Completed)
                    {
                        tcs.SetResult(null);
                    }
                    else
                    {
                        tcs.SetException(new InvalidOperationException("WinRT async action failed: " + status));
                    }
                }
                catch (Exception ex)
                {
                    tcs.SetException(ex);
                }
            });
            return tcs.Task;
        }

        public static async Task<byte[]> ReadAllBytesAsync(this IRandomAccessStream stream)
        {
            ulong size = stream.Size;
            if (size > int.MaxValue)
            {
                throw new InvalidOperationException("Artwork stream is too large.");
            }

            uint count = (uint)size;
            using (var input = stream.GetInputStreamAt(0))
            using (var reader = new DataReader(input))
            {
                if (count > 0)
                {
                    await reader.LoadAsync(count).AsTask();
                }

                var bytes = new byte[count];
                reader.ReadBytes(bytes);
                return bytes;
            }
        }
    }
}
