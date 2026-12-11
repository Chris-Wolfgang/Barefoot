type: feature

Add `POST /digests/{id}/resend`. A user mails one of their own stored digests again, unchanged, to the address it went to, and gets back where its delivery stands; an Admin may resend anyone's. A refused message is recorded on the delivery and raises an issue for the search's owner.
