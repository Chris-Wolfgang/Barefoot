type: fix

A mail server that offers no STARTTLS or no sign-in, wants a sign-in before taking the sender, or times out now makes that one digest delivery Failed, instead of a 500 that leaves the whole send unfinished.
