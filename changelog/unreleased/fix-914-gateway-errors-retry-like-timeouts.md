type: fix

A `502`, a `504`, or a `503` that a gateway sent instead of the API is now treated like a timeout: a call that is safe to repeat is sent again within the retry budget, and `bf` and `bf-scraper` end with `ApiUnavailable` (7) instead of an unmapped failure.
