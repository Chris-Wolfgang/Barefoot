type: internal

`Data` replaces a person's own preferences (`UserStore.UpdateProfileAsync`) when their row is still at the version the caller read; a row that has changed since is left alone. No service uses it yet.
