type: internal

`Data` ends every session a person has (`UserStore.EndSessionsAsync`): it stores the instant a sign-in has to be newer than, when the person's row is still at the version the caller read. The in-memory user store does the same. No service uses it yet.
