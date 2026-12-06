# Dictora on Linux

Dictora for Linux is a background service plus one command, `dictora toggle`, that you bind to a keyboard
shortcut. Press it, speak, press it again, and the text is typed into the app you were using. It runs on Ubuntu
24.04 and later, Debian and other Linux distributions, on x86-64 and ARM64, under both X11 and Wayland.

This is the first Linux release. It has no settings window or tray icon yet. Everything is set up from the
terminal, and the settings Dictora shares with the other platforms live in `~/.config/dictora/settings.json`.

## Install

Open a terminal and paste:

```bash
curl -fsSL https://raw.githubusercontent.com/saideepreddy7781/dictora/main/scripts/install-linux.sh | bash
```

The installer picks the x86-64 or ARM64 build, checks its SHA-256 against the release's `SHA256SUMS.txt` (and
the GitHub build attestation when `gh` is installed and signed in), and stops without installing anything if a
check fails. Run the same line again to update. Options go after `bash -s --`: `--version X.Y.Z`,
`--no-service`, `--uninstall` and `--purge`.

- **Ubuntu, Debian, Mint, Pop!_OS and other systems with apt:** it installs the `.deb` with apt, which asks for
  your password once. apt adds what Dictora needs (`pulseaudio-utils`, which provides the recording tool), and
  the installer adds the keyring, notification and typing helpers: `libsecret-tools`, `libnotify-bin`, and
  `xdotool` on X11 or `wl-clipboard` on Wayland. The package changes nothing except its own files: no scripts
  run as root when it installs.
- **Fedora, Arch, openSUSE and other glibc-based systems:** it unpacks the `.tar.gz` into `~/.local/bin` for your
  account only, with no password. Install the recording and typing tools with your package manager, for example
  on Fedora `sudo dnf install pulseaudio-utils libsecret libnotify wl-clipboard xdotool`. `dictora doctor` lists
  anything still missing. Alpine and other musl-based systems are not supported.

To install by hand instead, download `Dictora-<version>-Linux-amd64.deb` (or `arm64`) from the
[latest release](https://github.com/saideepreddy7781/dictora/releases/latest) and run
`sudo apt install ./Dictora-<version>-Linux-amd64.deb`.

## Set up

```bash
dictora set-key                           # paste your free Groq key from console.groq.com/keys
systemctl --user enable --now dictora     # start the service, now and at every login
dictora doctor                            # check that everything is in place
```

Then bind a shortcut to the command `dictora toggle`:

- **GNOME and Ubuntu:** Settings, Keyboard, View and Customize Shortcuts, Custom Shortcuts, add.
- **KDE Plasma:** System Settings, Shortcuts, Add Command.

Name it Dictora, set the command to `dictora toggle`, and choose a shortcut such as Ctrl+Alt+D.

## Why a shortcut and not a held key

X11 lets a program watch keys system-wide. Wayland, which Ubuntu uses by default, does not, on purpose.
Binding a shortcut in the desktop's own settings works the same on both and needs no special permission.
The cost is that it is press-to-start and press-to-stop, not hold-to-talk.

## Typing into other apps

| Session | How the text gets in |
|---|---|
| X11 | `xdotool` types it. |
| Wayland on KDE, Sway or Hyprland | `wtype` types it. |
| Wayland on GNOME | GNOME does not let apps type into other windows. Dictora puts the text on the clipboard and shows a notice to press Ctrl+V. If you set up `ydotool`, it pastes for you. |

If nothing can type, the text is never lost: it goes to the clipboard and a notice says so.

## Commands

| Command | What it does |
|---|---|
| `dictora toggle` | Start listening, or stop and type what you said. |
| `dictora start` / `dictora stop` | The two halves of toggle. |
| `dictora status` | `idle`, `listening` or `working`. |
| `dictora set-key` | Save your Groq key in the desktop keyring. It is read from the terminal without echo. |
| `dictora doctor` | Lists what is installed, what is missing and the command that installs it. |
| `dictora quit` | Stop the service. |

## Privacy and security

- Your Groq key is kept in the desktop keyring (GNOME Keyring or KWallet). It is never written to a file, a
  command line or a log. For a machine with no keyring, set `GROQ_API_KEY` instead.
- The service listens on a socket inside your private runtime folder (`$XDG_RUNTIME_DIR`), readable and
  writable only by you. It accepts five fixed words and nothing else.
- Commands that type or copy text are run without a shell, and the text is passed after `--`, so dictated words
  can never be read as options or commands.
- Audio goes to Groq to be turned into text, as on the other platforms. Nothing is stored on a server, and there
  are no accounts or analytics.

## Verify your download

Every release publishes `SHA256SUMS.txt` and a GitHub build attestation:

```bash
sha256sum -c SHA256SUMS.txt --ignore-missing
gh attestation verify Dictora-<version>-Linux-amd64.deb -R saideepreddy7781/dictora
```

## What is not here yet

- A window with History, Dictionary, Snippets and meeting notes, and a tray icon.
- Hold-to-talk. Wayland has no way for a normal app to see a key being held.
- Meeting notes, which need access to the call's audio.
- A signed `apt` repository, so updates come through `apt upgrade`. For now, install each new `.deb` by hand.

These are on the [roadmap](../ROADMAP.md).
