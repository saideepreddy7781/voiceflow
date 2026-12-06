import Foundation

/// Which network failures are worth another attempt, and how long to wait. Shared by every Groq call.
public enum RetryPolicy {
    /// Attempts per request, including the first.
    public static let maxAttempts = 3

    /// A dropped connection, a failed lookup, or a server that briefly answered 500, 502, 503 or 504.
    /// Timeouts are not retried: the person is waiting and a second 45 second wait would feel broken.
    public static func isTransient(_ error: Error) -> Bool {
        if let url = error as? URLError {
            switch url.code {
            case .networkConnectionLost, .cannotConnectToHost, .cannotFindHost, .dnsLookupFailed, .notConnectedToInternet:
                return true
            default:
                return false
            }
        }
        if case ProviderError.http(let code, _) = error { return [500, 502, 503, 504].contains(code) }
        return false
    }

    /// 0.4 s, then 1.2 s, with a little jitter so two apps on one network don't retry in step.
    public static func delay(afterAttempt attempt: Int, jitter: Double = Double.random(in: 0.8...1.2)) -> Double {
        0.4 * pow(3, Double(max(0, attempt - 1))) * jitter
    }

    /// The sentence shown to the person when the network failed.
    public static func friendlyMessage(for error: URLError) -> String {
        switch error.code {
        case .notConnectedToInternet: "You're offline. Dictation needs an internet connection."
        case .timedOut: "the request timed out"
        case .networkConnectionLost: "the connection dropped"
        case .cannotFindHost, .dnsLookupFailed: "couldn't look up the server"
        case .cannotConnectToHost: "couldn't connect to the server"
        case .secureConnectionFailed, .serverCertificateUntrusted: "the secure connection failed"
        default: error.localizedDescription
        }
    }
}

/// One tuned session for Groq: a few reused connections, no disk cache, TLS 1.2 or newer,
/// and a quiet warm-up so the first dictation of the day doesn't pay for a cold TLS handshake.
public enum GroqSession {
    public static let shared: URLSession = {
        let config = URLSessionConfiguration.default
        config.waitsForConnectivity = false
        config.httpMaximumConnectionsPerHost = 4
        config.timeoutIntervalForResource = 120
        config.requestCachePolicy = .reloadIgnoringLocalCacheData
        config.urlCache = nil
        config.tlsMinimumSupportedProtocolVersion = .TLSv12
        return URLSession(configuration: config)
    }()

    /// Opens the connection ahead of the first request. Sends no key and no audio: Groq answers 401 and
    /// the connection stays pooled.
    public static func warmUp() {
        Task.detached(priority: .utility) {
            var request = URLRequest(url: Groq.baseURL.appending(path: "models"))
            request.httpMethod = "HEAD"
            request.timeoutInterval = 5
            _ = try? await shared.data(for: request)
        }
    }
}
