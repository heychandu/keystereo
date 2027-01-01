# Keystereo

Keystereo adds a small mechanical keyboard sound to ordinary laptop typing. It listens for key presses in the background and plays locally generated stereo audio through the current Windows output device, including built-in laptop speakers.

## Current build

- Windows 10 and 11 desktop app
- Mechanical switch, gunshot pop, arcade blip, sci-fi laser, typewriter, and cartoon spring effects
- Volume and stereo spread controls
- Observes key presses without blocking them or saving the keys typed
- No network connection and no external audio files

The macOS version is not included yet. macOS needs its own keyboard listener and an Input Monitoring permission flow, and it needs a Mac for testing. The sound generator and control behavior are small enough to port, but that port should be verified on a Mac before calling it supported.

## Build on Windows

The source uses the C# compiler included with the .NET Framework on many Windows installations. Open PowerShell in this folder and run:

```powershell
./build.ps1
```

Then start `dist/Keystereo-Stereo.exe`. The app does not need administrator rights. Windows security software may show a notice because the app listens for global keyboard events; Keystereo only makes sounds and does not record or transmit key values.

## How it works

Windows reports low-level key events to the app. Keystereo passes every event on to Windows. It prepares short PCM sound samples once at startup, then queues each press directly to Windows audio through reusable buffers. Presses alternate between the left and right channels. Stereo spread is set to full by default; setting it to zero centers the sound. Each effect is capped at 50 ms, with only three buffers allowed in flight, so playback cannot build a long backlog; if typing outruns audio, Keystereo skips excess effects instead of delaying keyboard input. The presets are original synthesized takes on familiar effect types, not copied recordings.

## Known limits

- This is an early prototype. It has no tray mode, installer, startup option, or signed release yet.
- Global keyboard hooks can be subject to endpoint security policies. Keystereo does not save or transmit key values or clipboard contents.
- Built-in laptop speakers vary; the stereo effect is strongest on headphones or speakers with noticeable channel separation.
- macOS support is planned, not currently tested or shipped.

## License

MIT. See [LICENSE](LICENSE).

