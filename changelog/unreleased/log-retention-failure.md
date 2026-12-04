type: fix

A host keeps logging to its file of the day when an old log file cannot be removed (it is read-only, or another program holds it). The file is left for the next run. Before, one such file made every run log to stderr only, with the warning that the log file could not be written.
