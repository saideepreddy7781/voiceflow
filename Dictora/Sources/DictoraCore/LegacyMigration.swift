import Foundation

/// Dictora used to be called VoiceFlow. On first launch this carries over everything the person had:
/// the saved API keys, their settings, and their history, dictionary and meeting notes.
///
/// Nothing is deleted from the old locations, so going back to an old VoiceFlow build still works.
public enum LegacyMigration {
    public static let oldService = "com.saideep.voiceflow"
    public static let oldFolderName = "VoiceFlow"
    public static let oldDefaultsDomain = "com.saideep.voiceflow"
    static let doneFlag = "migratedFromVoiceFlow"

    public struct Result: Equatable, Sendable {
        public var copiedFolder = false
        public var copiedSettings = 0
        public var copiedKeys: [String] = []
        public var skipped = false
    }

    @discardableResult
    public static func run(
        newSecrets: SecretStore = SecretStore(),
        oldSecrets: SecretStore = SecretStore(service: oldService),
        supportBase: URL = FileManager.default.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0],
        defaults: UserDefaults = .standard,
        oldDefaults: [String: Any]? = UserDefaults.standard.persistentDomain(forName: oldDefaultsDomain)
    ) -> Result {
        var result = Result()
        if defaults.bool(forKey: doneFlag) { result.skipped = true; return result }

        // 1. Data folder: history, dictionary, snippets, meetings.
        let fm = FileManager.default
        let old = supportBase.appending(path: oldFolderName)
        let new = supportBase.appending(path: "Dictora")
        var oldIsDir: ObjCBool = false
        if fm.fileExists(atPath: old.path, isDirectory: &oldIsDir), oldIsDir.boolValue {
            let newExists = fm.fileExists(atPath: new.path)
            let newIsEmpty = newExists && ((try? fm.contentsOfDirectory(atPath: new.path))?.isEmpty ?? true)
            if !newExists || newIsEmpty {
                if newIsEmpty { try? fm.removeItem(at: new) }
                if (try? fm.copyItem(at: old, to: new)) != nil {
                    try? fm.setAttributes([.posixPermissions: 0o700], ofItemAtPath: new.path)
                    result.copiedFolder = true
                }
            }
        }

        // 2. Settings, without overwriting anything already set.
        for (key, value) in oldDefaults ?? [:] where defaults.object(forKey: key) == nil {
            defaults.set(value, forKey: key)
            result.copiedSettings += 1
        }

        // 3. API keys.
        for key in SecretKey.allCases where !newSecrets.contains(key) {
            if let value = try? oldSecrets.read(key), !value.isEmpty, (try? newSecrets.save(value, for: key)) != nil {
                result.copiedKeys.append(key.rawValue)
            }
        }

        defaults.set(true, forKey: doneFlag)
        return result
    }
}
