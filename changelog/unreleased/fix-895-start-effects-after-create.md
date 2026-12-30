type: fix

Starting a run tells owners about skipped searches and makes passed-window searches inactive only once the run is created, so a start that loses the race to another start, or whose save fails, no longer leaves those searches inactive with no run listing them as skipped.
