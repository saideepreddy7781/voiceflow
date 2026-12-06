#!/usr/bin/env bash
# Installs, updates or removes Dictora on Linux.
#
#   curl -fsSL https://raw.githubusercontent.com/saideepreddy7781/dictora/main/scripts/install-linux.sh | bash
#   curl -fsSL https://raw.githubusercontent.com/saideepreddy7781/dictora/main/scripts/install-linux.sh | bash -s -- [options]
#
#   --version X.Y.Z   install that release instead of the latest one (or set DICTORA_VERSION)
#   --no-service      don't turn on the background service afterwards
#   --uninstall       remove Dictora
#   --purge           with --uninstall, also delete settings and the saved Groq key
#
# On Ubuntu, Debian and other distributions with apt, it installs the .deb with apt, which asks for your password
# once. Elsewhere it unpacks the .tar.gz into ~/.local for your account only, with no password.
# Before installing anything it checks the file's SHA-256 against the release's SHA256SUMS.txt, and the GitHub
# build attestation when the gh command is installed and signed in. The package runs no scripts as root.
#
# Everything is inside main(), which runs on the last line, so a download cut off halfway does nothing.

set -euo pipefail

REPO="saideepreddy7781/dictora"
MIN_VERSION="0.4.0"

say() { printf '%s\n' "$*"; }
die() { printf 'Error: %s\n' "$*" >&2; exit 1; }

usage() {
  cat <<EOF
Installs, updates or removes Dictora on Linux.

  curl -fsSL https://raw.githubusercontent.com/$REPO/main/scripts/install-linux.sh | bash
  curl -fsSL https://raw.githubusercontent.com/$REPO/main/scripts/install-linux.sh | bash -s -- [options]

  --version X.Y.Z   install that release instead of the latest one
  --no-service      don't turn on the background service afterwards
  --uninstall       remove Dictora
  --purge           with --uninstall, also delete settings and the saved Groq key

More: https://github.com/$REPO/blob/main/docs/LINUX.md
EOF
}

version_at_least() {
  local a b i x y
  a="${1%%-*}"; b="${2%%-*}"
  for i in 1 2 3; do
    x="$(printf '%s' "$a" | cut -d. -f"$i")"; y="$(printf '%s' "$b" | cut -d. -f"$i")"
    if [ "$((10#${x:-0}))" -gt "$((10#${y:-0}))" ]; then return 0; fi
    if [ "$((10#${x:-0}))" -lt "$((10#${y:-0}))" ]; then return 1; fi
  done
  return 0
}

fetch() { # url output
  curl --proto '=https' --tlsv1.2 --fail --silent --show-error --location --connect-timeout 20 --retry 3 \
    --output "$2" "$1"
}

latest_version() {
  local location tag=""
  # The releases page redirects to the newest tag, with no API rate limit.
  location="$(curl --proto '=https' --tlsv1.2 --fail --silent --show-error --connect-timeout 20 \
    --output /dev/null --write-out '%{redirect_url}' "https://github.com/$REPO/releases/latest" || true)"
  case "$location" in */releases/tag/v*) tag="${location##*/releases/tag/v}" ;; esac
  [ -n "$tag" ] || die "Couldn't find the latest release. Check your internet connection, or pass --version X.Y.Z."
  printf '%s' "$tag"
}

linux_arch() {
  case "$(uname -m)" in
    x86_64|amd64) printf 'amd64' ;;
    aarch64|arm64) printf 'arm64' ;;
    *) die "Dictora for Linux is built for x86-64 and ARM64. This computer is $(uname -m)." ;;
  esac
}

# Runs a command as root: directly when already root, otherwise through sudo.
as_root() {
  if [ "$(id -u)" -eq 0 ]; then "$@"
  elif command -v sudo >/dev/null 2>&1; then sudo "$@"
  else die "This needs administrator rights and sudo isn't available. Run it as root, or install the .tar.gz by hand (docs/LINUX.md)."
  fi
}

