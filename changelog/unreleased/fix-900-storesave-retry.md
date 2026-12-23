type: fix

A store save on a session that retries no longer reports success when the audit pass fails once: the change was rolled back and the session cleared, so the retry stored nothing; the save is now refused and the caller hears that it failed.
