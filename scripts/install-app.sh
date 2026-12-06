#!/bin/zsh
# Builds a release Dictora.app, installs it in /Applications and launches it.
set -euo pipefail

ROOT="${0:A:h:h}"
"$ROOT/scripts/build-app.sh" release

# Quit any running copy and wait until it is gone: Dictora allows one copy, so a copy still shutting
# down would make the new one quit straight away.
pkill -x Dictora 2>/dev/null || true
for _ in {1..50}; do pgrep -x Dictora >/dev/null || break; sleep 0.1; done
pkill -9 -x Dictora 2>/dev/null || true
rm -rf /Applications/Dictora.app
cp -R "$ROOT/build/Dictora.app" /Applications/Dictora.app

# An ad-hoc signed rebuild has a new code signature, so macOS's old permission entries no longer
# match it and only cause "already on but not working" confusion. Clear them so the app asks again.
if codesign -dv /Applications/Dictora.app 2>&1 | grep -q "Signature=adhoc"; then
  for service in Accessibility Microphone ListenEvent; do
    tccutil reset "$service" com.saideep.dictora >/dev/null 2>&1 || true
  done
  echo "Permissions reset: Dictora will ask for Microphone and Accessibility again."
fi

# Make Finder and the Dock pick up the current icon.
/System/Library/Frameworks/CoreServices.framework/Frameworks/LaunchServices.framework/Support/lsregister -f /Applications/Dictora.app >/dev/null 2>&1 || true
touch /Applications/Dictora.app

open /Applications/Dictora.app
echo "Installed /Applications/Dictora.app"
