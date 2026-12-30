using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace Ripple
{
    // WASAPI shared-mode render endpoint, never a microphone. Only derived bands leave the worker.
    internal sealed class Loopback : IDisposable
    {
        private readonly object gate = new object();
        private Thread worker;
        private volatile bool requested;
        private AudioFrame latest;
        private long updated;
        private string status = "Off";
        internal string Status { get { lock (gate) return status; } }
        internal AudioFrame Current
        {
            get { lock (gate) return latest != null && Stopwatch.GetTimestamp() - updated < Stopwatch.Frequency / 2 ? latest : null; }
        }
        internal void SetActive(bool active)
        {
            lock (gate)
            {
                requested = active;
                if (!active) { latest = null; status = "Off"; return; }
                if (worker != null) return;
                status = "Connecting to default output";
                worker = new Thread(Run) { IsBackground = true, Name = "Ripple audio analysis" };
                worker.SetApartmentState(ApartmentState.MTA); worker.Start();
            }
        }
        private void Publish(AudioFrame frame, string message)
        {
            lock (gate) { if (!requested) return; latest = frame; updated = Stopwatch.GetTimestamp(); status = message; }
        }
        private void Run()
        {
            try
            {
                while (requested)
                {
                    try { Capture(); }
                    catch (Exception error) { Debug.WriteLine(error); Publish(null, "Output unavailable - procedural fallback"); }
                    for (int i = 0; requested && i < 20; i++) Thread.Sleep(100);
                }
            }
            finally { lock (gate) worker = null; }
        }
        public void Dispose()
        {
            SetActive(false); Thread running; lock (gate) running = worker;
            if (running != null) running.Join(500);
        }
        private static void Check(int result) { if (result < 0) Marshal.ThrowExceptionForHR(result); }
        private static void Release(object value) { if (value != null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value); }
        private void Capture()
        {
            IMMDeviceEnumerator enumerator = null; IMMDevice device = null;
            IAudioClient client = null; IAudioCaptureClient capture = null;
            IntPtr format = IntPtr.Zero; bool started = false;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                Check(enumerator.GetDefaultAudioEndpoint(0, 1, out device));
                string deviceId; Check(device.GetId(out deviceId));
                Guid iid = typeof(IAudioClient).GUID; object service;
                Check(device.Activate(ref iid, 23, IntPtr.Zero, out service));
                client = (IAudioClient)service;
                Check(client.GetMixFormat(out format));
                int tag = (ushort)Marshal.ReadInt16(format, 0), channels = (ushort)Marshal.ReadInt16(format, 2);
                int rate = Marshal.ReadInt32(format, 4), block = (ushort)Marshal.ReadInt16(format, 12), bits = (ushort)Marshal.ReadInt16(format, 14);
                if (tag == 65534 && (ushort)Marshal.ReadInt16(format, 16) >= 22)
                {
                    Guid subformat = (Guid)Marshal.PtrToStructure(IntPtr.Add(format, 24), typeof(Guid));
                    tag = subformat == new Guid("00000003-0000-0010-8000-00aa00389b71") ? 3 :
                        subformat == new Guid("00000001-0000-0010-8000-00aa00389b71") ? 1 : 0;
                }
                int bytesPerSample = bits / 8;
                if (channels < 1 || channels > 32 || rate < 8000 || rate > 384000 || block != channels * bytesPerSample ||
                    !(tag == 3 && bits == 32 || tag == 1 && (bits == 16 || bits == 24 || bits == 32)))
                    throw new NotSupportedException("Unsupported output mix format");
                Check(client.Initialize(0, 0x00020000, 1000000, 0, format, IntPtr.Zero));
                iid = typeof(IAudioCaptureClient).GUID;
                Check(client.GetService(ref iid, out service)); capture = (IAudioCaptureClient)service;
                Check(client.Start()); started = true;
                var analyzer = new AudioAnalyzer(); byte[] bytes = new byte[0];
                var clock = Stopwatch.StartNew(); long lastAnalysis = -100, lastPacket = 0, lastDeviceCheck = 0;
                while (requested)
                {
                    uint packet; Check(capture.GetNextPacketSize(out packet));
                    while (packet != 0 && requested)
                    {
                        IntPtr data; uint frames, flags; ulong devicePosition, timestamp;
                        Check(capture.GetBuffer(out data, out frames, out flags, out devicePosition, out timestamp));
                        try
                        {
                            int count = checked((int)frames * block);
                            if (count > 8388608) throw new InvalidOperationException("Unexpected audio packet size");
                            bool silent = (flags & 2) != 0;
                            if (!silent)
                            {
                                if (bytes.Length < count) bytes = new byte[count];
                                Marshal.Copy(data, bytes, 0, count);
                            }
                            for (int frame = 0; frame < (int)frames; frame++)
                            {
                                double value = 0;
                                if (!silent)
                                {
                                    for (int ch = 0; ch < channels; ch++) value += Sample(bytes, frame * block + ch * bytesPerSample, tag, bits);
                                    value /= channels;
                                }
                                analyzer.Add(value);
                            }
                            if (!silent) Array.Clear(bytes, 0, count);
                            lastPacket = clock.ElapsedMilliseconds;
                        }
                        finally { Check(capture.ReleaseBuffer(frames)); }
                        Check(capture.GetNextPacketSize(out packet));
                    }
                    long now = clock.ElapsedMilliseconds;
                    if (now - lastAnalysis >= 40)
                    {
                        Publish(now - lastPacket > 150 ? AudioFrame.Silent : analyzer.Analyze(rate), "Live: default system output");
                        lastAnalysis = now;
                    }
                    if (now - lastDeviceCheck >= 2000)
                    {
                        IMMDevice current = null;
                        try { Check(enumerator.GetDefaultAudioEndpoint(0, 1, out current)); string id; Check(current.GetId(out id)); if (id != deviceId) return; }
                        finally { Release(current); }
                        lastDeviceCheck = now;
                    }
                    Thread.Sleep(15);
                }
            }
            finally
            {
                if (started) client.Stop();
                Release(capture); Release(client); Release(device); Release(enumerator);
                if (format != IntPtr.Zero) Marshal.FreeCoTaskMem(format);
            }
        }
        private static double Sample(byte[] bytes, int offset, int tag, int bits)
        {
            if (tag == 3) return BitConverter.ToSingle(bytes, offset);
            if (bits == 16) return BitConverter.ToInt16(bytes, offset) / 32768.0;
            if (bits == 32) return BitConverter.ToInt32(bytes, offset) / 2147483648.0;
            int value = bytes[offset] | bytes[offset + 1] << 8 | bytes[offset + 2] << 16;
            if ((value & 0x800000) != 0) value |= unchecked((int)0xff000000);
            return value / 8388608.0;
        }
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] private class MMDeviceEnumerator { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int flow, uint mask, out IntPtr devices);
            [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
            [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
            [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr callback);
            [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr callback);
        }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, uint clsctx, IntPtr activation, [MarshalAs(UnmanagedType.IUnknown)] out object service);
            [PreserveSig] int OpenPropertyStore(uint access, out IntPtr properties);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
            [PreserveSig] int GetState(out uint state);
        }
        [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioClient
        {
            [PreserveSig] int Initialize(int mode, uint flags, long duration, long periodicity, IntPtr format, IntPtr sessionGuid);
            [PreserveSig] int GetBufferSize(out uint frames);
            [PreserveSig] int GetStreamLatency(out long latency);
            [PreserveSig] int GetCurrentPadding(out uint frames);
            [PreserveSig] int IsFormatSupported(int mode, IntPtr format, out IntPtr closest);
            [PreserveSig] int GetMixFormat(out IntPtr format);
            [PreserveSig] int GetDevicePeriod(out long defaultPeriod, out long minimum);
            [PreserveSig] int Start();
            [PreserveSig] int Stop();
            [PreserveSig] int Reset();
            [PreserveSig] int SetEventHandle(IntPtr handle);
            [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
        }
        [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioCaptureClient
        {
            [PreserveSig] int GetBuffer(out IntPtr data, out uint frames, out uint flags, out ulong position, out ulong timestamp);
            [PreserveSig] int ReleaseBuffer(uint frames);
            [PreserveSig] int GetNextPacketSize(out uint frames);
        }
    }
}
