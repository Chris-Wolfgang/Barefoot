type: fix

`GET /readiness` and the 503 of a data endpoint read the readiness state and its reset time in one go, so a request that meets the free allowance coming back no longer answers 500 instead of the readiness problem.
