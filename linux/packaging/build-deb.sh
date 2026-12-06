#!/usr/bin/env bash
# Builds Dictora-<version>-Linux-<arch>.deb and a matching .tar.gz from a published single-file binary.
#
#   linux/packaging/build-deb.sh 0.4.0 amd64 path/to/dictora dist
#
# Runs on Linux (it needs dpkg-deb). The deb has no maintainer scripts: installing it changes nothing but its own files.
set -euo pipefail

version="${1:?version, like 0.4.0}"
arch="${2:?architecture: amd64 or arm64}"
binary="${3:?path to the published dictora binary}"
out="${4:?output folder}"
here="$(cd "$(dirname "$0")" && pwd)"

case "$arch" in amd64|arm64) ;; *) echo "arch must be amd64 or arm64" >&2; exit 2 ;; esac
[[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.]+)?$ ]] || { echo "bad version: $version" >&2; exit 2; }
[ -f "$binary" ] || { echo "no binary at $binary" >&2; exit 2; }
mkdir -p "$out"

root="$(mktemp -d)"
trap 'rm -rf "$root"' EXIT

install -D -m 0755 "$binary" "$root/usr/bin/dictora"
install -D -m 0644 "$here/dictora.service" "$root/usr/lib/systemd/user/dictora.service"
install -D -m 0644 "$here/dictora.desktop" "$root/usr/share/applications/dictora.desktop"
install -D -m 0644 "$here/README.Debian" "$root/usr/share/doc/dictora/README.Debian"
install -D -m 0644 "$here/../../LICENSE" "$root/usr/share/doc/dictora/copyright"

size_kb="$(du -sk "$root" | cut -f1)"
mkdir -p "$root/DEBIAN"
cat > "$root/DEBIAN/control" <<CONTROL
Package: dictora
Version: $version
Section: utils
Priority: optional
Architecture: $arch
Installed-Size: $size_kb
Maintainer: Saideep Reddy <123428503+saideepreddy7781@users.noreply.github.com>
Depends: libc6, libgcc-s1, libstdc++6, zlib1g, libssl3t64 | libssl3, pulseaudio-utils
Recommends: libsecret-tools, xdotool, libnotify-bin, wl-clipboard
Suggests: wtype, ydotool
Homepage: https://github.com/saideepreddy7781/dictora
Description: Voice dictation: press a shortcut, speak, and the text is typed
 Dictora records your voice, turns it into text with Groq's Whisper, tidies it,
 and types it into the app you were using. It works on X11 and Wayland, keeps your
 Groq key in the desktop keyring, and has no account or analytics.
CONTROL

# Checksums of the installed files, which dpkg --verify and debsums use.
( cd "$root" && find usr -type f -print0 | sort -z | xargs -0 md5sum > DEBIAN/md5sums )

deb="$out/Dictora-$version-Linux-$arch.deb"
dpkg-deb --root-owner-group --build "$root" "$deb" >/dev/null

tarball="$out/Dictora-$version-Linux-$arch.tar.gz"
tar --owner=0 --group=0 --numeric-owner -C "$root" -czf "$tarball" usr
echo "$deb"
echo "$tarball"
