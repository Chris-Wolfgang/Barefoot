type: feature

`Business` mails the stored digests of a run (`DigestSending.SendPendingAsync`): every digest that waits, oldest first, one message per recipient, each recorded as sent or failed with its error. One failure does not stop the others, and a repeat finds nothing waiting. No host calls it yet.
