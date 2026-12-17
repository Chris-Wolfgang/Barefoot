type: feature

`bf send-digests --run <id>` mails the digests of a run that are still pending, writes how many were sent and failed, and exits 0 when none failed, 2 when some did and 1 when all did; running it again sends nothing twice.
