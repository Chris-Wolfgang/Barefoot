type: fix

`bf-maint` answers a failure before it could start, such as a configuration file it cannot read or a log it cannot open, with one line on the error stream and exit code 1, and no longer with a stack dump. An exit code that is not in the exit-code table, which the command-line library can give after a cancelled command, is reported as 1.
