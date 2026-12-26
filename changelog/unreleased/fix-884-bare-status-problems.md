type: fix

A request the host answers by itself with `406`, `413` or `415` now leaves with a problem detail, as every other error does, instead of an empty body. Each keeps its status and has its own code: `request.not_acceptable`, `request.too_large` and `request.unsupported_media_type`. Before, for example, a `POST` with `Content-Type: text/plain` answered `415` with nothing to read.
