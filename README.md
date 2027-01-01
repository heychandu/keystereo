# Keystereo

Keystereo adds a small mechanical keyboard sound to ordinary laptop typing. It listens for key presses in the background and plays locally generated stereo audio through the current Windows output device, including built-in laptop speakers.

## Current build

- Windows 10 and 11 desktop app
- Tactile, linear, and soft sound profiles
- Volume and stereo spread controls
- Observes key presses without blocking them or saving the keys typed
- No network connection and no external audio files

The macOS version is not included yet. macOS needs its own keyboard listener and an Input Monitoring permission flow, and it needs a Mac for testing. The sound generator and control behavior are small enough to port, but that port should be verified on a Mac before calling it supported.

## Build on Windows

The source uses the C# compiler included with the .NET Framework on many Windows installations. Open PowerShell in this folder and run:

```powershell
./build.ps1
```

Then start `dist/Keystereo.exe`. The app does not need administrator rights. Windows security software may show a notice because the app listens for global keyboard events; Keystereo only makes sounds and does not record or transmit key values.

## How it works

Windows reports low-level key events to the app. Keystereo passes every event on to Windows and generates a short PCM sound for each press. The left/right balance shifts gently according to the key position, so stereo speakers can make the typing feel wider. Setting stereo spread to zero keeps both channels centered for mono-like output.

## Known limits

- This is an early prototype. It has no tray mode, installer, startup option, or signed release yet.
- Global keyboard hooks can be subject to endpoint security policies. Keystereo does not capture key-up text, clipboard contents, or typed characters for storage.
- Built-in laptop speakers vary; the stereo effect is strongest on headphones or speakers with noticeable channel separation.
- macOS support is planned, not currently tested or shipped.

## License

MIT. See [LICENSE](LICENSE).

