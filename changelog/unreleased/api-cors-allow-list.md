type: feature

The API's CORS allow-list is bootstrap configuration, `Cors:AllowedOrigins`, empty by default. Each entry must be an origin (an http or https scheme, a host and an optional port), or the API refuses to start, naming the key and the entry. An allowed origin may call the API from a browser, and its preflight is answered without a token.
