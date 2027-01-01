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
        private volatile int profileIndex = 0, volumePercent = 42, stereoPercent = 100;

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
            profile.Items.AddRange(new object[] { "Mechanical switch", "Gunshot pop", "Arcade blip", "Sci-fi laser", "Typewriter", "Cartoon spring" });
            profile.SelectedIndex = 0;
            profile.SelectedIndexChanged += (s, e) => profileIndex = profile.SelectedIndex;
            Controls.Add(profile);

            AddCaption("VOLUME", 233);
            volume = CreateSlider(256, 0, 100, 42);
            volume.ValueChanged += (s, e) => volumePercent = volume.Value;
            Controls.Add(volume);
            AddCaption("STEREO SPREAD", 310);
            stereo = CreateSlider(333, 0, 100, 100);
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

        private void OnKeyPressed(int key, int scanCode, bool extended)
        {
            if (soundEnabled && volumePercent > 0 && sound != null)
                sound.Play(key, scanCode, extended, profileIndex, volumePercent / 100.0, stereoPercent / 100.0);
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
        public event Action<int, int, bool> KeyPressed;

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
                int physicalId = (vk << 10) | (unchecked((int)key.ScanCode) << 1) | ((key.Flags & 0x01) != 0 ? 1 : 0);
                if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                {
                    if (held.Add(physicalId))
                    {
                        var handler = KeyPressed;
                        if (handler != null) handler(vk, unchecked((int)key.ScanCode), (key.Flags & 0x01) != 0);
                    }
                }
                else if (msg == WM_KEYUP || msg == WM_SYSKEYUP) held.Remove(physicalId);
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
        private const int Frames = 2205;
        private const int SlotCount = 3;
        private const uint WaveMapper = 0xffffffff;
        private const uint CallbackFunction = 0x00030000;
        private const uint WaveMessageDone = 0x03bd;
        private static readonly int[][] PhysicalKeyRows =
        {
            new int[] { 0x29, 0x02, 0x03, 0x04, 0x05, 0x06, 0x07, 0x08, 0x09, 0x0a, 0x0b, 0x0c, 0x0d },
            new int[] { 0x10, 0x11, 0x12, 0x13, 0x14, 0x15, 0x16, 0x17, 0x18, 0x19, 0x1a, 0x1b, 0x2b },
            new int[] { 0x1e, 0x1f, 0x20, 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28 },
            new int[] { 0x56, 0x2c, 0x2d, 0x2e, 0x2f, 0x30, 0x31, 0x32, 0x33, 0x34, 0x35 }
        };
        private readonly object gate = new object();
        private readonly List<Voice> voices = new List<Voice>();
        private readonly Dictionary<IntPtr, Voice> byHeader = new Dictionary<IntPtr, Voice>();
        private readonly WaveOutProc callback;
        private readonly double[][] samples = new double[18][];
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

        public void Play(int key, int scanCode, bool extended, int profile, double volume, double spread)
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
                double pan = KeyboardPan(scanCode, extended) * spread;
                double left = volume * 0.58 * Math.Sqrt((1.0 - pan) * 0.5);
                double right = volume * 0.58 * Math.Sqrt((1.0 + pan) * 0.5);
                int variant = (key & 0x7fffffff) % 3;
                double[] source = samples[Math.Max(0, Math.Min(5, profile)) * 3 + variant];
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
            double[] pitchScale = { 0.98, 1.00, 1.025 };
            for (int p = 0; p < 6; p++)
            for (int variant = 0; variant < 3; variant++)
            {
                int index = p * 3 + variant;
                samples[index] = new double[Frames];
                uint random = (uint)(0x9e3779b9u ^ (uint)(p * 7919 + variant * 313 + 31));
                double scale = pitchScale[variant];
                for (int i = 0; i < Frames; i++)
                {
                    double t = (double)i / SampleRate;
                    random ^= random << 13; random ^= random >> 17; random ^= random << 5;
                    double rawNoise = (random & 65535) / 32767.5 - 1;
                    double noise, body;
                    switch (p)
                    {
                        case 0: // dry mechanical switch and spring return
                            noise = rawNoise * Math.Exp(-t * 2100) * 0.52;
                            body = Math.Sin(2 * Math.PI * 710 * scale * t) * Math.Exp(-t * 72) * 0.38;
                            body += Math.Sin(2 * Math.PI * 1380 * scale * t) * Math.Exp(-t * 105) * 0.12;
                            break;
                        case 1: // original sharp pop with a compact low thump
                            noise = rawNoise * Math.Exp(-t * 72) * 0.92;
                            body = Math.Sin(2 * Math.PI * 112 * scale * t) * Math.Exp(-t * 38) * 0.64;
                            body += Math.Sin(2 * Math.PI * 930 * scale * t) * Math.Exp(-t * 90) * 0.18;
                            break;
                        case 2: // bright retro arcade pickup chirp
                            noise = rawNoise * Math.Exp(-t * 1350) * 0.12;
                            body = Math.Sin(2 * Math.PI * (780 * t + 4200 * t * t) * scale) * Math.Exp(-t * 30) * 0.62;
                            break;
                        case 3: // descending electronic laser zap
                            noise = rawNoise * Math.Exp(-t * 700) * 0.18;
                            body = Math.Sin(2 * Math.PI * (1750 * t - 7900 * t * t) * scale) * Math.Exp(-t * 21) * 0.70;
                            break;
                        case 4: // typewriter strike with a small carriage bell
                            noise = rawNoise * Math.Exp(-t * 920) * 0.44;
                            body = Math.Sin(2 * Math.PI * 1520 * scale * t) * Math.Exp(-t * 34) * 0.28;
                            if (t > 0.024) body += Math.Sin(2 * Math.PI * 2130 * scale * (t - 0.024)) * Math.Exp(-(t - 0.024) * 28) * 0.22;
                            break;
                        default: // springy cartoon boing
                            noise = rawNoise * Math.Exp(-t * 1450) * 0.10;
                            body = Math.Sin(2 * Math.PI * (560 * t - 1850 * t * t) * scale) * Math.Exp(-t * 15) * 0.72;
                            break;
                    }
                    samples[index][i] = Math.Max(-0.98, Math.Min(0.98, noise + body));
                }
            }
        }

        // Numeric physical scan-code IDs map to numeric keyboard columns; no character labels are used.
        private static double KeyboardPan(int scanCode, bool extended)
        {
            double x = 6.0;
            if (extended)
            {
                switch (scanCode)
                {
                    case 0x1c: case 0x1d: case 0x38: case 0x47: case 0x48: case 0x49: case 0x4b: case 0x4d: case 0x4f: case 0x50: case 0x51: case 0x52: case 0x53: x = 12.0; break;
                    case 0x5b: x = 1.5; break; case 0x5c: case 0x5d: x = 10.5; break;
                    default: x = 11.5; break;
                }
            }
            else
            {
                for (int row = 0; row < PhysicalKeyRows.Length; row++)
                {
                    int index = Array.IndexOf(PhysicalKeyRows[row], scanCode);
                    if (index >= 0)
                    {
                        x = row == 0 ? index - 0.25 : row == 1 ? index + 0.25 : row == 2 ? index + 1.0 : index + 1.0;
                        break;
                    }
                }
                if (scanCode == 0x39) x = 6.0;
                else if (scanCode == 0x0f || scanCode == 0x3a || scanCode == 0x1d || scanCode == 0x38 || scanCode == 0x2a) x = 0.0;
                else if (scanCode == 0x0e || scanCode == 0x1c || scanCode == 0x36) x = 11.5;
                else if (scanCode >= 0x3b && scanCode <= 0x44) x = 0.5 + (scanCode - 0x3b) * 1.0;
                else if (scanCode == 0x57) x = 10.5;
                else if (scanCode == 0x58) x = 11.5;
                else if (scanCode == 0x45 || (scanCode >= 0x47 && scanCode <= 0x53)) x = 12.0;
            }
            return Math.Max(-1.0, Math.Min(1.0, (x - 6.0) / 6.0));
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

