type: fix

`bf settings set` and `bf settings reset` exit Ok and write the setting when their own change landed and the transport's repeat of it got 412, instead of saying someone else changed it and exiting Refused.