check_checksum() { # file sums
  local name expected actual
  name="$(basename "$1")"
  expected="$(awk -v f="$name" '$2 == f || $2 == "*" f { print $1 }' "$2" | head -n 1)"
  [ -n "$expected" ] || die "$name isn't listed in SHA256SUMS.txt. Nothing was installed."
  actual="$(sha256sum "$1" | awk '{ print $1 }')"
  [ "$actual" = "$expected" ] || die "The SHA-256 of $name doesn't match SHA256SUMS.txt. Nothing was installed."
  say "  SHA-256: matches SHA256SUMS.txt."
}

check_attestation() {
  if ! command -v gh >/dev/null 2>&1; then
    say "  Build attestation: skipped, because the gh command isn't installed."
    return 0
  fi
  if ! gh auth status >/dev/null 2>&1; then
    say "  Build attestation: skipped, because gh isn't signed in (gh auth login)."
    return 0
  fi
  if gh attestation verify "$1" --repo "$REPO" --signer-workflow "$REPO/.github/workflows/release.yml" >/dev/null 2>&1; then
    say "  Build attestation: verified, built by this repository's release workflow."
  else
    die "gh couldn't verify the build attestation for $(basename "$1"). Nothing was installed."
  fi
}

# True when this shell can talk to the user's systemd instance (a desktop session, not a bare root shell).
user_systemd() {
  [ "$(id -u)" -ne 0 ] && command -v systemctl >/dev/null 2>&1 && systemctl --user show-environment >/dev/null 2>&1
}

start_service() {
  if user_systemd; then
    systemctl --user daemon-reload
    if systemctl --user enable dictora >/dev/null 2>&1 && systemctl --user restart dictora >/dev/null 2>&1; then
      say "  Background service: on, and starts when you log in."
    else
      say "  Background service: couldn't start it. In your desktop session run: systemctl --user enable --now dictora"
    fi
  else
    say "  Background service: not started from here. In your desktop session run: systemctl --user enable --now dictora"
  fi
}

install_deb() { # work version arch
  local work="$1" version="$2" arch="$3" file typing
  file="$work/Dictora-$version-Linux-$arch.deb"
  say "  Downloading $(basename "$file")..."
  fetch "https://github.com/$REPO/releases/download/v$version/$(basename "$file")" "$file"
  check_checksum "$file" "$work/SHA256SUMS.txt"
  check_attestation "$file"
  # apt reads the file as its own unprivileged user.
  chmod 755 "$work"; chmod 644 "$file"
  say "  Installing with apt (it may ask for your password)..."
  as_root env DEBIAN_FRONTEND=noninteractive apt-get install -y -q "$file" >/dev/null
  # The helpers for the keyring, notifications and typing. Missing ones are fine: 'dictora doctor' names them.
  if [ "${XDG_SESSION_TYPE:-}" = wayland ]; then typing=wl-clipboard; else typing=xdotool; fi
  as_root env DEBIAN_FRONTEND=noninteractive apt-get install -y -q libsecret-tools libnotify-bin "$typing" >/dev/null 2>&1 || true
}

install_tarball() { # work version arch
  local work="$1" version="$2" arch="$3" file unpack
  file="$work/Dictora-$version-Linux-$arch.tar.gz"
  say "  Downloading $(basename "$file")..."
  fetch "https://github.com/$REPO/releases/download/v$version/$(basename "$file")" "$file"
  check_checksum "$file" "$work/SHA256SUMS.txt"
  check_attestation "$file"
  unpack="$work/unpacked"
  mkdir -p "$unpack"
  tar -xzf "$file" -C "$unpack" --no-same-owner \
    usr/bin/dictora usr/lib/systemd/user/dictora.service usr/share/applications/dictora.desktop
  mkdir -p "$HOME/.local/bin" "$HOME/.config/systemd/user" "$HOME/.local/share/applications"
  install -m 755 "$unpack/usr/bin/dictora" "$HOME/.local/bin/dictora"
  sed "s#^ExecStart=/usr/bin/dictora#ExecStart=$HOME/.local/bin/dictora#" \
    "$unpack/usr/lib/systemd/user/dictora.service" > "$HOME/.config/systemd/user/dictora.service"
  sed "s#^Exec=dictora#Exec=$HOME/.local/bin/dictora#" \
    "$unpack/usr/share/applications/dictora.desktop" > "$HOME/.local/share/applications/dictora.desktop"
  say "  Installed for your account in ~/.local/bin."
  case ":$PATH:" in *":$HOME/.local/bin:"*) ;; *) say "  Note: add ~/.local/bin to your PATH to run 'dictora' by name." ;; esac
}

