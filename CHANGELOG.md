# Changelog

All notable changes to Dictora (called VoiceFlow before 0.4.0) are recorded here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- A one-line installer for Linux, `scripts/install-linux.sh`. It installs the `.deb` with apt on Ubuntu, Debian
  and their relatives, or into `~/.local` with no password on Fedora, Arch and other distributions, after checking
  the SHA-256 and, when `gh` is signed in, the build attestation. CI runs it against the published release.

### Security

- Every Windows build is scanned by Microsoft Defender with fresh signatures in CI and before a release is
  published. A detection stops the release.

## [0.4.0] - 2026-12-06

### Added

- **Dictora for Linux** (Ubuntu 24.04 and later, X11 and Wayland, amd64 and arm64). A `.deb` and a `.tar.gz`
  install a background service and a `dictora` command. Bind `dictora toggle` to a keyboard shortcut to start
  and stop dictation; the text is typed into the focused app. The Groq key is stored in the desktop keyring,
  and `dictora doctor` checks every requirement. Setup is in `docs/LINUX.md`.

### Changed

- **VoiceFlow is now Dictora.** The name clashed with an existing company. The app, installers, bundle id
  (`com.saideep.dictora`), release files and Homebrew cask all use the new name.
- On first launch Dictora carries over everything from a VoiceFlow install: the saved Groq and Gemini keys,
  settings, history, dictionary, snippets and meeting notes. Nothing is deleted from the old locations. On a Mac,
  macOS may ask once to let Dictora read the old keychain item; choose Always Allow. macOS also asks again for
  Accessibility and Microphone access, because the app identity changed.

### Fixed

- Network trouble no longer ends a dictation. A dropped connection or a brief server error (HTTP 500, 502, 503 or
  504) is retried up to twice with a short backoff. Rate limits, a rejected key and timeouts are not retried, so a
  real problem still shows at once, and an offline Mac or PC gets a plain "You're offline" message.

### Accessibility

- VoiceOver and Narrator now name every settings switch, list and icon button (for example "Delete snippet",
  "Copy transcript", "Show earlier weeks"), and row actions that appear on hover stay visible while a screen
  reader is on. The Mac Flow bar's resting bubble can be started from VoiceOver, and its pulse stays still when
  Reduce Motion is on.
- On Windows, the Scratchpad's "Dictate hands-free" button did nothing. It now starts hands-free dictation, as
  on the Mac.

### Performance

- Back-to-back dictation is faster. After a paste, the app used to wait half a second for the target app to read
  the clipboard before it would accept the next dictation, and a quick second press showed "Still finishing the
  last dictation". The clipboard is now restored in the background, the done sound plays as soon as the text
  shows up, and the next dictation can start at once (macOS and Windows).
- The connection to Groq is opened at launch and again when you start speaking, so the first dictation no longer
  pays for a cold secure handshake. Reused connections, keep-alive pings and a tuned session on every platform.

## [0.3.0] - 2026-11-16

### Security

- One-line installers for macOS and Windows that verify the checksum, the macOS code signature and the build
  attestation before installing, with no administrator rights.
- The Windows executable is built uncompressed, which looks less like packed malware to antivirus scanners.
- New security review of the app, installers and release pipeline in `docs/SECURITY-REVIEW.md`.

### Fixed

- Meetings recorded no microphone audio while a call app used voice processing (Google Meet in Chrome, Zoom, FaceTime).
- Quiet speech during calls was discarded as silence; speech is now judged against the capture's noise floor.
- The Flow bar blocked clicks and scrolls around the capsule on macOS and Windows.
- Dead microphones and missing call audio are reported within seconds.

### Added

- Drag the Flow bar anywhere, with positions remembered per display arrangement and a Reset position command.
- Notetaker stops after a call ends, with a Keep recording notice and a setting to turn it off.

## [0.2.0] - 2026-11-10

### Security

