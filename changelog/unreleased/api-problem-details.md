type: feature

The API answers every exception with a problem detail (`application/problem+json`). An error code a service refused with becomes its own status, code, severity and message; anything else becomes `500 internal.error`, which tells the caller the trace id and nothing of the exception.