uninstall() { # purge
  if user_systemd; then systemctl --user disable --now dictora >/dev/null 2>&1 || true; fi
  if command -v dpkg-query >/dev/null 2>&1 && dpkg-query -W -f='${Status}' dictora 2>/dev/null | grep -q 'install ok installed'; then
    say "Removing the dictora package (apt may ask for your password)..."
    as_root env DEBIAN_FRONTEND=noninteractive apt-get remove -y -q dictora >/dev/null
  fi
  rm -f "$HOME/.local/bin/dictora" "$HOME/.config/systemd/user/dictora.service" \
    "$HOME/.local/share/applications/dictora.desktop"
  if user_systemd; then systemctl --user daemon-reload || true; fi
  if [ "$1" = 1 ]; then
    if command -v secret-tool >/dev/null 2>&1; then secret-tool clear service dictora account groq >/dev/null 2>&1 || true; fi
    rm -rf -- "${XDG_CONFIG_HOME:-$HOME/.config}/dictora"
    say "Removed Dictora, its settings and the saved key."
  else
    say "Removed Dictora. Your settings and saved key are kept; add --purge to delete them."
  fi
}

main() {
  local version="${DICTORA_VERSION:-}" service=1 remove=0 purge=0 arch work tool
  while [ $# -gt 0 ]; do
    case "$1" in
      --version) [ $# -ge 2 ] || die "--version needs a value like 0.4.0"; version="$2"; shift 2 ;;
      --no-service) service=0; shift ;;
      --uninstall) remove=1; shift ;;
      --purge) purge=1; shift ;;
      -h|--help) usage; return 0 ;;
      *) die "Unknown option $1. Run with --help to see the options." ;;
    esac
  done
  [ "$(uname -s)" = Linux ] || die "This installer is for Linux. On a Mac or PC, see https://github.com/$REPO#download-and-install"
  if [ "$remove" = 1 ]; then uninstall "$purge"; return 0; fi
  [ "$purge" = 0 ] || die "--purge only works with --uninstall."
  for tool in curl sha256sum tar awk; do command -v "$tool" >/dev/null 2>&1 || die "This installer needs $tool."; done

  arch="$(linux_arch)"
  if [ -z "$version" ]; then version="$(latest_version)"; fi
  version="${version#v}"
  printf '%s' "$version" | grep -Eq '^[0-9]+\.[0-9]+\.[0-9]+$' || die "\"$version\" isn't a version like 0.4.0."
  version_at_least "$version" "$MIN_VERSION" || die "Dictora for Linux starts at $MIN_VERSION."

  work="$(mktemp -d "${TMPDIR:-/tmp}/dictora-install.XXXXXX")"
  # shellcheck disable=SC2064  # expand now: the trap removes this exact folder
  trap "rm -rf -- '$work'" EXIT

  say "Installing Dictora $version for Linux ($arch)"
  fetch "https://github.com/$REPO/releases/download/v$version/SHA256SUMS.txt" "$work/SHA256SUMS.txt"
  if command -v apt-get >/dev/null 2>&1 && command -v dpkg >/dev/null 2>&1; then
    install_deb "$work" "$version" "$arch"
  else
    install_tarball "$work" "$version" "$arch"
  fi
  if [ "$service" = 1 ]; then start_service; fi
  say "Installed Dictora $version."
  say ""
  say "Next:"
  say "  1. dictora set-key     paste your free Groq key from https://console.groq.com/keys"
  say "  2. Bind a keyboard shortcut to: dictora toggle   (Ubuntu: Settings > Keyboard > Custom Shortcuts)"
  say "  3. dictora doctor      checks the microphone, typing and the key"
}

main "$@"
