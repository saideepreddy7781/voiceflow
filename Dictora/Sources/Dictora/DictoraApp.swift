import DictoraCore
import AppKit
import SwiftUI

/// `--screenshots <dir>` renders the UI with demo data and quits. `--capsule-selftest <out.json>` checks the
/// Flow bar on the real window server, and `--audio-selftest <file>` checks the meeting audio paths on real
/// hardware; both quit when done. Everything else starts the real app.
@main
@MainActor
enum Launch {
    static func main() {
        if let directory = ScreenshotMode.requestedDirectory(CommandLine.arguments) {
            ScreenshotMode.run(to: directory)
        }
        if let output = FlowBarSelfTest.requestedOutput(CommandLine.arguments) {
            FlowBarSelfTest.run(to: output)
        }
        if let (seconds, output) = CallSimulator.requested(CommandLine.arguments) {
            CallSimulator.run(seconds: seconds, to: output)
        }
        if let output = AudioSelfTest.requestedOutput(CommandLine.arguments) {
            AudioSelfTest.run(to: output)
        }
        DictoraApp.main()
    }
}

struct DictoraApp: App {
    @NSApplicationDelegateAdaptor(AppDelegate.self) private var appDelegate
    @State private var model: AppModel

    init() {
        Self.quitIfAlreadyRunning()
        LegacyMigration.run()   // carry over a VoiceFlow install's key, settings and data before anything reads them
        let model = AppModel()
        _model = State(initialValue: model)
        AppDelegate.model = model
    }

    var body: some Scene {
        MenuBarExtra {
            MenuContent(model: model)
        } label: {
            switch model.menuBarState {
            case .listening: Image(systemName: "waveform.circle.fill")
            case .attention, .recordingMeeting: Image(nsImage: MenuBarIcon.image(badge: .dot))
            case .ready: Image(nsImage: MenuBarIcon.image())
            }
        }
    }

    /// Only one Dictora may run: two copies would both listen for the hotkey and type twice.
    /// A second launch asks the running copy to show its window, then quits.
    private static func quitIfAlreadyRunning() {
        guard let id = Bundle.main.bundleIdentifier else { return }   // `swift run` has no bundle id
        let me = ProcessInfo.processInfo.processIdentifier
        guard let running = NSRunningApplication.runningApplications(withBundleIdentifier: id)
            .first(where: { $0.processIdentifier != me }) else { return }
        DistributedNotificationCenter.default().postNotificationName(AppDelegate.showHubNotification, object: nil,
                                                                     userInfo: nil, deliverImmediately: true)
        running.activate()
        exit(0)
    }
}

final class AppDelegate: NSObject, NSApplicationDelegate {
    static let showHubNotification = Notification.Name("com.saideep.dictora.showHub")
    @MainActor static var model: AppModel?
    /// Longest a quit waits for the meeting's last chunks.
    private static let quitWaitSeconds = 10.0
    @MainActor private var terminationReplied = false

    /// Dock or menu-bar-only is decided before launch finishes: switching later, right before showing a
    /// window, left the window created but never shown.
    func applicationWillFinishLaunching(_ notification: Notification) {
        MainActor.assumeIsolated { Self.model?.applyDockVisibility() }
    }

    func applicationDidFinishLaunching(_ notification: Notification) {
        MainActor.assumeIsolated {
            guard let model = Self.model else { return }
            WindowManager.shared.start(model: model)
            GroqSession.warmUp()
        }
        DistributedNotificationCenter.default().addObserver(forName: Self.showHubNotification, object: nil, queue: .main) { _ in
            MainActor.assumeIsolated { WindowManager.shared.showHub() }
        }
    }

    /// Clicking the Dock icon opens the Hub.
    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        MainActor.assumeIsolated { WindowManager.shared.showHub() }
        return true
    }

    /// Quitting (or logging out) during a meeting: save the meeting before exiting.
    func applicationShouldTerminate(_ sender: NSApplication) -> NSApplication.TerminateReply {
        // A paste in the last half second may still hold the clipboard: give it back before exiting.
        MainActor.assumeIsolated { TextInserter.flushClipboard() }
        let recording = MainActor.assumeIsolated { Self.model?.notetaker.isRecording == true }
        guard recording else { return .terminateNow }
        Task { @MainActor in
            await Self.model?.notetaker.finishRecording(writeNotes: false)
            self.completeTermination(sender)
        }
        // Chunks already uploading can sit behind a rate limit for minutes. The live snapshot on disk is
        // recovered at next launch, so quitting never has to wait for them.
        Task { @MainActor in
            try? await Task.sleep(for: .seconds(Self.quitWaitSeconds))
            self.completeTermination(sender)
        }
        return .terminateLater
    }

    @MainActor private func completeTermination(_ sender: NSApplication) {
        guard !terminationReplied else { return }
        terminationReplied = true
        Self.model?.controller.shutdown()
        sender.reply(toApplicationShouldTerminate: true)
    }

    /// Closing the last window keeps Dictora running in the menu bar.
    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool { false }
}
