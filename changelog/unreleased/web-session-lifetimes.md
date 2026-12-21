type: feature

With `Auth:Mode` set to `Entra`, the web app has the API record each sign-in, so a person's first one creates their account, and a session ends after `Session:IdleMinutes` without a request or `Session:AbsoluteHours` after the sign-in, whichever comes first.
