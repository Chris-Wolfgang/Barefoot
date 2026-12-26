type: fix

`bf-maint` refuses a connection string whose Boolean or number cannot be read (such as `TrustServerCertificate=ture` or `Connect Timeout=abc`) with the Usage exit (4) and says it is not a valid connection string, instead of failing with exit 1 and a message that quoted the value.
