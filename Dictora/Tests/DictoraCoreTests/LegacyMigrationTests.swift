import Foundation
import Testing
@testable import DictoraCore

@Suite(.serialized)
struct LegacyMigrationTests {
    private func temp() -> URL {
        let url = FileManager.default.temporaryDirectory.appending(path: "mig-\(UUID().uuidString)")
        try? FileManager.default.createDirectory(at: url, withIntermediateDirectories: true)
        return url
    }

    /// Throwaway key stores so a test never touches the real login keychain.
    private func secrets() -> (new: SecretStore, old: SecretStore) {
        (SecretStore(service: "test-new-\(UUID().uuidString)"), SecretStore(service: "test-old-\(UUID().uuidString)"))
    }

    private func suite() -> UserDefaults {
        let name = "mig-test-\(UUID().uuidString)"
        let d = UserDefaults(suiteName: name)!
        d.removePersistentDomain(forName: name)
        return d
    }

    @Test func copiesTheDataFolderAndLeavesTheOldOneAlone() throws {
        let base = temp(); defer { try? FileManager.default.removeItem(at: base) }
        let old = base.appending(path: "VoiceFlow")
        try FileManager.default.createDirectory(at: old, withIntermediateDirectories: true)
        try Data("history".utf8).write(to: old.appending(path: "history.json"))

        let result = LegacyMigration.run(newSecrets: secrets().new, oldSecrets: secrets().old, supportBase: base, defaults: suite(), oldDefaults: nil)

        #expect(result.copiedFolder)
        #expect(try Data(contentsOf: base.appending(path: "Dictora/history.json")) == Data("history".utf8))
        #expect(FileManager.default.fileExists(atPath: old.appending(path: "history.json").path))
    }

    @Test func neverOverwritesNewData() throws {
        let base = temp(); defer { try? FileManager.default.removeItem(at: base) }
        let old = base.appending(path: "VoiceFlow"), new = base.appending(path: "Dictora")
        for dir in [old, new] { try FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true) }
        try Data("old".utf8).write(to: old.appending(path: "history.json"))
        try Data("new".utf8).write(to: new.appending(path: "history.json"))

        let result = LegacyMigration.run(newSecrets: secrets().new, oldSecrets: secrets().old, supportBase: base, defaults: suite(), oldDefaults: nil)

        #expect(!result.copiedFolder)
        #expect(try Data(contentsOf: new.appending(path: "history.json")) == Data("new".utf8))
    }

    @Test func copiesSettingsButKeepsExistingOnes() {
        let defaults = suite()
        defaults.set("kept", forKey: "a")
        let result = LegacyMigration.run(newSecrets: secrets().new, oldSecrets: secrets().old, supportBase: temp(), defaults: defaults, oldDefaults: ["a": "old", "b": "carried"])
        #expect(defaults.string(forKey: "a") == "kept")
        #expect(defaults.string(forKey: "b") == "carried")
        #expect(result.copiedSettings == 1)
    }

    @Test func runsOnlyOnce() {
        let defaults = suite()
        let base = temp(); defer { try? FileManager.default.removeItem(at: base) }
        LegacyMigration.run(newSecrets: secrets().new, oldSecrets: secrets().old, supportBase: base, defaults: defaults, oldDefaults: ["x": 1])
        let second = LegacyMigration.run(newSecrets: secrets().new, oldSecrets: secrets().old, supportBase: base, defaults: defaults, oldDefaults: ["y": 2])
        #expect(second.skipped)
        #expect(defaults.object(forKey: "y") == nil)
    }

    @Test func aFreshInstallDoesNothingHarmful() {
        let result = LegacyMigration.run(newSecrets: secrets().new, oldSecrets: secrets().old, supportBase: temp(), defaults: suite(), oldDefaults: nil)
        #expect(!result.copiedFolder)
        #expect(result.copiedSettings == 0)
    }
}

@Suite(.serialized)
struct LegacyMigrationKeyTests {
    @Test func carriesTheGroqKeyOver() throws {
        let new = SecretStore(service: "test-new-\(UUID().uuidString)")
        let old = SecretStore(service: "test-old-\(UUID().uuidString)")
        try old.save("gsk_legacy", for: .groq)
        defer { try? old.delete(.groq); try? new.delete(.groq) }
        let name = "mig-key-\(UUID().uuidString)"
        let defaults = UserDefaults(suiteName: name)!
        let base = FileManager.default.temporaryDirectory.appending(path: "mig-\(UUID().uuidString)")

        let result = LegacyMigration.run(newSecrets: new, oldSecrets: old, supportBase: base, defaults: defaults, oldDefaults: nil)

        #expect(result.copiedKeys == ["groq"])
        #expect(try new.read(.groq) == "gsk_legacy")
        #expect(try old.read(.groq) == "gsk_legacy")   // the old copy stays
    }

    @Test func doesNotReplaceAKeyTheNewAppAlreadyHas() throws {
        let new = SecretStore(service: "test-new-\(UUID().uuidString)")
        let old = SecretStore(service: "test-old-\(UUID().uuidString)")
        try old.save("gsk_old", for: .groq); try new.save("gsk_new", for: .groq)
        defer { try? old.delete(.groq); try? new.delete(.groq) }
        let defaults = UserDefaults(suiteName: "mig-key-\(UUID().uuidString)")!
        let base = FileManager.default.temporaryDirectory.appending(path: "mig-\(UUID().uuidString)")

        LegacyMigration.run(newSecrets: new, oldSecrets: old, supportBase: base, defaults: defaults, oldDefaults: nil)

        #expect(try new.read(.groq) == "gsk_new")
    }
}
