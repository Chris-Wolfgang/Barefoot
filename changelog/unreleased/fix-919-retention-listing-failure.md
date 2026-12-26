type: fix

When `bf` or `bf-maint` cannot list its log folder to remove old log files, it still writes the run to the log file of the day and says once on stderr why the old files stay, instead of logging to stderr only.
