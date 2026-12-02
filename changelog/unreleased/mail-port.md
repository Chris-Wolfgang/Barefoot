type: internal

`Core` has the port for sending mail (`ISmtpClient`, `OutgoingMail`, `MailOutcome`): one message to one address, and a message the server did not accept is an outcome, not an exception. The test kit has a client that sends nothing and keeps what it accepted (`RecordingSmtpClient`). No host implements the port yet.
