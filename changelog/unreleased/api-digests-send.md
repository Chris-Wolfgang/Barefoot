type: feature

Add `POST /runs/{id}/digests/send`. A caller with the send-digests permission mails every digest of the run that waits to be sent, one message per recipient, and gets back how many were sent and how many failed. Running it again sends nothing more.
