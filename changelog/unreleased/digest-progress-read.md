type: internal

The digest source counts how many of the room and flight lookups a search wanted from a run are done (`IDigestSource.ReadProgressAsync`), for the digest line that says how much completed. A lookup is done when the booking site answered it, with results or with none to offer; a failed or waiting lookup is not. No service uses it yet.
