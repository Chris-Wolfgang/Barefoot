type: fix

The API now refuses a request body that is `null` where its record does not allow it, or that leaves out a constructor parameter, with `400 request.malformed`. Before, such a body was read anyway and could end in a `500` (for example `"resortIds": null` on `POST /searches`).
