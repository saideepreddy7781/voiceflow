cask "dictora" do
  version "0.4.0"
  sha256 "259723cce24602b8c591902df29d1ed30a33579ed002a3ed6bf816aa5b26af5c"

  url "https://github.com/saideepreddy7781/dictora/releases/download/v#{version}/Dictora-#{version}-macOS.dmg"
  name "Dictora"
  desc "Voice typing that puts cleaned-up text in any app"
  homepage "https://github.com/saideepreddy7781/dictora"

  livecheck do
    url :url
    strategy :github_latest
  end

  depends_on macos: :sonoma

  app "Dictora.app"

  uninstall quit: "com.saideep.dictora"

  zap trash: [
    "~/Library/Application Support/Dictora",
    "~/Library/Preferences/com.saideep.dictora.plist",
  ]

  caveats <<~EOS
    Dictora is not notarized, so Gatekeeper blocks the first launch. Open the app once, then go to
    System Settings > Privacy & Security and click Open Anyway.
    Details: https://github.com/saideepreddy7781/dictora/blob/main/docs/packaging/homebrew.md
  EOS
end
