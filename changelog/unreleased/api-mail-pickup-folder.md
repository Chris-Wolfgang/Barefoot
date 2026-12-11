type: feature

Add a mail pickup folder for local runs. With `Mail:PickupFolder` set, the API writes each message it hands over to that folder as an `.eml` file (plain text and HTML, one file per recipient) instead of mailing it. Without the key nothing can be mailed, and the attempt names the key.
