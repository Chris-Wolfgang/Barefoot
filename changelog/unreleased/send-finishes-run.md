type: fix

A run that is still in progress when its digests are sent is finished then, with the outcome its work gives it (`DigestSending`). Sending is the last step of a run, so a run whose digests have gone out no longer stays in progress.
