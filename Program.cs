using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace KeyStereo
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    internal sealed class MainForm : Form
    {
        private readonly KeyboardMonitor keyboard;
        private readonly ComboBox profile;
        private readonly TrackBar volume;
        private readonly TrackBar stereo;
        private readonly CheckBox enabled;
        private readonly Label status;
        private SoundEngine sound;
        private volatile bool soundEnabled = true;
        private volatile int profileIndex = 0, volumePercent = 42, stereoPercent = 48;

        public MainForm()
        {
            Text = "Keystereo";
            ClientSize = new Size(470, 420);
            MinimumSize = new Size(430, 390);
            BackColor = Color.FromArgb(19, 22, 29);
            ForeColor = Color.FromArgb(237, 241, 247);
            Font = new Font("Segoe UI", 10F);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;

            var title = new Label { Text = "KEYSTEREO", Font = new Font("Segoe UI Semibold", 22F), ForeColor = Color.White, Location = new Point(28, 23), AutoSize = true };
            var subtitle = new Label { Text = "Mechanical feel for the keyboard you already own.", ForeColor = Color.FromArgb(157, 168, 184), Location = new Point(30, 61), AutoSize = true };
            Controls.Add(title);
            Controls.Add(subtitle);

            enabled = new CheckBox { Text = "Keyboard sounds are on", Checked = true, AutoSize = true, Location = new Point(31, 112), Font = new Font("Segoe UI Semibold", 11F), ForeColor = Color.FromArgb(160, 235, 198) };
            enabled.CheckedChanged += (s, e) => { soundEnabled = enabled.Checked; UpdateStatus(); };
            Controls.Add(enabled);

            AddCaption("SOUND PROFILE", 158);
            profile = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(30, 181), Size = new Size(408, 32), BackColor = Color.FromArgb(32, 37, 47), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            profile.Items.AddRange(new object[] { "Tactile · crisp bump", "Linear · smooth and low", "Soft · quiet office" });
            profile.SelectedIndex = 0;
            profile.SelectedIndexChanged += (s, e) => profileIndex = profile.SelectedIndex;
            Controls.Add(profile);

            AddCaption("VOLUME", 233);
            volume = CreateSlider(256, 0, 100, 42);
            volume.ValueChanged += (s, e) => volumePercent = volume.Value;
            Controls.Add(volume);
            AddCaption("STEREO SPREAD", 310);
            stereo = CreateSlider(333, 0, 100, 48);
            stereo.ValueChanged += (s, e) => stereoPercent = stereo.Value;
            Controls.Add(stereo);

            status = new Label { Location = new Point(30, 379), Size = new Size(410, 24), ForeColor = Color.FromArgb(157, 168, 184), Text = "Ready · audio stays on this device" };
            Controls.Add(status);

            try
            {
                sound = new SoundEngine();
                keyboard = new KeyboardMonitor();
                keyboard.KeyPressed += OnKeyPressed;
                keyboard.Start();
                status.Text = "Listening · no keystrokes are recorded";
                FormClosed += (s, e) => { keyboard.Dispose(); sound.Dispose(); };
            }
            catch (Exception ex)
            {
                status.Text = "Audio setup failed · " + ex.Message;
                status.ForeColor = Color.FromArgb(238, 150, 150);
            }
        }

        private TrackBar CreateSlider(int y, int min, int max, int value)
        {
            return new TrackBar { Location = new Point(25, y), Size = new Size(415, 43), Minimum = min, Maximum = max, Value = value, TickStyle = TickStyle.None, BackColor = BackColor };
        }

        private void AddCaption(string text, int y)
        {
            Controls.Add(new Label { Text = text, Location = new Point(31, y), AutoSize = true, ForeColor = Color.FromArgb(157, 168, 184), Font = new Font("Segoe UI Semibold", 8.5F) });
        }

        private void OnKeyPressed(int key)
        {
            if (soundEnabled && volumePercent > 0 && sound != null)
                sound.Play(key, profileIndex, volumePercent / 100.0, stereoPercent / 100.0);
        }

        private void UpdateStatus()
        {
            status.Text = enabled.Checked ? "Listening · no keystrokes are recorded" : "Paused · keyboard input passes through";
            status.ForeColor = enabled.Checked ? Color.FromArgb(157, 168, 184) : Color.FromArgb(237, 193, 130);
        }
    }

    // A non-blocking low-level hook. Keystrokes are observed, never suppressed or stored.
    internal sealed class KeyboardMonitor : IDisposable
    {
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int WM_SYSKEYUP = 0x0105;
        private readonly HookProc callback;
        private readonly HashSet<int> held = new HashSet<int>();
        private IntPtr hook;
        public event Action<int> KeyPressed;

        public KeyboardMonitor() { callback = HookCallback; }
        public void Start()
        {
            hook = SetWindowsHookEx(WH_KEYBOARD_LL, callback, GetModuleHandle(null), 0);
            if (hook == IntPtr.Zero) throw new InvalidOperationException("Windows could not start the keyboard listener.");
        }

        private IntPtr HookCallback(int code, IntPtr message, IntPtr data)
        {
            if (code >= 0)
            {
                int msg = message.ToInt32();
                var key = (KeyboardData)Marshal.PtrToStructure(data, typeof(KeyboardData));
                int vk = unchecked((int)key.VirtualKey);
                if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                {
                    if (held.Add(vk) && vk != 0x10 && vk != 0x11 && vk != 0x12 && vk != 0x5B && vk != 0x5C)
                    {
                        var handler = KeyPressed;
                        if (handler != null) handler(vk);
                    }
                }
                else if (msg == WM_KEYUP || msg == WM_SYSKEYUP) held.Remove(vk);
            }
            return CallNextHookEx(hook, code, message, data);
        }

        public void Dispose()
        {
            if (hook != IntPtr.Zero) { UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }
        }

        [StructLayout(LayoutKind.Sequential)] private struct KeyboardData { public uint VirtualKey, ScanCode, Flags, Time; public IntPtr ExtraInfo; }
        private delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int id, HookProc callback, IntPtr module, uint threadId);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto)] private static extern IntPtr GetModuleHandle(string name);
    }

    internal sealed class SoundEngine
    {
        private const int SampleRate = 44100;
        private const int Frames = 1323;
        private const int SlotCount = 32;
        private const uint WaveMapper = 0xffffffff;
        private const uint CallbackFunction = 0x00030000;
        private const uint WaveMessageDone = 0x03bd;
        private readonly object gate = new object();
        private readonly List<Voice> voices = new List<Voice>();
        private readonly Dictionary<IntPtr, Voice> byHeader = new Dictionary<IntPtr, Voice>();
        private readonly WaveOutProc callback;
        private readonly double[][] samples = new double[3][];
        private IntPtr output;
        private bool disposed;

        public SoundEngine()
        {
            callback = OnWaveOut;
            BuildSamples();
            var format = new WaveFormat { FormatTag = 1, Channels = 2, SamplesPerSecond = SampleRate, AverageBytesPerSecond = SampleRate * 4, BlockAlign = 4, BitsPerSample = 16, ExtraSize = 0 };
            int result = waveOutOpen(out output, WaveMapper, ref format, callback, IntPtr.Zero, CallbackFunction);
            if (result != 0) throw new InvalidOperationException("Windows could not open the selected audio output (" + result + ").");
            try
            {
                for (int i = 0; i < SlotCount; i++)
                {
                    var voice = new Voice { Data = Marshal.AllocHGlobal(Frames * 4), Pcm = new short[Frames * 2] };
                    voice.Header = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(WaveHeader)));
                    Marshal.StructureToPtr(new WaveHeader { Data = voice.Data, BufferLength = Frames * 4 }, voice.Header, false);
                    result = waveOutPrepareHeader(output, voice.Header, (uint)Marshal.SizeOf(typeof(WaveHeader)));
                    if (result != 0) throw new InvalidOperationException("Windows could not prepare an audio buffer (" + result + ").");
                    voices.Add(voice);
                    byHeader.Add(voice.Header, voice);
                }
            }
            catch { Dispose(); throw; }
        }

        public void Play(int key, int profile, double volume, double spread)
        {
            lock (gate)
            {
                if (disposed || output == IntPtr.Zero) return;
                Voice voice = null;
                for (int i = 0; i < voices.Count; i++)
                {
                    if (!voices[i].Busy) { voice = voices[i]; break; }
                }
                if (voice == null) return;
                double pan = KeyboardPan(key) * spread;
                double left = volume * 0.58 * Math.Sqrt((1.0 - pan) * 0.5);
                double right = volume * 0.58 * Math.Sqrt((1.0 + pan) * 0.5);
                double[] source = samples[Math.Max(0, Math.Min(2, profile))];
                for (int i = 0, frame = 0; i < Frames; i++, frame += 2)
                {
                    double sample = source[i];
                    voice.Pcm[frame] = (short)(sample * left * 32767.0);
                    voice.Pcm[frame + 1] = (short)(sample * right * 32767.0);
                }
                Marshal.Copy(voice.Pcm, 0, voice.Data, voice.Pcm.Length);
                voice.Busy = true;
                int result = waveOutWrite(output, voice.Header, (uint)Marshal.SizeOf(typeof(WaveHeader)));
                if (result != 0) voice.Busy = false;
            }
        }

        private void BuildSamples()
        {
            double[] tones = { 520, 390, 610 };
            double[] clicks = { 0.46, 0.32, 0.16 };
            double[] tails = { 60, 48, 100 };
            for (int p = 0; p < 3; p++)
            {
                samples[p] = new double[Frames];
                uint random = (uint)(0x9e3779b9u ^ (uint)(p * 7919 + 31));
                for (int i = 0; i < Frames; i++)
                {
                    double t = (double)i / SampleRate;
                    random ^= random << 13; random ^= random >> 17; random ^= random << 5;
                    double noise = ((random & 65535) / 32767.5 - 1) * Math.Exp(-t * 2400) * clicks[p];
                    double body = Math.Sin(2 * Math.PI * tones[p] * t) * Math.Exp(-t * tails[p]) * (1 - clicks[p] * 0.35);
                    samples[p][i] = Math.Max(-0.95, Math.Min(0.95, noise + body));
                }
            }
        }

        private static double KeyboardPan(int key)
        {
            double x;
            switch (key)
            {
                case 0x51: x = 0.3; break; case 0x57: x = 1.3; break; case 0x45: x = 2.3; break; case 0x52: x = 3.3; break; case 0x54: x = 4.3; break;
                case 0x59: x = 5.3; break; case 0x55: x = 6.3; break; case 0x49: x = 7.3; break; case 0x4f: x = 8.3; break; case 0x50: x = 9.3; break;
                case 0x41: x = 0.8; break; case 0x53: x = 1.8; break; case 0x44: x = 2.8; break; case 0x46: x = 3.8; break; case 0x47: x = 4.8; break;
                case 0x48: x = 5.8; break; case 0x4a: x = 6.8; break; case 0x4b: x = 7.8; break; case 0x4c: x = 8.8; break;
                case 0x5a: x = 1.5; break; case 0x58: x = 2.5; break; case 0x43: x = 3.5; break; case 0x56: x = 4.5; break;
                case 0x42: x = 5.5; break; case 0x4e: x = 6.5; break; case 0x4d: x = 7.5; break;
                case 0x30: x = 9.3; break; case 0x20: case 0x0d: case 0x08: x = 4.8; break;
                default: x = key >= 0x31 && key <= 0x39 ? key - 0x31 + 0.3 : 4.8; break;
            }
            return Math.Max(-1.0, Math.Min(1.0, (x / 9.6) * 2.0 - 1.0));
        }

        private void OnWaveOut(IntPtr device, uint message, IntPtr instance, IntPtr param1, IntPtr param2)
        {
            if (message != WaveMessageDone) return;
            lock (gate)
            {
                Voice voice;
                if (byHeader.TryGetValue(param1, out voice)) voice.Busy = false;
                System.Threading.Monitor.PulseAll(gate);
            }
        }

        public void Dispose()
        {
            IntPtr closingOutput;
            lock (gate)
            {
                if (disposed) return;
                disposed = true;
                closingOutput = output;
            }
            if (closingOutput != IntPtr.Zero) waveOutReset(closingOutput);
            lock (gate)
            {
                bool busy = true;
                while (busy)
                {
                    busy = false;
                    foreach (Voice voice in voices) if (voice.Busy) { busy = true; break; }
                    if (busy) System.Threading.Monitor.Wait(gate, 100);
                }
                foreach (Voice voice in voices)
                {
                    waveOutUnprepareHeader(closingOutput, voice.Header, (uint)Marshal.SizeOf(typeof(WaveHeader)));
                    Marshal.FreeHGlobal(voice.Header); Marshal.FreeHGlobal(voice.Data);
                }
                voices.Clear(); byHeader.Clear();
                if (closingOutput != IntPtr.Zero) { waveOutClose(closingOutput); output = IntPtr.Zero; }
            }
        }

        private sealed class Voice { public IntPtr Data, Header; public short[] Pcm; public bool Busy; }
        [StructLayout(LayoutKind.Sequential, Pack = 2)] private struct WaveFormat { public ushort FormatTag, Channels; public uint SamplesPerSecond, AverageBytesPerSecond; public ushort BlockAlign, BitsPerSample, ExtraSize; }
        [StructLayout(LayoutKind.Sequential)] private struct WaveHeader { public IntPtr Data; public uint BufferLength, BytesRecorded; public IntPtr User; public uint Flags, Loops; public IntPtr Next, Reserved; }
        private delegate void WaveOutProc(IntPtr device, uint message, IntPtr instance, IntPtr param1, IntPtr param2);
        [DllImport("winmm.dll")] private static extern int waveOutOpen(out IntPtr device, uint mapper, ref WaveFormat format, WaveOutProc callback, IntPtr instance, uint flags);
        [DllImport("winmm.dll")] private static extern int waveOutPrepareHeader(IntPtr device, IntPtr header, uint size);
        [DllImport("winmm.dll")] private static extern int waveOutWrite(IntPtr device, IntPtr header, uint size);
        [DllImport("winmm.dll")] private static extern int waveOutUnprepareHeader(IntPtr device, IntPtr header, uint size);
        [DllImport("winmm.dll")] private static extern int waveOutReset(IntPtr device);
        [DllImport("winmm.dll")] private static extern int waveOutClose(IntPtr device);
    }
}

