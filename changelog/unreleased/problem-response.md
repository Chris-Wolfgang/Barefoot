type: feature

`Contracts` has the body of every error the API answers with (`ProblemResponse`: type, status, detail, code, severity, trace id), and `Core` writes it from an error code (`Problems`). A failure nobody foresaw is `500 internal.error` with the trace id and nothing of the exception. No host answers with it yet.
