import Foundation
import Testing
@testable import VoiceFlowCore

/// Plays a script of outcomes, one per request: a status code or a URLError code.
final class ScriptedProtocol: URLProtocol, @unchecked Sendable {
    enum Step { case status(Int), fail(URLError.Code) }
    nonisolated(unsafe) static var steps: [Step] = []
    nonisolated(unsafe) static var requests = 0

    override class func canInit(with request: URLRequest) -> Bool { true }
    override class func canonicalRequest(for request: URLRequest) -> URLRequest { request }

    override func startLoading() {
        let step = Self.requests < Self.steps.count ? Self.steps[Self.requests] : Self.steps.last!
        Self.requests += 1
        switch step {
        case .fail(let code):
            client?.urlProtocol(self, didFailWithError: URLError(code))
        case .status(let code):
            let response = HTTPURLResponse(url: request.url!, statusCode: code, httpVersion: nil, headerFields: nil)!
            client?.urlProtocol(self, didReceive: response, cacheStoragePolicy: .notAllowed)
            client?.urlProtocol(self, didLoad: Data("{}".utf8))
            client?.urlProtocolDidFinishLoading(self)
        }
    }

    override func stopLoading() {}
}

@Suite(.serialized)
struct RetryTests {
    private func session() -> URLSession {
        let config = URLSessionConfiguration.ephemeral
        config.protocolClasses = [ScriptedProtocol.self]
        return URLSession(configuration: config)
    }

    private func run(_ steps: [ScriptedProtocol.Step]) async throws -> (HTTPURLResponse, Int, [Double]) {
        ScriptedProtocol.steps = steps
        ScriptedProtocol.requests = 0
        let pauses = PauseLog()
        let request = URLRequest(url: URL(string: "https://example.test/x")!)
        let (_, http) = try await GroqHTTP.send(request, session: session(), pause: { await pauses.add($0) })
        return (http, ScriptedProtocol.requests, await pauses.values)
    }

    @Test func recoversAfterTwoDroppedConnections() async throws {
        let (http, count, pauses) = try await run([.fail(.networkConnectionLost), .fail(.networkConnectionLost), .status(200)])
        #expect(http.statusCode == 200)
        #expect(count == 3)
        #expect(pauses.count == 2)
        #expect(pauses[1] > pauses[0])
    }

    @Test func retriesAServerHiccup() async throws {
        let (http, count, _) = try await run([.status(503), .status(200)])
        #expect(http.statusCode == 200)
        #expect(count == 2)
    }

    @Test func givesUpAfterThreeAttemptsWithAPlainMessage() async {
        ScriptedProtocol.steps = [.fail(.notConnectedToInternet)]
        ScriptedProtocol.requests = 0
        let request = URLRequest(url: URL(string: "https://example.test/x")!)
        do {
            _ = try await GroqHTTP.send(request, session: session(), pause: { _ in })
            Issue.record("expected an error")
        } catch let error as ProviderError {
            #expect(error == .network("You're offline. Dictation needs an internet connection."))
        } catch {
            Issue.record("unexpected \(error)")
        }
        #expect(ScriptedProtocol.requests == RetryPolicy.maxAttempts)
    }

    @Test func doesNotRetryABadKeyOrATimeout() async {
        for step in [ScriptedProtocol.Step.status(401), .fail(.timedOut)] {
            ScriptedProtocol.steps = [step]
            ScriptedProtocol.requests = 0
            let request = URLRequest(url: URL(string: "https://example.test/x")!)
            _ = try? await GroqHTTP.send(request, session: session(), pause: { _ in })
            #expect(ScriptedProtocol.requests == 1)
        }
    }

    @Test func backoffGrowsAndStaysShort() {
        let first = RetryPolicy.delay(afterAttempt: 1, jitter: 1)
        let second = RetryPolicy.delay(afterAttempt: 2, jitter: 1)
        #expect(first == 0.4)
        #expect(second > first)
        #expect(RetryPolicy.delay(afterAttempt: 1, jitter: 1.2) < 0.5)
    }
}

actor PauseLog {
    private(set) var values: [Double] = []
    func add(_ v: Double) { values.append(v) }
}