- Settings and onboarding explain what Groq keeps, and link to Zero Data Retention in Groq's Data Controls.
- New network destination: an update check to `api.github.com` at launch and once a day. It carries nothing
  about you, downloads nothing, and can be turned off in Settings > About.
- On Windows, up to 120 characters before the cursor are now sent to Groq with your transcript, as on macOS.
  They are never read from password fields, password managers or terminals.
- Meeting chunks that fail to upload stay in memory only, for at most about 20 minutes of audio.
- Copy debug report and local diagnostics hold metadata only, never what you said or typed.
- Releases can be signed with a stable self-signed certificate, so macOS keeps Microphone and Accessibility
  permissions across updates. Each release's notes say how its build was signed.
- The release workflow fails if private strings appear in the repository.

### Fixed

- Text insertion re-reads the focused field when pasting, retries for Electron and Chromium apps, and checks
  that the text arrived. A one-click Paste is offered when it can't confirm.
- Dictation and meetings share one microphone engine on both platforms. Stalls and device changes are handled
  in one place.
- Windows meeting audio follows changes to the default speakers or headset.
- The onboarding hotkey step updates when the hotkey is pressed.

### Added

- A new Avalonia interface on Windows, with Home, Meetings, Insights, Dictionary, Snippets, Style, Scratchpad,
  Settings and Help.
- On Windows: text before the cursor, offers to take notes when a call starts, auto-learning from your edits,
  `@file` tags in Cursor and Windsurf, and Scratchpad on `Alt + Shift + S`.
- A release notice in both apps, with a link to the release. Nothing is downloaded automatically.
- Any number of languages, with auto-detect checked against your list and a second opinion when in doubt.
- Hindi writing choices: Devanagari, Hindi with English words, or Hinglish.
- Separate transcription of your microphone and the call, voiced-only uploads, echo and repeat removal, and
  rewriting of Telugu and Hindi meeting lines in the writing you chose.
- One Groq queue that leaves room for dictation during meetings, and a second model for notes when the first
  runs out.
- Meetings page search, renaming of Others, action items you can tick, and copying notes as Markdown.
- A new monochrome design for the Mac app and a Settings > About page.
- A Homebrew cask in this repository, a winget manifest draft, and a verification section in release notes.
- Contributor documentation, issue forms, an architecture guide and a project landing page.

### Removed

- The notarization path in `scripts/release.sh`. The project has no paid Apple account.
- The WinForms interface on Windows.

## [0.1.0] - 2026-10-17

The first public release of VoiceFlow, for macOS 14 or later and Windows 10 and 11.

### Added

- Dictation in any app: Fn on Mac, Ctrl + Win on Windows, with a hands-free mode of up to 20 minutes.
- Cleanup that removes filler words, applies spoken corrections, punctuates and formats lists, in None, Light
  or Medium strength, with a per-app writing style.
- Telugu and Telugu-English, typed in Telugu script, mixed, or Telish in English letters, plus 40+ other
  languages.
- Command Mode: select text and say what to do with it.
- Dictionary, snippets and history, stored only on your computer.
- Notetaker: a live meeting transcript labelled You / Others, then a summary, decisions, action items and
  open questions, saved as Markdown.
- On macOS only: meeting detection and calendar titles, Scratchpad, Insights, auto-learning from your edits,
  and `@file` tags in code editors.

### Security

- API keys are stored in the macOS Keychain or Windows Credential Manager, never in files or logs.
- VoiceFlow never reads or types into password fields or password managers.
- Pasted text is kept out of clipboard history and cross-device clipboards, and your clipboard is restored.

[Unreleased]: https://github.com/saideepreddy7781/dictora/compare/v0.4.0...HEAD
[0.4.0]: https://github.com/saideepreddy7781/dictora/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/saideepreddy7781/dictora/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/saideepreddy7781/dictora/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/saideepreddy7781/dictora/releases/tag/v0.1.0
