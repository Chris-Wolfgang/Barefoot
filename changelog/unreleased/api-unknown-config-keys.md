type: feature

The API logs a warning at start-up for each key under its `Barefoot`, `Database` or `Mail` configuration sections that no option reads, naming the key by its full path, so a setting typed in the wrong place no longer hides there. The API still starts.
