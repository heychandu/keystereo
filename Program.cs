using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Media;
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
        private readonly SoundEngine sound = new SoundEngine();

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
            enabled.CheckedChanged += (s, e) => UpdateStatus();
            Controls.Add(enabled);

            AddCaption("SOUND PROFILE", 158);
            profile = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(30, 181), Size = new Size(408, 32), BackColor = Color.FromArgb(32, 37, 47), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            profile.Items.AddRange(new object[] { "Tactile · crisp bump", "Linear · smooth and low", "Soft · quiet office" });
            profile.SelectedIndex = 0;
            Controls.Add(profile);

            AddCaption("VOLUME", 233);
            volume = CreateSlider(256, 0, 100, 42);
            Controls.Add(volume);
            AddCaption("STEREO SPREAD", 310);
            stereo = CreateSlider(333, 0, 100, 48);
            Controls.Add(stereo);

            status = new Label { Location = new Point(30, 379), Size = new Size(410, 24), ForeColor = Color.FromArgb(157, 168, 184), Text = "Ready · audio stays on this device" };
            Controls.Add(status);

            keyboard = new KeyboardMonitor();
            keyboard.KeyPressed += OnKeyPressed;
            keyboard.Start();
            FormClosed += (s, e) => keyboard.Dispose();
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
            if (InvokeRequired)
            {
                BeginInvoke((Action)(() => OnKeyPressed(key)));
                return;
            }
            if (!enabled.Checked || volume.Value == 0) return;
            sound.Play(key, profile.SelectedIndex, volume.Value / 100.0, stereo.Value / 100.0);
            status.Text = "Listening · no keystrokes are recorded";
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
        private readonly object gate = new object();
        private readonly List<SoundPlayer> active = new List<SoundPlayer>();
        private int serial;

        public void Play(int key, int profile, double volume, double spread)
        {
            byte[] wave = MakeWave(key, profile, volume, spread);
            var player = new SoundPlayer(new MemoryStream(wave));
            lock (gate) active.Add(player);
            player.Play();
            int id = System.Threading.Interlocked.Increment(ref serial);
            var cleanup = new System.Threading.Timer(_ =>
            {
                lock (gate) { player.Dispose(); active.Remove(player); }
            }, null, 180, System.Threading.Timeout.Infinite);
        }

        private static byte[] MakeWave(int key, int profile, double volume, double spread)
        {
            const int rate = 22050, frames = 1764;
            byte[] result;
            using (var stream = new MemoryStream())
            {
                using (var writer = new BinaryWriter(stream))
                {
                    writer.Write(Encoding.ASCII.GetBytes("RIFF")); writer.Write(frames * 4 + 36); writer.Write(Encoding.ASCII.GetBytes("WAVE"));
                    writer.Write(Encoding.ASCII.GetBytes("fmt ")); writer.Write(16); writer.Write((short)1); writer.Write((short)2); writer.Write(rate); writer.Write(rate * 4); writer.Write((short)4); writer.Write((short)16);
                    writer.Write(Encoding.ASCII.GetBytes("data")); writer.Write(frames * 4);
                    double baseHz = profile == 1 ? 390 : profile == 2 ? 610 : 520;
                    double tone = baseHz + (key % 9) * 13;
                    double click = profile == 2 ? 0.18 : profile == 1 ? 0.34 : 0.48;
                    double decay = profile == 2 ? 85 : profile == 1 ? 48 : 57;
                    double pan = (((key * 37) % 101) / 50.0 - 1.0) * spread;
                    uint random = (uint)(key * 2654435761u + 17u);
                    for (int i = 0; i < frames; i++)
                    {
                        double t = (double)i / rate;
                        random ^= random << 13; random ^= random >> 17; random ^= random << 5;
                        double noise = ((random & 65535) / 32767.5 - 1) * Math.Exp(-t * (profile == 2 ? 1800 : 2600)) * click;
                        double body = Math.Sin(2 * Math.PI * tone * t) * Math.Exp(-t * decay) * (1 - click * 0.35);
                        double sample = Math.Max(-1, Math.Min(1, (noise + body) * volume * 0.44));
                        double left = sample * Math.Sqrt((1 - pan) * 0.5);
                        double right = sample * Math.Sqrt((1 + pan) * 0.5);
                        writer.Write((short)(left * 32767)); writer.Write((short)(right * 32767));
                    }
                }
                result = stream.ToArray();
            }
            return result;
        }
    }
}

