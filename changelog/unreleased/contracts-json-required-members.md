type: fix

The JSON of a contract record must carry every member the record needs. A request that leaves one out, or sends `null` where the record does not allow it, is now unreadable and answered as a malformed request (400). Before, the member was silently left null and the first code that used it failed with a server error.
